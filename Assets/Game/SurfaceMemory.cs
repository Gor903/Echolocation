using System.Collections.Generic;
using UnityEngine;
using EchoLocation.Core;

namespace EchoLocation.Game
{
    // One Core.MemoryTimer per room sample point: revealed grey, held, faded,
    // forgotten - "the player sees what they heard, not what is there."
    // Rendered as a connected strip, not a quad per point, one
    // SurfaceSampleSet.Loop (one wall polygon, one object polygon, or one
    // pillar circle - see RoomBuilder.AddPolygonSamplesWithCorners/
    // AddPillarSamples) at a time, so a run never crosses between two
    // unrelated surfaces and a fully revealed loop closes back on its own
    // first sample instead of leaving a seam at its start vertex. Each run
    // is a wide stripe, not a hairline: its room-facing edge sits exactly on
    // the sample position at full brightness (a crisp, hard-cut border,
    // since nothing is drawn further into the room past it), and it widens
    // toward the exterior side (away from the room, along -Normals) where it
    // fades to fully transparent - a glowing edge, not a tape-measure line.
    // A run breaks only where a sample is Forgotten; within one loop,
    // geometric adjacency is guaranteed by construction, so no distance
    // heuristic is needed to tell whether two samples belong to the same run.
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class SurfaceMemory : MonoBehaviour
    {
        // A short run of still-Forgotten samples directly between two
        // revealed points renders as a dropout within measurement tolerance,
        // not a real unrevealed stretch: one echo rarely lands on every
        // sample along a wall it touches, so without this a solid-looking
        // stretch reads as a row of separate dashes. Render-only, deliberately:
        // it must never touch _timers/StateOf/RevealedCount, because a short
        // gap can also be a sample that is correctly, permanently dark -
        // reached only via a disallowed bounce (RevealGate.IsDirectEcho) or
        // suppressed below the interference floor (RevealGate.PassesInterference)
        // - and those must keep reading as never-revealed everywhere else in
        // the game, not just unrendered. Bridged span fades linearly between
        // its two real flanking brightnesses rather than snapping solid, and
        // only bridges while the gap (world distance, not sample count) stays
        // within GapBridgeFactor * sampleSpacing, and never crosses a loop
        // boundary (e.g. the last wall sample next to the first object
        // sample) - bridging is computed per loop, see BridgeGapsWithinLoop.
        private const float GapBridgeFactor = 3f;

        public TuningAsset tuning;
        public RoomBuilder room;

        // Assigned by SceneBuilder from Assets/Materials/VertexColorUnlit.mat.
        // See the comment on WaveRenderer.material - Shader.Find at runtime
        // is not safe once the shader isn't referenced by any serialized
        // asset, because release-build shader stripping drops it.
        public Material material;

        private MemoryTimer[] _timers;
        // Per-sample reveal-strength multiplier (concave-corner interference
        // gain, see Assets/Core/Interference.cs), multiplied into the
        // vertex colour drawn below - this is what makes the constructive/
        // destructive fringes visible, not just audible. 1.0 (no effect)
        // for any sample never revealed through an interference computation.
        private float[] _revealStrength;
        // Per-sample alpha actually drawn this frame: real brightness where
        // revealed, a bridged interpolated value across a small gap, or -1
        // where nothing is drawn. Reused across frames to avoid a per-frame
        // allocation; see GapBridgeFactor's comment for why this never
        // writes back into _timers.
        private float[] _displayAlpha;
        private float _lastClockNow;
        private Mesh _mesh;
        private readonly List<Vector3> _verts = new List<Vector3>();
        private readonly List<Color> _colors = new List<Color>();
        private readonly List<int> _tris = new List<int>();
        private readonly List<(Vector2 pos, Vector2 normal, float alpha)> _run = new List<(Vector2, Vector2, float)>();
        private readonly List<(Vector2 pos, Vector2 normal, float alpha)> _runEndpoints = new List<(Vector2, Vector2, float)>();

        public int RevealedCount { get; private set; }

        public void Awake()
        {
            _mesh = new Mesh { name = "SurfaceMemoryMesh" };
            GetComponent<MeshFilter>().mesh = _mesh;
            GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        public void Initialize()
        {
            _timers = new MemoryTimer[room.Samples.Count];
            _revealStrength = new float[room.Samples.Count];
            for (int i = 0; i < _timers.Length; i++)
            {
                _timers[i] = new MemoryTimer(tuning.holdSeconds, tuning.fadeSeconds);
                _revealStrength[i] = 1f;
            }
            _lastClockNow = ClockDriver.EchoClock.Now;
        }

        public void Reveal(int sampleIndex, float interferenceGain = 1f)
        {
            _timers[sampleIndex].Refresh();
            _revealStrength[sampleIndex] = interferenceGain;
        }

        public MemoryState StateOf(int sampleIndex) => _timers[sampleIndex].State;
        public float BrightnessOf(int sampleIndex) => _timers[sampleIndex].Brightness;
        // Test-only accessor: the raw strength multiplier last passed to
        // Reveal (interference gain times wall reflectivity), independent of
        // the timer's own time-based brightness decay.
        public float RevealStrengthOf(int sampleIndex) => _revealStrength[sampleIndex];

        public void Update()
        {
            float now = ClockDriver.EchoClock.Now;
            float dt = now - _lastClockNow;
            _lastClockNow = now;
            RevealedCount = 0;
            for (int i = 0; i < _timers.Length; i++)
            {
                _timers[i].Advance(dt);
                if (_timers[i].State != MemoryState.Forgotten) RevealedCount++;
            }
        }

        public void LateUpdate()
        {
            _verts.Clear();
            _colors.Clear();
            _tris.Clear();

            float stripeWidth = Mathf.Max(0.01f, tuning.revealStripeWidthPx) * WorldPerPixel();
            float maxBridgeGap = tuning.sampleSpacing * GapBridgeFactor;

            var alpha = ComputeDisplayAlpha(maxBridgeGap);

            var loops = room.Samples.Loops;
            for (int li = 0; li < loops.Count; li++)
            {
                RenderLoop(loops[li], alpha, stripeWidth);
            }

            _mesh.Clear();
            _mesh.SetVertices(_verts);
            _mesh.SetColors(_colors);
            _mesh.SetTriangles(_tris, 0);
            _mesh.RecalculateBounds();
        }

        // Walks one loop's samples in their own circular order (wrapping
        // past the loop's last index back to its first, for a Closed loop),
        // starting right after a gap so a run that would otherwise straddle
        // the loop's own start index is not artificially split. If the
        // entire loop turns out to be one unbroken drawn run, it is closed
        // back on its own first point - see FlushRun's closeRing.
        private void RenderLoop(SurfaceSampleSet.Loop loop, float[] alpha, float stripeWidth)
        {
            int n = loop.Count;
            if (n == 0) return;

            int offset = 0;
            if (loop.Closed)
            {
                for (int t = 0; t < n; t++)
                {
                    if (alpha[loop.Start + t] < 0f) { offset = t; break; }
                }
            }

            _run.Clear();
            for (int t = 0; t < n; t++)
            {
                int i = loop.Start + (offset + t) % n;
                if (alpha[i] < 0f)
                {
                    FlushRun(stripeWidth, closeRing: false);
                    continue;
                }
                _run.Add((room.Samples.Positions[i], room.Samples.Normals[i], alpha[i]));
            }

            bool fullyDrawn = loop.Closed && _run.Count == n;
            FlushRun(stripeWidth, closeRing: fullyDrawn);
        }

        // -1 marks "not drawn". Real samples get their true brightness; a
        // short all-Forgotten run strictly between two drawn samples gets a
        // linear fade between those two real values instead (never touching
        // _timers - see GapBridgeFactor's comment).
        private float[] ComputeDisplayAlpha(float maxBridgeGap)
        {
            if (_displayAlpha == null || _displayAlpha.Length != _timers.Length)
            {
                _displayAlpha = new float[_timers.Length];
            }
            var alpha = _displayAlpha;

            for (int i = 0; i < _timers.Length; i++)
            {
                alpha[i] = _timers[i].State != MemoryState.Forgotten
                    ? _timers[i].Brightness * _revealStrength[i]
                    : -1f;
            }

            var loops = room.Samples.Loops;
            for (int li = 0; li < loops.Count; li++)
            {
                BridgeGapsWithinLoop(alpha, loops[li], maxBridgeGap);
            }

            return alpha;
        }

        private void BridgeGapsWithinLoop(float[] alpha, SurfaceSampleSet.Loop loop, float maxBridgeGap)
        {
            int start = loop.Start;
            int end = loop.Start + loop.Count; // exclusive

            int i2 = start;
            while (i2 < end)
            {
                if (alpha[i2] >= 0f) { i2++; continue; }

                int gapStart = i2;
                while (i2 < end && alpha[i2] < 0f) i2++;
                int gapEnd = i2; // exclusive: first drawn index after the gap, or end

                // A gap touching either edge of this loop has no real
                // flanking sample within the loop on that side, so there is
                // nothing to bridge between (never reaches into another loop).
                if (gapStart == start || gapEnd >= end) continue;

                var left = room.Samples.Positions[gapStart - 1];
                var right = room.Samples.Positions[gapEnd];
                if (Vector2.Distance(left, right) > maxBridgeGap) continue;

                float leftAlpha = alpha[gapStart - 1];
                float rightAlpha = alpha[gapEnd];
                int gapLen = gapEnd - gapStart;
                for (int k = gapStart; k < gapEnd; k++)
                {
                    float t = (k - gapStart + 1f) / (gapLen + 1f);
                    alpha[k] = Mathf.Lerp(leftAlpha, rightAlpha, t);
                }
            }
        }

        // closeRing duplicates the run's own first point at its end, so
        // AddRunAsStrip's quad loop closes back on itself instead of leaving
        // the strip open between the loop's last and first sample.
        private void FlushRun(float stripeWidth, bool closeRing)
        {
            if (_run.Count > 1)
            {
                if (closeRing) _run.Add(_run[0]);
                AddRunAsStrip(stripeWidth);
            }
            _run.Clear();
        }

        // Collapses each straight stretch of a run down to just its two
        // farthest sample points (same normal at both ends => same normal
        // the whole way between, by construction - see
        // RoomBuilder.AddPolygonSamplesWithCorners/AddPillarSamples) and
        // draws one straight line between them, instead of a quad per
        // sample - a clean edge instead of a chain of tiny segments. A
        // corner (normal changes) always keeps both its flanking points, so
        // the strip still bends exactly where the wall does. A pillar's
        // normal changes every sample, so nothing collapses there and its
        // ring stays a smooth curve.
        private List<(Vector2 pos, Vector2 normal, float alpha)> SimplifyToSegmentEndpoints()
        {
            _runEndpoints.Clear();
            int i = 0;
            while (i < _run.Count)
            {
                int j = i;
                while (j + 1 < _run.Count && _run[j + 1].normal == _run[i].normal) j++;
                _runEndpoints.Add(_run[i]);
                if (j != i) _runEndpoints.Add(_run[j]);
                i = j + 1;
            }
            return _runEndpoints;
        }

        // Room-facing edge (inner) sits exactly on the sample position at
        // full brightness - a hard cut, nothing drawn past it into the
        // room. From there the band is subdivided into revealGradientSteps
        // rings marching outward along -normal (Normals point into the
        // room, see SurfaceSampling.EdgeNormal/RoomBuilder), each one dimmer
        // by GradientFalloff.Alpha - an exponential glow, not a linear ramp,
        // so it reads as a bright edge with a long soft tail rather than a
        // flat-shaded bar with a visible cutoff.
        private void AddRunAsStrip(float stripeWidth)
        {
            int steps = Mathf.Max(1, tuning.revealGradientSteps);
            int vertsPerSample = steps + 1;
            int baseIndex = _verts.Count;
            var c = tuning.revealColor;

            var pts = SimplifyToSegmentEndpoints();

            for (int i = 0; i < pts.Count; i++)
            {
                var p = pts[i].pos;
                var normal = pts[i].normal;
                float brightness = Mathf.Clamp01(pts[i].alpha);

                for (int s = 0; s <= steps; s++)
                {
                    float t = (float)s / steps;
                    var pos = p - normal * (stripeWidth * t);
                    // Force the outermost ring to exactly 0 so the mesh
                    // always ends fully transparent, regardless of decay.
                    float a = s == steps ? 0f : brightness * GradientFalloff.Alpha(t, tuning.revealGradientDecay);
                    _verts.Add(new Vector3(pos.x, pos.y, 0f));
                    _colors.Add(new Color(c.r, c.g, c.b, a));
                }
            }

            for (int i = 0; i < pts.Count - 1; i++)
            {
                int aBase = baseIndex + i * vertsPerSample;
                int bBase = baseIndex + (i + 1) * vertsPerSample;
                for (int s = 0; s < steps; s++)
                {
                    int a = aBase + s;
                    int b = a + 1;
                    int c2 = bBase + s;
                    int d = c2 + 1;
                    _tris.Add(a); _tris.Add(c2); _tris.Add(b);
                    _tris.Add(b); _tris.Add(c2); _tris.Add(d);
                }
            }
        }

        private float WorldPerPixel()
        {
            var cam = Camera.main;
            return cam != null ? (2f * cam.orthographicSize / Screen.height) : 0.01f;
        }
    }
}
