using System.Collections.Generic;
using UnityEngine;
using EchoLocation.Core;

namespace EchoLocation.Game
{
    // One Core.MemoryTimer per room sample point: revealed grey, held, faded,
    // forgotten - "the player sees what they heard, not what is there."
    // Rendered as a connected line strip, not a quad per point: adjacent
    // samples (added in geometric order by RoomBuilder, within one
    // sampleSpacing of each other) join into one run, each vertex coloured
    // by its own brightness, so a wall reads as one continuous line that's
    // solid where just revealed and gradually darker where it's fading -
    // not a row of separate squares. A run breaks wherever a point is
    // Forgotten or the next sample is too far away to be the same surface
    // (RoomBuilder gives every wall edge/object the same shared collider,
    // so position distance is the only adjacency signal available).
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class SurfaceMemory : MonoBehaviour
    {
        private const float MaxConnectGapFactor = 1.5f;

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
        private float _lastClockNow;
        private Mesh _mesh;
        private readonly List<Vector3> _verts = new List<Vector3>();
        private readonly List<Color> _colors = new List<Color>();
        private readonly List<int> _tris = new List<int>();
        private readonly List<(Vector2 pos, float alpha)> _run = new List<(Vector2, float)>();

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

            float halfWidth = Mathf.Max(0.01f, tuning.lineWidthPx) * WorldPerPixel() * 0.5f;
            float maxGap = tuning.sampleSpacing * MaxConnectGapFactor;

            _run.Clear();
            Vector2? prevPos = null;
            for (int i = 0; i < _timers.Length; i++)
            {
                var state = _timers[i].State;
                var p = room.Samples.Positions[i];

                bool breakRun = state == MemoryState.Forgotten ||
                    (prevPos.HasValue && Vector2.Distance(prevPos.Value, p) > maxGap);
                if (breakRun)
                {
                    FlushRun(halfWidth);
                    prevPos = null;
                }

                if (state == MemoryState.Forgotten) continue;

                _run.Add((p, _timers[i].Brightness * _revealStrength[i]));
                prevPos = p;
            }
            FlushRun(halfWidth);

            _mesh.Clear();
            _mesh.SetVertices(_verts);
            _mesh.SetColors(_colors);
            _mesh.SetTriangles(_tris, 0);
            _mesh.RecalculateBounds();
        }

        private void FlushRun(float halfWidth)
        {
            if (_run.Count > 1) AddRunAsStrip(halfWidth);
            _run.Clear();
        }

        private void AddRunAsStrip(float halfWidth)
        {
            int baseIndex = _verts.Count;
            for (int i = 0; i < _run.Count; i++)
            {
                Vector2 p0 = _run[i > 0 ? i - 1 : 0].pos;
                Vector2 p1 = _run[i < _run.Count - 1 ? i + 1 : _run.Count - 1].pos;
                Vector2 dir = (p1 - p0).normalized;
                var normal = new Vector2(-dir.y, dir.x) * halfWidth;

                var p = _run[i].pos;
                var c = new Color(0.78f, 0.78f, 0.78f, Mathf.Clamp01(_run[i].alpha));
                _verts.Add(new Vector3(p.x + normal.x, p.y + normal.y, 0f));
                _verts.Add(new Vector3(p.x - normal.x, p.y - normal.y, 0f));
                _colors.Add(c);
                _colors.Add(c);
            }

            for (int i = 0; i < _run.Count - 1; i++)
            {
                int a = baseIndex + i * 2;
                int b = a + 1;
                int c2 = a + 2;
                int d = a + 3;
                _tris.Add(a); _tris.Add(c2); _tris.Add(b);
                _tris.Add(b); _tris.Add(c2); _tris.Add(d);
            }
        }

        private float WorldPerPixel()
        {
            var cam = Camera.main;
            return cam != null ? (2f * cam.orthographicSize / Screen.height) : 0.01f;
        }
    }
}
