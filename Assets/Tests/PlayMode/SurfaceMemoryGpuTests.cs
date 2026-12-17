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
            Assert.AreEqual(0, verts.Count % 4, "every chunk must emit exactly 4 vertices");

            for (int i = 0; i < verts.Count; i += 4)
            {
                // Inner/outer share the wall-space position at each end -
                // the outward offset is applied in the vertex shader, not
                // baked into POSITION (plan's §3 mesh layout).
                Assert.AreEqual(verts[i], verts[i + 1], "start inner/outer must share one position");
                Assert.AreEqual(verts[i + 2], verts[i + 3], "end inner/outer must share one position");
                float chunkLength = Vector3.Distance(verts[i], verts[i + 2]);
                Assert.LessOrEqual(chunkLength, _tuning.revealChunkMeters + 1e-3f,
                    $"chunk {i / 4} is {chunkLength:F3}m long, longer than revealChunkMeters");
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

        // The trail is rebuilt from the ledger with each chunk as its own
        // source (distance 0), so the shader's reach clip never applies to
        // it: anything the ledger holds shows in the trail. A wall that is in
        // view but beyond echo reach must therefore never be recorded.
        [UnityTest]
        public IEnumerator Press_VisibleButOutOfReach_NeverEntersTheLedgerOrTheTrail()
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
                for (float t = iv.T0; t <= iv.T1; t += 0.02f)
                {
                    var p = seg.PointAt(t).ToUnity();
                    if (Vector2.Distance(origin, p) > reach + 0.1f) farPoints.Add(p);
                }
            }
            Assert.Greater(farPoints.Count, 0, "vacuity guard: some visible wall must lie beyond echo reach from here");

            _gpu.Press(origin, ClockDriver.EchoClock.Now);
            DebugSeams.AdvanceClock(2f); // every in-reach echo has arrived, still inside hold
            yield return null;

            foreach (var p in farPoints)
            {
                Assert.AreEqual(MemoryState.Forgotten, _gpu.StateAt(p), $"{p} is beyond echo reach and must not be recorded");
            }

            var trail = new List<Vector3>();
            _gpu.SlotMesh(4).GetVertices(trail);
            Assert.Greater(trail.Count, 0, "vacuity guard: the in-reach walls must be in the trail");
            foreach (var v in trail)
            {
                // + 0.2 m: corner glow vertices sit a small radius off the corner itself.
                Assert.LessOrEqual(Vector2.Distance(origin, v), reach + 0.2f,
                    $"trail vertex {v} lies beyond echo reach - the trail would draw a wall the echo never came back from");
            }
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
