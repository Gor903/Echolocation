using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using EchoLocation.Core;
using EchoLocation.Game;

namespace EchoLocation.Tests
{
    // WaveRendererGpu builds one triangle fan (direct + mirrors) per voice
    // press straight from WaveSystem.ActiveVisibilityWaves. These tests
    // build their own isolated room/wave/renderer trio rather than loading
    // a full scene.
    public class WaveRendererGpuTests
    {
        private GameObject _roomGo, _waveGo, _rendererGo;
        private RoomBuilder _room;
        private WaveSystem _wave;
        private WaveRendererGpu _renderer;
        private TuningAsset _tuning;

        private const float WaveSpeed = 5f;
        private const float LifeSeconds = 1.5f;
        private const float BounceKeep = 0.6f;

        // Same room centres as ReflectivityRevealTests/WaveReflectivityTests
        // (HotelLayout.Default's room/top reflectivity assignment order):
        // bottom room 0 (cx=0) is 1.0, bottom room 2 (cx=11) is 0.2, top room
        // 2 (cx=13.75) is 0.0.
        private static readonly Vector2 PartialReflectivityRoomCentre = new Vector2(11f, -3.25f);
        private static readonly Vector2 ZeroReflectivityRoomCentre = new Vector2(13.75f, 3.25f);
        private static readonly Vector2 ZeroWallLeft = new Vector2(11.75f, 4.75f);
        private static readonly Vector2 ZeroWallRight = new Vector2(15.75f, 4.75f);
        private static readonly Vector2 PartialWallLeft = new Vector2(9f, -4.75f);
        private static readonly Vector2 PartialWallRight = new Vector2(13f, -4.75f);

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _tuning = ScriptableObject.CreateInstance<TuningAsset>();
            _tuning.waveSpeed = WaveSpeed;
            _tuning.lifeSeconds = LifeSeconds;
            _tuning.bounceKeep = BounceKeep;

            _roomGo = new GameObject("TestRoom", typeof(RoomBuilder));
            _room = _roomGo.GetComponent<RoomBuilder>();
            _room.tuning = _tuning;
            _room.layout = LayoutKind.HotelCorridor;
            _room.spawnObjects = false;
            _room.Build();

            _waveGo = new GameObject("TestWave", typeof(WaveSystem));
            _wave = _waveGo.GetComponent<WaveSystem>();
            _wave.tuning = _tuning;
            _wave.room = _room;

            var mat = new Material(Shader.Find("Sprites/Default"));
            _rendererGo = new GameObject("TestWaveRendererGpu", typeof(MeshFilter), typeof(MeshRenderer), typeof(WaveRendererGpu));
            _renderer = _rendererGo.GetComponent<WaveRendererGpu>();
            _renderer.tuning = _tuning;
            _renderer.waveSystem = _wave;
            _renderer.material = mat;

            DebugSeams.AdvanceClock(0f);
            yield return null; // let Awake run before the first press
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            ClockDriver.EchoClock.Manual = false;
            Object.Destroy(_roomGo);
            Object.Destroy(_waveGo);
            Object.Destroy(_rendererGo);
            Object.Destroy(_tuning);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Press_BuildsOneTriangleFan_WhoseVertexCountMatchesTheVisibilityPolygon()
        {
            _wave.EmitVoice(PartialReflectivityRoomCentre);
            yield return null; // let WaveRendererGpu.LateUpdate rebuild

            var vwave = _wave.ActiveVisibilityWaves[_wave.ActiveVisibilityWaves.Count - 1];
            Assert.GreaterOrEqual(vwave.Fan.Length, 3, "vacuity guard: a real room must produce a non-degenerate fan");

            var mesh = _rendererGo.GetComponent<MeshFilter>().sharedMesh;
            var verts = new List<Vector3>();
            mesh.GetVertices(verts);

            // The direct fan is always laid down first: vertex 0 is the
            // wave's own origin, vertices 1..n are its visibility polygon,
            // in order - regardless of whatever mirror fans follow.
            Assert.GreaterOrEqual(verts.Count, vwave.Fan.Length + 1);
            AssertClose(vwave.Origin, verts[0]);
            for (int i = 0; i < vwave.Fan.Length; i++)
            {
                AssertClose(vwave.Fan[i], verts[i + 1]);
            }
        }

        [UnityTest]
        public IEnumerator MeshRebuildCount_IsOnePerPress_NotOnePerFrame()
        {
            _wave.EmitVoice(PartialReflectivityRoomCentre);
            yield return null;
            Assert.AreEqual(1, _renderer.MeshRebuildCount);

            for (int i = 0; i < 30; i++) yield return null;
            Assert.AreEqual(1, _renderer.MeshRebuildCount, "no mesh rebuild should happen on an idle frame");

            _wave.EmitVoice(PartialReflectivityRoomCentre);
            yield return null;
            Assert.AreEqual(2, _renderer.MeshRebuildCount, "a second press must rebuild exactly once more");
        }

        // The finished wave's mesh is not drawn any more (it covered most
        // of the screen every frame: GPU load on the phone, Gor 17 Dec).
        [UnityTest]
        public IEnumerator FinishedWave_IsNotDrawn_UntilTheNextPress()
        {
            var meshRenderer = _rendererGo.GetComponent<MeshRenderer>();
            _wave.EmitVoice(PartialReflectivityRoomCentre);
            yield return null;
            Assert.IsTrue(meshRenderer.enabled, "a running wave is drawn");

            DebugSeams.AdvanceClock(LifeSeconds + 0.1f);
            yield return null; // resumes before LateUpdate: let a whole frame pass
            yield return null;
            Assert.AreEqual(0, _wave.ActiveVisibilityWaves.Count);
            Assert.IsFalse(meshRenderer.enabled, "a finished wave must not be drawn");

            _wave.EmitVoice(PartialReflectivityRoomCentre);
            yield return null;
            yield return null;
            Assert.IsTrue(meshRenderer.enabled, "the next press is drawn again");
        }

        [UnityTest]
        public IEnumerator EveryFanVertex_CarriesTheSourceAndPressTime_InUv0()
        {
            DebugSeams.AdvanceClock(1.25f);
            _wave.EmitVoice(PartialReflectivityRoomCentre);
            yield return null;

            var vwave = _wave.ActiveVisibilityWaves[_wave.ActiveVisibilityWaves.Count - 1];
            var mesh = _rendererGo.GetComponent<MeshFilter>().sharedMesh;
            var uv0 = new List<Vector4>();
            mesh.GetUVs(0, uv0);

            for (int i = 0; i <= vwave.Fan.Length; i++)
            {
                Assert.AreEqual(vwave.Origin.X, uv0[i].x, 1e-3f);
                Assert.AreEqual(vwave.Origin.Y, uv0[i].y, 1e-3f);
                Assert.AreEqual(vwave.StartTime, uv0[i].z, 1e-3f);
            }
        }

        [UnityTest]
        public IEnumerator ReflectiveWall_AddsAMirrorFan_AndAZeroReflectivityWallDoesNot()
        {
            int partialWallSegmentId = FindSegmentNear(_room.Segments, PartialWallLeft, PartialWallRight);
            int zeroWallSegmentId = FindSegmentNear(_room.Segments, ZeroWallLeft, ZeroWallRight);
            Assert.GreaterOrEqual(partialWallSegmentId, 0, "vacuity guard: couldn't find the 20%-reflective wall segment");
            Assert.GreaterOrEqual(zeroWallSegmentId, 0, "vacuity guard: couldn't find the 0%-reflective wall segment");

            _wave.EmitVoice(PartialReflectivityRoomCentre);
            yield return null;
            var fromPartial = _wave.ActiveVisibilityWaves[_wave.ActiveVisibilityWaves.Count - 1];
            Assert.IsTrue(HasMirrorForSegment(fromPartial, partialWallSegmentId),
                "the 20%-reflective wall must produce a mirror fan when it's visible");

            _wave.EmitVoice(ZeroReflectivityRoomCentre);
            yield return null;
            var fromZero = _wave.ActiveVisibilityWaves[_wave.ActiveVisibilityWaves.Count - 1];
            Assert.IsFalse(HasMirrorForSegment(fromZero, zeroWallSegmentId),
                "the 0%-reflective wall must never produce a mirror fan");
        }

        [UnityTest]
        public IEnumerator MirrorFanCount_IsCappedAtEight_InTheHotelCorridor()
        {
            // Somewhere in the middle of the corridor sees many segments at
            // once - nearly all of them reflectivity 1.0 by default (only
            // one edge in the whole layout is ever below that).
            var corridorMidpoint = new Vector2(5.5f, 0f);

            var intervals = new List<VisibleInterval>();
            var poly = Visibility.Compute(corridorMidpoint.ToCore(), _room.Segments, WaveMath.LifeDistance(WaveSpeed, LifeSeconds), intervals);
            int reflectiveCount = 0;
            foreach (var iv in intervals)
            {
                if (RevealGate.PassesReflectivity(_room.Segments.All[iv.SegmentId].Reflectivity)) reflectiveCount++;
            }
            Assert.Greater(reflectiveCount, 8, "vacuity guard: this vantage point must see more than 8 reflective segments");

            _wave.EmitVoice(corridorMidpoint);
            yield return null;
            var vwave = _wave.ActiveVisibilityWaves[_wave.ActiveVisibilityWaves.Count - 1];
            Assert.AreEqual(8, vwave.Mirrors.Length, "mirror fans must be capped at 8 per press");
        }

        [UnityTest]
        public IEnumerator WaveRingMaterial_HasAnAssetBackedShader_ThatIsSupported()
        {
            // D8/the stated shader-stripping risk: a shader with no
            // serialized-asset reference is stripped from a release build
            // and Shader.Find returns null on device. This locks in that
            // Assets/Materials/WaveRing.mat (created once by
            // SceneBuilder.LoadOrCreateWaveRingMaterial, committed to the
            // repo) stays reachable and its shader compiles on this platform.
#if UNITY_EDITOR
            var mat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/WaveRing.mat");
            Assert.IsNotNull(mat, "Assets/Materials/WaveRing.mat must exist - run SceneBuilder.BuildScenes to (re)create it");
            Assert.IsNotNull(mat.shader, "WaveRing.mat must have a shader assigned");
            Assert.IsTrue(mat.shader.isSupported, "EchoLocation/WaveRing must be supported on this platform");
#endif
            yield return null;
        }

        private static bool HasMirrorForSegment(WaveSystem.VisibilityWave wave, int segmentId)
        {
            foreach (var m in wave.Mirrors)
            {
                if (m.SegmentId == segmentId) return true;
            }
            return false;
        }

        private static int FindSegmentNear(RoomSegments segments, Vector2 a, Vector2 b, float tol = 0.05f)
        {
            foreach (var seg in segments.All)
            {
                var segA = seg.A.ToUnity();
                var segB = seg.B.ToUnity();
                bool forward = Vector2.Distance(segA, a) < tol && Vector2.Distance(segB, b) < tol;
                bool reverse = Vector2.Distance(segA, b) < tol && Vector2.Distance(segB, a) < tol;
                if (forward || reverse) return seg.Id;
            }
            return -1;
        }

        private static void AssertClose(Vec2 expected, Vector3 actual, float tol = 1e-3f)
        {
            Assert.AreEqual(expected.X, actual.x, tol);
            Assert.AreEqual(expected.Y, actual.y, tol);
        }
    }
}
