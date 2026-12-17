using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using EchoLocation.Core;
using EchoLocation.Game;

namespace EchoLocation.Tests
{
    // Stage 2 (SurfaceMemoryGpu): the mesh-level contract the SurfaceReveal
    // shader consumes - this is the TDD exception's "mesh data the shader
    // consumes" surface (shaders themselves are not unit-testable here).
    public class SurfaceMemoryGpuTests
    {
        private GameObject _roomGo, _gpuGo;
        private RoomBuilder _room;
        private TuningAsset _tuning;
        private SurfaceMemoryGpu _gpu;

        // Same HotelCorridor room and tuning as ReflectivityRevealTests, so
        // "the segment's own reflectivity" has a real (non-1.0) value to
        // assert against.
        private const float WaveSpeed = 5f;
        private const float LifeSeconds = 1.5f;
        private const float BounceKeep = 0.6f;

        private static readonly Vector2 FullReflectivityRoomCentre = new Vector2(0f, -3.25f);
        private static readonly Vector2 PartialReflectivityRoomCentre = new Vector2(11f, -3.25f);
        private static readonly Vector2 PartialWallMidpoint = new Vector2(11f, -4.75f); // reflectivity 0.2
        private static readonly Vector2 OtherRoomCentre = new Vector2(2.75f, 3.25f); // top room index 1, reflectivity 0.8

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _tuning = ScriptableObject.CreateInstance<TuningAsset>();
            _tuning.waveSpeed = WaveSpeed;
            _tuning.lifeSeconds = LifeSeconds;
            _tuning.bounceKeep = BounceKeep;
            _tuning.holdSeconds = 4f;
            _tuning.fadeSeconds = 3f;
            _tuning.revealChunkMeters = 0.5f;

            _roomGo = new GameObject("TestRoom", typeof(RoomBuilder));
            _room = _roomGo.GetComponent<RoomBuilder>();
            _room.tuning = _tuning;
            _room.layout = LayoutKind.HotelCorridor;
            _room.spawnObjects = false;
            _room.Build();

            var placeholderMat = new Material(Shader.Find("Sprites/Default"));
            _gpuGo = new GameObject("TestSurfaceMemoryGpu", typeof(SurfaceMemoryGpu));
            _gpu = _gpuGo.GetComponent<SurfaceMemoryGpu>();
            _gpu.tuning = _tuning;
            _gpu.room = _room;
            _gpu.revealMaterial = placeholderMat;
            _gpu.trailMaterial = placeholderMat;
            _gpu.Initialize();

            DebugSeams.AdvanceClock(0f); // engage manual clock mode for deterministic timing
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            ClockDriver.EchoClock.Manual = false;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Press_BuildsOneChunkedStrip_PerVisibleInterval_WithNoChunkLongerThanHalfAMetre()
        {
            var origin = FullReflectivityRoomCentre;
            _gpu.Press(origin, pressTime: 0f);

            var intervals = new List<VisibleInterval>();
            float maxRadius = WaveMath.LifeDistance(_tuning.waveSpeed, _tuning.lifeSeconds);
            Visibility.Compute(origin.ToCore(), _room.Segments, maxRadius, intervals);
            Assert.Greater(intervals.Count, 0, "vacuity guard: nothing visible from the room centre");

            var mesh = _gpu.SlotMesh(_gpu.LastPressSlot);
            var verts = new List<Vector3>();
            mesh.GetVertices(verts);
            Assert.Greater(verts.Count, 0, "the press produced no geometry at all");

            // Walk the chunks by their own mesh addresses: the mesh also
            // holds corner-glow fans (PR 12), so it is not one long run of
            // 4-vertex chunks.
            Assert.Greater(_gpu.LastPressChunks.Count, 0, "vacuity guard: the press recorded no chunks");
            foreach (var chunk in _gpu.LastPressChunks)
            {
                Assert.AreEqual(4, chunk.VertexCount, "every chunk must emit exactly 4 vertices");
                int i = chunk.VertexStart;
                // Inner/outer share the wall-space position at each end -
                // the outward offset is applied in the vertex shader, not
                // baked into POSITION (plan's §3 mesh layout).
                Assert.AreEqual(verts[i], verts[i + 1], "start inner/outer must share one position");
                Assert.AreEqual(verts[i + 2], verts[i + 3], "end inner/outer must share one position");
                float chunkLength = Vector3.Distance(verts[i], verts[i + 2]);
                Assert.LessOrEqual(chunkLength, _tuning.revealChunkMeters + 1e-3f,
                    $"chunk at vertex {i} is {chunkLength:F3}m long, longer than revealChunkMeters");
            }

            yield return null;
        }

        [UnityTest]
        public IEnumerator Press_WritesSourceTPressAndReflectivity_IntoUv1()
        {
            var origin = PartialReflectivityRoomCentre;
            const float pressTime = 2.5f;
            _gpu.Press(origin, pressTime);

            var mesh = _gpu.SlotMesh(_gpu.LastPressSlot);
            var uv1 = new List<Vector4>();
            mesh.GetUVs(1, uv1);
            Assert.Greater(uv1.Count, 0);

            bool sawPartialReflectivity = false;
            bool sawFullReflectivity = false;
            foreach (var uv in uv1)
            {
                Assert.AreEqual(origin.x, uv.x, 1e-3f, "uv1.x must be the press origin's x");
                Assert.AreEqual(origin.y, uv.y, 1e-3f, "uv1.y must be the press origin's y");
                Assert.AreEqual(pressTime, uv.z, 1e-4f, "uv1.z must be the press time");
                if (Mathf.Abs(uv.w - 0.2f) < 1e-3f) sawPartialReflectivity = true;
                if (Mathf.Abs(uv.w - 1.0f) < 1e-3f) sawFullReflectivity = true;
            }

            Assert.IsTrue(sawPartialReflectivity, "the room's 0.2-reflectivity far wall must carry its own value in uv1.w");
            Assert.IsTrue(sawFullReflectivity, "the room's other (1.0-reflectivity) walls must carry their own value in uv1.w");
            yield return null;
        }

        [UnityTest]
        public IEnumerator StateAt_FollowsHoldThenFadeThenForgotten()
        {
            float pressTime = ClockDriver.EchoClock.Now;
            _gpu.Press(PartialReflectivityRoomCentre, pressTime);
            yield return null;

            DebugSeams.AdvanceClock(1f); // well within hold=4, even after the short travel delay
            yield return null;
            Assert.AreEqual(MemoryState.Hold, _gpu.StateAt(PartialWallMidpoint));
            // Full hold brightness times the wall's own 0.2 reflectivity -
            // the same product SurfaceReveal.shader draws.
            Assert.AreEqual(0.2f, _gpu.BrightnessAt(PartialWallMidpoint), 1e-4f);

            DebugSeams.AdvanceClock(4.5f); // now = pressTime + 5.5s, squarely mid-fade (hold=4, fade=3)
            yield return null;
            Assert.AreEqual(MemoryState.Fade, _gpu.StateAt(PartialWallMidpoint));
            float midBrightness = _gpu.BrightnessAt(PartialWallMidpoint);
            Assert.Greater(midBrightness, 0f);
            Assert.Less(midBrightness, 0.2f);

            DebugSeams.AdvanceClock(4.5f); // now = pressTime + 10s, well past hold+fade=7
            yield return null;
            Assert.AreEqual(MemoryState.Forgotten, _gpu.StateAt(PartialWallMidpoint));
            Assert.AreEqual(0f, _gpu.BrightnessAt(PartialWallMidpoint), 1e-5f);
        }

        [UnityTest]
        public IEnumerator MeshRebuildCount_DoesNotIncrease_OverThirtyIdleFrames_AfterAPress()
        {
            _gpu.Press(FullReflectivityRoomCentre, pressTime: 0f);
            yield return null;
            int countAfterPress = _gpu.MeshRebuildCount;
            Assert.Greater(countAfterPress, 0, "a press must rebuild at least one mesh");

            for (int i = 0; i < 30; i++) yield return null;

            Assert.AreEqual(countAfterPress, _gpu.MeshRebuildCount,
                "no mesh may be rebuilt by merely letting frames pass - SurfaceMemoryGpu has no LateUpdate");
        }

        [UnityTest]
        public IEnumerator RingBuffer_KeepsAtMostFourPresses_AndTheTrailMeshSurvivesTheFifth()
        {
            // Press 1 reveals FullReflectivityRoomCentre's own far wall
            // (world y = -4.75, x in [-2,2] - HotelLayout's room 0).
            _gpu.Press(FullReflectivityRoomCentre, pressTime: 0f);
            int slotAfterPress1 = _gpu.LastPressSlot;
            Assert.AreEqual(0, slotAfterPress1);

            // Presses 2-5 all come from a different, mutually-occluded room,
            // so none of them touch room 0's far wall again.
            _gpu.Press(OtherRoomCentre, pressTime: 1f);
            Assert.AreEqual(1, _gpu.LastPressSlot);
            _gpu.Press(OtherRoomCentre, pressTime: 2f);
            Assert.AreEqual(2, _gpu.LastPressSlot);
            _gpu.Press(OtherRoomCentre, pressTime: 3f);
            Assert.AreEqual(3, _gpu.LastPressSlot);
            _gpu.Press(OtherRoomCentre, pressTime: 4f);
            Assert.AreEqual(0, _gpu.LastPressSlot, "the ring must wrap back to slot 0, overwriting press 1");
            yield return null;

            Assert.IsFalse(MeshContainsPointNear(_gpu.SlotMesh(0), new Vector2(0f, -4.75f), 0.3f),
                "slot 0 was overwritten by press 5 and must no longer show press 1's far wall");

            const int trailSlot = 4;
            Assert.IsTrue(MeshContainsPointNear(_gpu.SlotMesh(trailSlot), new Vector2(0f, -4.75f), 0.3f),
                "the trail mesh must still show press 1's far wall after it has fallen out of the ring");
        }

        // Gor, 17 Dec: "every wall the wave touches" lights. A wall in view
        // but beyond echo reach gets no live glow (the shader clips it), but
        // it is recorded and fades into the trail once its echo time has
        // passed - stage 6 had dropped these, and the walls stopped showing.
        [UnityTest]
        public IEnumerator Press_VisibleButOutOfReach_StillFadesIntoTheTrail()
        {
            var origin = FullReflectivityRoomCentre;
            float life = WaveMath.LifeDistance(_tuning.waveSpeed, _tuning.lifeSeconds);
            float reach = EchoReach.Radius(life, _tuning.bounceKeep);

            var intervals = new List<VisibleInterval>();
            Visibility.Compute(origin.ToCore(), _room.Segments, life, intervals);
            var farPoints = new List<Vector2>();
            foreach (var iv in intervals)
            {
                var seg = _room.Segments.All[iv.SegmentId];
                if (!RevealGate.PassesReflectivity(seg.Reflectivity)) continue;
                for (float t = iv.T0 + 0.01f; t <= iv.T1 - 0.01f; t += 0.02f)
                {
                    var p = seg.PointAt(t).ToUnity();
                    if (Vector2.Distance(origin, p) > reach + 0.1f) farPoints.Add(p);
                }
            }
            Assert.Greater(farPoints.Count, 0, "vacuity guard: some visible wall must lie beyond echo reach from here");

            _gpu.Press(origin, ClockDriver.EchoClock.Now);
            DebugSeams.AdvanceClock(2f * life / _tuning.waveSpeed + 0.1f); // every echo time has passed, still inside hold
            yield return null;

            int lit = 0;
            foreach (var p in farPoints) if (_gpu.StateAt(p) != MemoryState.Forgotten) lit++;
            Assert.AreEqual(farPoints.Count, lit, "every visible wall beyond echo reach must be recorded");

            var trail = new List<Vector3>();
            _gpu.SlotMesh(4).GetVertices(trail);
            bool trailReachesFar = false;
            foreach (var v in trail)
                if (Vector2.Distance(origin, v) > reach + 0.2f) { trailReachesFar = true; break; }
            Assert.IsTrue(trailReachesFar, "the trail must draw walls beyond echo reach");
        }

        // Gor, 17 Dec: walls beyond echo reach must show "as the wave touches
        // them" - on the outgoing wave's one-way time, not popping in at the
        // round-trip echo time.
        [UnityTest]
        public IEnumerator Press_OutOfReachWall_LightsWhenTheWaveTouchesIt_NotAtEchoTime()
        {
            var origin = FullReflectivityRoomCentre;
            float life = WaveMath.LifeDistance(_tuning.waveSpeed, _tuning.lifeSeconds);
            float reach = EchoReach.Radius(life, _tuning.bounceKeep);

            var intervals = new List<VisibleInterval>();
            Visibility.Compute(origin.ToCore(), _room.Segments, life, intervals);
            Vector2 target = default;
            float targetDist = float.MaxValue;
            foreach (var iv in intervals)
            {
                var seg = _room.Segments.All[iv.SegmentId];
                if (!RevealGate.PassesReflectivity(seg.Reflectivity)) continue;
                for (float t = iv.T0 + 0.05f; t <= iv.T1 - 0.05f; t += 0.02f)
                {
                    var p = seg.PointAt(t).ToUnity();
                    float d = Vector2.Distance(origin, p);
                    if (d > reach + 0.8f && d < targetDist) { target = p; targetDist = d; }
                }
            }
            Assume.That(targetDist, Is.LessThan(life), "vacuity guard: a visible wall point beyond echo reach");

            float speed = _tuning.waveSpeed;
            _gpu.Press(origin, ClockDriver.EchoClock.Now);
            DebugSeams.AdvanceClock(targetDist / speed - 0.1f);
            yield return null;
            Assert.AreEqual(MemoryState.Forgotten, _gpu.StateAt(target), "not lit before the wave gets there");

            DebugSeams.AdvanceClock(0.1f + 0.6f / speed); // the wave has now swept past the whole 0.5 m chunk
            yield return null;
            Assert.Less(targetDist / speed + 0.6f / speed, 2f * targetDist / speed, "test geometry: touch time must be well before echo time");
            Assert.AreNotEqual(MemoryState.Forgotten, _gpu.StateAt(target),
                "a far wall must light as the wave touches it, not wait for an echo that never comes");
        }

        // Gor's playtest, 17 Dec: "empty corners, outside of room". The two
        // outward stripes at a convex corner leave a square notch; the corner
        // glow must fill it out to the stripe's full width, and only on the
        // outside - never spill into the room.
        [UnityTest]
        public IEnumerator ConvexCorner_GlowFillsTheOutsideNotch_AndNeverSpillsIntoTheRoom()
        {
            var origin = new Vector2(-2f, 0f);
            var corner = new Vector2(-3f, -1.25f); // corridor's far-left bottom corner, convex
            _gpu.Press(origin, ClockDriver.EchoClock.Now);
            yield return null;

            var verts = new List<Vector3>();
            _gpu.SlotMesh(_gpu.LastPressSlot).GetVertices(verts);
            var layout = HotelLayout.Default;

            // The glow's radius follows the camera (stripe width in pixels),
            // which depends on whatever camera and screen the run has.
            float glowRadius = _tuning.revealStripeWidthPx * CameraRig.WorldPerPixel();
            float farthestOutside = 0f;
            var diagonal = new Vector2(-1f, -1f).normalized; // outside quadrant of that corner
            foreach (var v in verts)
            {
                var p = (Vector2)v;
                Assert.IsFalse(StrictlyInside(layout.Points, p, 0.01f), $"glow vertex {p} is inside the room");
                var rel = p - corner;
                if (rel.magnitude > 1e-4f && rel.magnitude <= glowRadius + 1e-3f && Vector2.Dot(rel.normalized, diagonal) > 0.99f)
                    farthestOutside = Mathf.Max(farthestOutside, rel.magnitude);
            }
            Assert.Greater(farthestOutside, 0f, "the corner must get a glow on the outside diagonal");
        }

        private static bool StrictlyInside(Vec2[] poly, Vector2 p, float margin)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                var a = poly[i].ToUnity();
                var b = poly[j].ToUnity();
                var ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                if (Vector2.Distance(p, a + ab * t) < margin) return false;
                if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
            }
            return inside;
        }

        [UnityTest]
        public IEnumerator Press_ZeroReflectivityWall_NeverEntersTheLedger()
        {
            var zeroRoomCentre = new Vector2(13.75f, 3.25f); // top room 2, its far wall is 0.0
            var zeroWallMidpoint = new Vector2(13.75f, 4.75f);
            _gpu.Press(zeroRoomCentre, ClockDriver.EchoClock.Now);
            DebugSeams.AdvanceClock(2f);
            yield return null;

            Assert.AreEqual(MemoryState.Forgotten, _gpu.StateAt(zeroWallMidpoint));
            Assert.AreNotEqual(MemoryState.Forgotten, _gpu.StateAt(new Vector2(11.75f, 3.25f)),
                "control: the same room's 1.0 side wall, as close, must reveal");
        }

        private static bool MeshContainsPointNear(Mesh mesh, Vector2 point, float tolerance)
        {
            var verts = new List<Vector3>();
            mesh.GetVertices(verts);
            foreach (var v in verts)
            {
                if (Vector2.Distance(v, point) <= tolerance) return true;
            }
            return false;
        }
    }
}
