using System.Collections.Generic;
using UnityEngine;
using EchoLocation.Core;

namespace EchoLocation.Game
{
    // The wall/object reveal renderer. It holds no per-point state: each
    // voice press chunks every visible interval into a mesh the
    // SurfaceReveal shader lights and fades on its own, and the CPU keeps
    // only a RevealLedger - the union of everything ever revealed - as the test
    // surface (StateAt/BrightnessAt) and the source for the persistent trail
    // mesh. No LateUpdate: a mesh is only ever rebuilt by Press() itself.
    public class SurfaceMemoryGpu : MonoBehaviour
    {
        // 8 since sound sources (17 Dec): they press too, so the player's
        // own reveal needs room to live out its hold+fade.
        private const int RingSlotCount = 8;
        public const int RingSlots = RingSlotCount;
        public const int TrailSlotIndex = RingSlotCount;
        private const int TrailSlot = RingSlotCount;
        // Red no-echo walls: built once in Initialize. The wave never lights
        // them; only a press made close to one does (_NearPress).
        private const int NearPressCount = 8; // = _NearPress[8] in SurfaceReveal.shader
        private const int NoEchoSlot = TrailSlot + 1;

        public TuningAsset tuning;
        public RoomBuilder room;

        // Assigned by SceneBuilder (D8: a real asset, not Shader.Find at
        // runtime) - slots 0..7 use revealMaterial, slot 8 (the trail) uses
        // trailMaterial. Both share the same shader, distinguished only by
        // the _TrailMode material property.
        public Material revealMaterial;
        public Material trailMaterial;

        public int MeshRebuildCount { get; private set; }
        public int LastPressSlot { get; private set; } = -1;

        // Stage 4: one entry per chunk the last Press() wrote into the live
        // ring mesh - EchoScheduler's gated path reads this back to know
        // exactly which mesh vertices a given reveal owns, so it can later
        // call SuppressChunk on precisely that range if the player can no
        // longer see it by the time the echo would return.
        public readonly struct ChunkAddress
        {
            public readonly int SegmentId;
            public readonly float T0, T1;
            public readonly float RevealTime;
            public readonly int Slot;
            public readonly int VertexStart;
            public readonly int VertexCount;
            // Whether this chunk went into the ledger (its surface reflects
            // at all) - a chunk
            // that recorded nothing draws nothing either, so there is
            // nothing for EchoScheduler to suppress later.
            public readonly bool Recorded;

            public ChunkAddress(int segmentId, float t0, float t1, float revealTime,
                int slot, int vertexStart, int vertexCount, bool recorded)
            {
                Recorded = recorded;
                SegmentId = segmentId;
                T0 = t0;
                T1 = t1;
                RevealTime = revealTime;
                Slot = slot;
                VertexStart = vertexStart;
                VertexCount = vertexCount;
            }
        }

        private readonly List<ChunkAddress> _lastPressChunks = new List<ChunkAddress>();
        public IReadOnlyList<ChunkAddress> LastPressChunks => _lastPressChunks;

        // Shader global IDs (Shader.SetGlobalFloat) - not material
        // properties, so every slot (live ring + trail) reads the same
        // frame's values; pushed once per frame in Update(), never touching
        // a mesh (MeshRebuildCount only counts Press()'s own writes).
        private static readonly int EchoTimeId = Shader.PropertyToID("_EchoTime");
        private static readonly int WaveSpeedId = Shader.PropertyToID("_WaveSpeed");
        private static readonly int LifeDistanceId = Shader.PropertyToID("_LifeDistance");
        private static readonly int BounceKeepId = Shader.PropertyToID("_BounceKeep");
        private static readonly int HoldSecondsId = Shader.PropertyToID("_HoldSeconds");
        private static readonly int FadeSecondsId = Shader.PropertyToID("_FadeSeconds");
        private static readonly int StripeWidthPxId = Shader.PropertyToID("_StripeWidthPx");
        private static readonly int WorldPerPixelId = Shader.PropertyToID("_WorldPerPixel");
        private static readonly int GradientDecayId = Shader.PropertyToID("_GradientDecay");
        private static readonly int TrailFloorId = Shader.PropertyToID("_TrailFloor");
        private static readonly int TrailFadeSecondsId = Shader.PropertyToID("_TrailFadeSeconds");
        private static readonly int NearPressId = Shader.PropertyToID("_NearPress");
        private static readonly int NearFullId = Shader.PropertyToID("_NearFull");
        private static readonly int NearRadiusId = Shader.PropertyToID("_NearRadius");

        // The last NearPressCount presses (x, y, press time), oldest
        // overwritten first, so a red wall lit by one press keeps its own
        // hold+fade when the next press is made somewhere else.
        private readonly Vector4[] _nearPresses = new Vector4[NearPressCount];
        private int _nearPressNext;

        private RevealLedger _ledger;
        private Mesh[] _meshes;
        // Each live slot's vertex colours as last written, so SuppressChunk
        // can zero one chunk's alpha without reading the mesh back.
        private List<Color>[] _slotColors;
        // Per segment: the outward normal of the wall meeting it at A / at B
        // when that joint is a convex corner (null otherwise). Fixed once the
        // room is built.
        private Vector2?[] _convexAtStart, _convexAtEnd;

        private readonly List<VisibleInterval> _scratchIntervals = new List<VisibleInterval>();
        private readonly List<Vector3> _verts = new List<Vector3>();
        private readonly List<Color> _colors = new List<Color>();
        private readonly List<Vector4> _uv0 = new List<Vector4>();
        private readonly List<Vector4> _uv1 = new List<Vector4>();
        private readonly List<int> _tris = new List<int>();

        public void Awake()
        {
            for (int i = 0; i < NearPressCount; i++) _nearPresses[i] = new Vector4(1e6f, 1e6f, -1e6f, 0f);
            _meshes = new Mesh[NoEchoSlot + 1];
            _slotColors = new List<Color>[RingSlotCount];
            for (int i = 0; i < RingSlotCount; i++) _slotColors[i] = new List<Color>();
            for (int i = 0; i < _meshes.Length; i++)
            {
                bool isTrail = i == TrailSlot;
                bool isNoEcho = i == NoEchoSlot;
                var go = new GameObject(isNoEcho ? "NoEchoWalls" : isTrail ? "Trail" : $"Reveal_{i}", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(transform, false);
                var mesh = new Mesh { name = isNoEcho ? "NoEchoWallMesh" : isTrail ? "SurfaceTrailMesh" : $"SurfaceRevealMesh_{i}" };
                go.GetComponent<MeshFilter>().mesh = mesh;
                var renderer = go.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = isTrail ? trailMaterial : revealMaterial;
                // Flat unlit overlays, created purely at runtime (never
                // serialized into a scene, so the editor build-data probe-
                // anchor bake SceneBuilder.DisableProbes guards against does
                // not apply here) - disabled anyway since probes would be
                // pure wasted cost on geometry that never uses them.
                renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                _meshes[i] = mesh;
            }
        }

        // Called once by GameBootstrap
        // after room.Build(), so room.Segments already exists.
        public void Initialize()
        {
            _ledger = new RevealLedger(room.Segments.All.Count);
            LastPressSlot = -1;
            for (int i = 0; i < NearPressCount; i++) _nearPresses[i] = new Vector4(1e6f, 1e6f, -1e6f, 0f);
            _nearPressNext = 0;

            var all = room.Segments.All;
            _convexAtStart = new Vector2?[all.Count];
            _convexAtEnd = new Vector2?[all.Count];
            for (int i = 0; i < all.Count; i++)
            {
                if (FindConvexCorner(all[i], atEnd: false, out var outA)) _convexAtStart[i] = outA;
                if (FindConvexCorner(all[i], atEnd: true, out var outB)) _convexAtEnd[i] = outB;
            }
            BuildNoEchoMesh();
        }

        // One strip per no-echo wall (reflectivity at or below RevealGate's
        // floor), flagged near-mode (uv0.y = 1): the shader ignores the
        // wave and lights it only when a press is made close to it. Written
        // directly, not via WriteMesh, so MeshRebuildCount stays Press()'s.
        private void BuildNoEchoMesh()
        {
            _verts.Clear();
            _colors.Clear();
            _uv0.Clear();
            _uv1.Clear();
            _tris.Clear();
            var color = tuning.noEchoWallColor;
            float glowRadius = tuning.revealStripeWidthPx * CameraRig.WorldPerPixel();
            foreach (var segment in room.Segments.All)
            {
                if (RevealGate.PassesReflectivity(segment.Reflectivity)) continue;
                var outward = (-segment.Normal).ToUnity();
                var a = segment.A.ToUnity();
                var b = segment.B.ToUnity();
                AppendChunkVertices(a, b, outward, color, a, 0f, segment.Reflectivity, near: true);
                if (IsConvexCorner(segment, atEnd: false, out var otherOutA))
                    AppendCornerGlow(a, outward, otherOutA, color, a, 0f, segment.Reflectivity, glowRadius, near: true);
                if (IsConvexCorner(segment, atEnd: true, out var otherOutB))
                    AppendCornerGlow(b, outward, otherOutB, color, b, 0f, segment.Reflectivity, glowRadius, near: true);
            }
            var mesh = _meshes[NoEchoSlot];
            mesh.Clear();
            mesh.SetVertices(_verts);
            mesh.SetColors(_colors);
            mesh.SetUVs(0, _uv0);
            mesh.SetUVs(1, _uv1);
            mesh.SetTriangles(_tris, 0);
            // The strip is extruded in the vertex shader, so pad the bounds
            // or a wall at the screen edge gets culled.
            mesh.RecalculateBounds();
            var bounds = mesh.bounds;
            bounds.Expand(2f);
            mesh.bounds = bounds;
        }

        // Test/introspection accessor: slots 0..7 are the reveal ring,
        // slot 8 is the trail.
        public Mesh SlotMesh(int slot) => _meshes[slot];

        // Pushes this frame's shader globals only - no mesh is touched, so
        // this never moves MeshRebuildCount (that counter is Press()'s own).
        public void Update()
        {
            Shader.SetGlobalFloat(EchoTimeId, ClockDriver.EchoClock.Now);
            Shader.SetGlobalFloat(WaveSpeedId, tuning.waveSpeed);
            Shader.SetGlobalFloat(LifeDistanceId, tuning.LifeDistance);
            Shader.SetGlobalFloat(BounceKeepId, tuning.bounceKeep);
            Shader.SetGlobalFloat(HoldSecondsId, tuning.holdSeconds);
            Shader.SetGlobalFloat(FadeSecondsId, tuning.fadeSeconds);
            Shader.SetGlobalFloat(StripeWidthPxId, tuning.revealStripeWidthPx);
            Shader.SetGlobalFloat(WorldPerPixelId, CameraRig.WorldPerPixel());
            Shader.SetGlobalFloat(GradientDecayId, tuning.revealGradientDecay);
            Shader.SetGlobalFloat(TrailFloorId, tuning.trailFloor);
            Shader.SetGlobalFloat(TrailFadeSecondsId, tuning.trailFadeSeconds);
            Shader.SetGlobalVectorArray(NearPressId, _nearPresses);
            Shader.SetGlobalFloat(NearFullId, tuning.noEchoNearFull);
            Shader.SetGlobalFloat(NearRadiusId, tuning.noEchoNearRadius);
        }


        // Computes the press origin's visibility itself (tests); the game
        // passes WaveSystem's intervals to the overload below instead.
        public void Press(Vector2 origin, float pressTime)
        {
            Visibility.Compute(origin.ToCore(), room.Segments, tuning.LifeDistance, _scratchIntervals);
            Press(origin, pressTime, _scratchIntervals);
        }

        // intervals must come from Visibility.Compute at origin with the
        // wave's life distance as the radius.
        public void Press(Vector2 origin, float pressTime, IReadOnlyList<VisibleInterval> intervals)
        {
            float maxRadius = tuning.LifeDistance;
            // Same cutoff SurfaceReveal.shader uses for "far" fragments.
            float reachRadius = EchoReach.Radius(maxRadius, tuning.bounceKeep);

            int slot = (LastPressSlot + 1) % RingSlotCount;
            LastPressSlot = slot;

            _nearPresses[_nearPressNext] = new Vector4(origin.x, origin.y, pressTime, 0f);
            _nearPressNext = (_nearPressNext + 1) % NearPressCount;

            _verts.Clear();
            _colors.Clear();
            _uv0.Clear();
            _uv1.Clear();
            _tris.Clear();
            _lastPressChunks.Clear();

            foreach (var interval in intervals)
            {
                var segment = room.Segments.All[interval.SegmentId];
                EmitAndRecordChunks(segment, interval.T0, interval.T1, origin, pressTime, slot, reachRadius);
            }

            WriteMesh(_meshes[slot]);
            _slotColors[slot].Clear();
            _slotColors[slot].AddRange(_colors);
            RebuildTrailMesh();
        }

        // Both RevealTime and PrevRevealTime can each independently be
        // "the" live reveal right now - RevealTime once its own echo has
        // arrived, PrevRevealTime for as long as it hasn't - so take
        // whichever currently reads brighter, exactly as BlendOp Max does
        // for the two matching trail quads (EmitChunkedStripTrail).
        // The ledger only ever holds what is drawn, live or in the trail
        // (reflectivity above RevealGate's floor, not suppressed), so this
        // is a faithful test surface for "is this point drawn".
        public MemoryState StateAt(Vector2 world)
        {
            var (segId, t) = NearestSegmentPoint(world);
            if (segId < 0 || !_ledger.TryGetRevealTimes(segId, t, out float revealTime, out float prevRevealTime)) return MemoryState.Forgotten;
            float now = ClockDriver.EchoClock.Now;
            float age = now - revealTime, prevAge = now - prevRevealTime;
            float brightness = MemoryCurve.Brightness(age, tuning.holdSeconds, tuning.fadeSeconds);
            float prevBrightness = MemoryCurve.Brightness(prevAge, tuning.holdSeconds, tuning.fadeSeconds);
            return MemoryCurve.State(brightness >= prevBrightness ? age : prevAge, tuning.holdSeconds, tuning.fadeSeconds);
        }

        public float BrightnessAt(Vector2 world)
        {
            var (segId, t) = NearestSegmentPoint(world);
            if (segId < 0 || !_ledger.TryGetRevealTimes(segId, t, out float revealTime, out float prevRevealTime)) return 0f;
            float now = ClockDriver.EchoClock.Now;
            float brightness = MemoryCurve.Brightness(now - revealTime, tuning.holdSeconds, tuning.fadeSeconds);
            float prevBrightness = MemoryCurve.Brightness(now - prevRevealTime, tuning.holdSeconds, tuning.fadeSeconds);
            // Same product the shader draws: a = reflectivity * curve.
            return room.Segments.All[segId].Reflectivity * Mathf.Max(brightness, prevBrightness);
        }

        private int ChunkCount(Segment segment, float t0, float t1)
        {
            float worldLength = segment.Length * (t1 - t0);
            float chunkMeters = Mathf.Max(0.05f, tuning.revealChunkMeters);
            return Mathf.Max(1, Mathf.CeilToInt(worldLength / chunkMeters - 1e-4f));
        }

        // Live (just-pressed) strip: every chunk shares the one real press
        // origin and press time - the shader reconstructs this stretch's
        // reveal time itself (tPress + 2*distance/waveSpeed), per segment.
        // Also records the ledger entry and the ChunkAddress (Stage 4) for
        // this same chunk in one pass, since both already walk the exact
        // same chunk boundaries.
        // The corner glow is a quarter-disc (the outside quadrant only), so
        // it can be the stripe's own full width without spilling into the
        // room: it fills exactly the square notch two outward stripes leave
        // at a convex corner, with the same falloff, so the outline reads as
        // one unbroken line. A 0.35-width full disc left most of that notch
        // dark (Gor's playtest, 17 Dec: "empty corners").

        // The ledger records every visible chunk on a surface that reflects
        // at all (RevealGate.PassesReflectivity), in echo reach or not. The
        // live glow's shader clips to echo reach per fragment, but the trail
        // (rebuilt from the ledger) shows every wall the wave touched, so
        // far walls fade in on their own schedule. Gor's call on 17 Dec
        // ("every wall the wave touches") after stage 6 had clipped the
        // ledger to the reach disc and the walls stopped showing. A chunk the
        // player has lost sight of by the time its echo is due is still taken
        // back out (SuppressChunk).
        private void EmitAndRecordChunks(Segment segment, float t0, float t1, Vector2 source, float pressTime, int slot,
            float reachRadius)
        {
            bool reflects = RevealGate.PassesReflectivity(segment.Reflectivity);
            int chunks = ChunkCount(segment, t0, t1);
            var color = ColorFor(segment.MaterialId);
            var outward = (-segment.Normal).ToUnity();
            float glowRadius = tuning.revealStripeWidthPx * CameraRig.WorldPerPixel();
            for (int i = 0; i < chunks; i++)
            {
                float cs = t0 + (t1 - t0) * i / chunks;
                float ce = t0 + (t1 - t0) * (i + 1) / chunks;
                var startPos = segment.PointAt(cs).ToUnity();
                var endPos = segment.PointAt(ce).ToUnity();

                int vertexStart = _verts.Count;
                AppendChunkVertices(startPos, endPos, outward, color, source, pressTime, segment.Reflectivity);

                var mid = segment.PointAt((cs + ce) * 0.5f).ToUnity();
                float dist = Vector2.Distance(source, mid);
                float speed = Mathf.Max(0.001f, tuning.waveSpeed);
                // In echo reach: lit when the echo from the chunk's middle
                // is back. Beyond it no echo returns; the shader lights each
                // point at trail level as the outgoing wave touches it, so
                // the ledger (and the trail quad drawn from it) waits until
                // the wave has touched the whole chunk - the trail then takes
                // over at the same brightness instead of popping in early.
                float revealTime = dist > reachRadius
                    ? pressTime + Mathf.Max(Vector2.Distance(source, startPos), Vector2.Distance(source, endPos)) / speed
                    : pressTime + 2f * dist / speed;

                bool recorded = reflects;
                if (recorded) _ledger.Record(segment.Id, cs, ce, revealTime, pressTime);
                _lastPressChunks.Add(new ChunkAddress(segment.Id, cs, ce, revealTime, slot, vertexStart, 4, recorded));

                // Bridge the line-join gap, but only at a convex wall corner
                // (interior angle < 180 deg, the ordinary "two walls meet"
                // case) - a reflex corner (> 180 deg, a doorway or a
                // corridor turning away) is an opening, not a solid joint,
                // and bridging it would paint over empty space.
                if (i == 0 && cs <= 1e-4f && IsConvexCorner(segment, atEnd: false, out var otherOutA))
                    AppendCornerGlow(startPos, outward, otherOutA, color, source, pressTime, segment.Reflectivity, glowRadius);
                if (i == chunks - 1 && ce >= 1f - 1e-4f && IsConvexCorner(segment, atEnd: true, out var otherOutB))
                    AppendCornerGlow(endPos, outward, otherOutB, color, source, pressTime, segment.Reflectivity, glowRadius);
            }
        }

        // Finds the segment that continues this one's own winding order at
        // the shared vertex (atEnd: segment.B -> other.A; else: other.B ->
        // segment.A) and signs the turn there against this segment's own
        // InteriorIsLeft - for a CCW polygon with the interior on the left,
        // a left turn (cross > 0) is convex; interior-on-the-right flips it.
        // No match (a lone open edge) is treated as not worth bridging.
        // otherOutward: the outward (away from the room) normal of the wall
        // that meets this one at the joint - the corner glow fills the
        // outside quadrant between the two walls' outward normals.
        private bool IsConvexCorner(Segment segment, bool atEnd, out Vector2 otherOutward)
        {
            var found = (atEnd ? _convexAtEnd : _convexAtStart)[segment.Id];
            otherOutward = found ?? Vector2.zero;
            return found.HasValue;
        }

        private bool FindConvexCorner(Segment segment, bool atEnd, out Vector2 otherOutward)
        {
            otherOutward = Vector2.zero;
            var all = room.Segments.All;
            var joint = (atEnd ? segment.B : segment.A).ToUnity();
            Segment? other = null;
            for (int i = 0; i < all.Count; i++)
            {
                var s = all[i];
                if (s.Id == segment.Id) continue;
                var candidate = atEnd ? s.A.ToUnity() : s.B.ToUnity();
                if ((candidate - joint).sqrMagnitude < 1e-6f) { other = s; break; }
            }
            if (other == null) return false;
            otherOutward = (-other.Value.Normal).ToUnity();

            var selfDir = (segment.B.ToUnity() - segment.A.ToUnity());
            var otherDir = (other.Value.B.ToUnity() - other.Value.A.ToUnity());
            var d1 = atEnd ? selfDir : otherDir;
            var d2 = atEnd ? otherDir : selfDir;
            float cross = d1.x * d2.y - d1.y * d2.x;
            return segment.InteriorIsLeft ? cross > 0f : cross < 0f;
        }

        // Writes COLOR.a = 0 across one chunk's own vertex range, and takes
        // the same stretch back out of the ledger - EchoScheduler calls this
        // when the player can no longer see a reveal by the time its echo
        // would have returned. The echo never came back, so the surface must
        // not show at all (findings.txt rule 1): not in the live ring, and
        // not later in the trail either, which is rebuilt from the ledger.
        // The retraction falls back to whatever earlier press had already
        // lit that stretch (RevealLedger.Retract), so an older, genuine
        // reveal keeps fading on its own schedule.
        public void SuppressChunk(ChunkAddress chunk)
        {
            SuppressLiveVertices(chunk.Slot, chunk.VertexStart, chunk.VertexCount);
            if (chunk.Recorded && _ledger.Retract(chunk.SegmentId, chunk.T0, chunk.T1)) RebuildTrailMesh();
        }

        private void SuppressLiveVertices(int slot, int vertexStart, int vertexCount)
        {
            var colors = _slotColors[slot];
            int end = Mathf.Min(vertexStart + vertexCount, colors.Count);
            for (int i = vertexStart; i < end; i++)
            {
                var c = colors[i];
                colors[i] = new Color(c.r, c.g, c.b, 0f);
            }
            _meshes[slot].SetColors(colors);
        }

        // Trail strip: rebuilt from the ledger, which accumulates reveals
        // from many different presses and remembers only each stretch's own
        // reveal time, not which press (or origin) produced it. Setting the
        // source to the chunk's own wall position makes the shader's
        // distance term 0, so its reconstructed reveal time collapses to
        // exactly the ledger's own stored value - the one physically
        // meaningful quantity a persisted reveal still carries.
        private void EmitChunkedStripTrail(Segment segment, float t0, float t1, float revealTime)
        {
            int chunks = ChunkCount(segment, t0, t1);
            var color = ColorFor(segment.MaterialId);
            var outward = (-segment.Normal).ToUnity();
            float glowRadius = tuning.revealStripeWidthPx * CameraRig.WorldPerPixel();
            for (int i = 0; i < chunks; i++)
            {
                float cs = t0 + (t1 - t0) * i / chunks;
                float ce = t0 + (t1 - t0) * (i + 1) / chunks;
                var startPos = segment.PointAt(cs).ToUnity();
                var endPos = segment.PointAt(ce).ToUnity();
                var selfSource = segment.PointAt((cs + ce) * 0.5f).ToUnity();
                AppendChunkVertices(startPos, endPos, outward, color, selfSource, revealTime, segment.Reflectivity);
                if (i == 0 && cs <= 1e-4f && IsConvexCorner(segment, atEnd: false, out var otherOutA))
                    AppendCornerGlow(startPos, outward, otherOutA, color, startPos, revealTime, segment.Reflectivity, glowRadius);
                if (i == chunks - 1 && ce >= 1f - 1e-4f && IsConvexCorner(segment, atEnd: true, out var otherOutB))
                    AppendCornerGlow(endPos, outward, otherOutB, color, endPos, revealTime, segment.Reflectivity, glowRadius);
            }
        }

        private void AppendChunkVertices(Vector2 start, Vector2 end, Vector2 outward, Color color,
            Vector2 source, float tPress, float reflectivity, bool near = false)
        {
            float nearFlag = near ? 1f : 0f;
            int baseIndex = _verts.Count;
            var c = new Color(color.r, color.g, color.b, 1f);
            var uv1 = new Vector4(source.x, source.y, tPress, reflectivity);

            _verts.Add(new Vector3(start.x, start.y, 0f)); // start, inner (crossT 0)
            _verts.Add(new Vector3(start.x, start.y, 0f)); // start, outer (crossT 1)
            _verts.Add(new Vector3(end.x, end.y, 0f));     // end, inner (crossT 0)
            _verts.Add(new Vector3(end.x, end.y, 0f));     // end, outer (crossT 1)

            _colors.Add(c); _colors.Add(c); _colors.Add(c); _colors.Add(c);

            _uv0.Add(new Vector4(0f, nearFlag, outward.x, outward.y));
            _uv0.Add(new Vector4(1f, nearFlag, outward.x, outward.y));
            _uv0.Add(new Vector4(0f, nearFlag, outward.x, outward.y));
            _uv0.Add(new Vector4(1f, nearFlag, outward.x, outward.y));

            _uv1.Add(uv1); _uv1.Add(uv1); _uv1.Add(uv1); _uv1.Add(uv1);

            _tris.Add(baseIndex + 0); _tris.Add(baseIndex + 1); _tris.Add(baseIndex + 2);
            _tris.Add(baseIndex + 1); _tris.Add(baseIndex + 3); _tris.Add(baseIndex + 2);
        }

        private const int CornerGlowSides = 8;

        // A small round, soft-edged patch centred exactly on a true wall
        // corner - bright at the centre, fading to nothing at glowRadius
        // via the same exp(-_GradientDecay * crossT) falloff the stripes
        // use (crossT 0 at the centre, 1 at the ring; outward is zero so
        // the shader's own extrusion term drops out and these vertices sit
        // exactly where placed). Bleeds over the notch an unmitred line
        // join leaves, without the wall's own straight edge moving.
        private void AppendCornerGlow(Vector2 corner, Vector2 outwardA, Vector2 outwardB, Color color, Vector2 source,
            float tPress, float reflectivity, float radius, bool near = false)
        {
            float nearFlag = near ? 1f : 0f;
            int baseIndex = _verts.Count;
            var c = new Color(color.r, color.g, color.b, 1f);
            var uv1 = new Vector4(source.x, source.y, tPress, reflectivity);

            _verts.Add(new Vector3(corner.x, corner.y, 0f));
            _colors.Add(c);
            _uv0.Add(new Vector4(0f, nearFlag, 0f, 0f));
            _uv1.Add(uv1);

            // Sweep the short way from one wall's outward normal to the
            // other's - at a convex corner that is the outside quadrant.
            float a0 = Mathf.Atan2(outwardA.y, outwardA.x);
            float sweep = Mathf.DeltaAngle(a0 * Mathf.Rad2Deg, Mathf.Atan2(outwardB.y, outwardB.x) * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            for (int i = 0; i <= CornerGlowSides; i++)
            {
                float angle = a0 + sweep * i / CornerGlowSides;
                var p = corner + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                _verts.Add(new Vector3(p.x, p.y, 0f));
                _colors.Add(c);
                _uv0.Add(new Vector4(1f, nearFlag, 0f, 0f));
                _uv1.Add(uv1);
            }

            for (int i = 0; i < CornerGlowSides; i++)
            {
                _tris.Add(baseIndex);
                _tris.Add(baseIndex + 1 + i);
                _tris.Add(baseIndex + 1 + i + 1);
            }
        }

        private void RebuildTrailMesh()
        {
            _verts.Clear();
            _colors.Clear();
            _uv0.Clear();
            _uv1.Clear();
            _tris.Clear();

            foreach (var segment in room.Segments.All)
            {
                int n = _ledger.IntervalCount(segment.Id);
                for (int i = 0; i < n; i++)
                {
                    // Draw both candidate reveal times - BlendOp Max keeps
                    // whichever reads brighter at any given frame, with no
                    // rebuild needed as either one's own age crosses into a
                    // brighter or dimmer band. RevealTime is often still in
                    // the future (fine: the shader simply won't light it
                    // until EchoTime catches up); PrevRevealTime is skipped
                    // when there has never been an earlier reveal to fall
                    // back on.
                    var (t0, t1, revealTime) = _ledger.IntervalAt(segment.Id, i);
                    EmitChunkedStripTrail(segment, t0, t1, revealTime);

                    float prevRevealTime = _ledger.PrevRevealTimeAt(segment.Id, i);
                    if (prevRevealTime > float.NegativeInfinity)
                        EmitChunkedStripTrail(segment, t0, t1, prevRevealTime);
                }
            }

            WriteMesh(_meshes[TrailSlot]);
        }

        private void WriteMesh(Mesh mesh)
        {
            mesh.Clear();
            mesh.SetVertices(_verts);
            mesh.SetColors(_colors);
            mesh.SetUVs(0, _uv0);
            mesh.SetUVs(1, _uv1);
            mesh.SetTriangles(_tris, 0);
            mesh.RecalculateBounds();
            MeshRebuildCount++;
        }


        // rgb for the COLOR channel: tuning.revealColor for a wall edge
        // (materialId 0), the EchoAudio material table's hue otherwise -
        // Stage 5's SurfaceAcoustics override is not implemented here (out
        // of this stage's scope, see the plan's §7/§11.4).
        private Color ColorFor(int materialId) => materialId == 0 ? tuning.revealColor : EchoAudio.ColorOf(materialId);

        private (int segmentId, float t) NearestSegmentPoint(Vector2 world)
        {
            var p = world.ToCore();
            int bestId = -1;
            float bestT = 0f;
            float bestDist = float.MaxValue;
            foreach (var seg in room.Segments.All)
            {
                var ab = seg.B - seg.A;
                float len2 = ab.SqrLength;
                float t = len2 < 1e-9f ? 0f : Vec2.Dot(p - seg.A, ab) / len2;
                float tc = Mathf.Clamp01(t);
                var closest = seg.A + ab * tc;
                float d = Vec2.Distance(p, closest);
                if (d < bestDist)
                {
                    bestDist = d;
                    bestId = seg.Id;
                    bestT = tc;
                }
            }
            return (bestId, bestT);
        }
    }
}
