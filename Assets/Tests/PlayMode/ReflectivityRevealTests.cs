using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using EchoLocation.Core;
using EchoLocation.Game;

namespace EchoLocation.Tests
{
    // Step 2 of the hotel-corridor work: a fully-absorbing wall must never
    // reveal at all; a partially-reflective wall still reveals, but with a
    // measurably lower reveal strength than a fully-reflective one.
    // Stage 6: probes SurfaceMemoryGpu.StateAt/BrightnessAt at points every
    // 0.25 m along each wall instead of the CPU SurfaceMemory's sample
    // indices; BrightnessAt is reflectivity x the hold/fade curve, the same
    // product the shader draws.
    public class ReflectivityRevealTests
    {
        private GameObject _roomGo, _waveGo, _gpuGo, _schedGo, _audioGo, _playerGo;
        private RoomBuilder _room;
        private WaveSystem _wave;
        private SurfaceMemoryGpu _gpu;
        private EchoScheduler _sched;
        private EchoAudio _audio;
        private TuningAsset _tuning;

        private const float WaveSpeed = 5f;
        private const float LifeSeconds = 1.5f;
        private const float BounceKeep = 0.6f;

        // Room centres (see HotelLayout.Build's room/top reflectivity
        // assignment order): bottom room 0 (cx=0) is 1.0, bottom room 2
        // (cx=11) is 0.2, top room 2 (cx=13.75) is 0.0.
        private static readonly Vector2 FullReflectivityRoomCentre = new Vector2(0f, -3.25f);
        private static readonly Vector2 PartialReflectivityRoomCentre = new Vector2(11f, -3.25f);
        private static readonly Vector2 ZeroReflectivityRoomCentre = new Vector2(13.75f, 3.25f);

        private static readonly Vector2 FullWallLeft = new Vector2(-2f, -4.75f);
        private static readonly Vector2 FullWallRight = new Vector2(2f, -4.75f);
        private static readonly Vector2 PartialWallLeft = new Vector2(9f, -4.75f);
        private static readonly Vector2 PartialWallRight = new Vector2(13f, -4.75f);
        private static readonly Vector2 ZeroWallLeft = new Vector2(11.75f, 4.75f);
        private static readonly Vector2 ZeroWallRight = new Vector2(15.75f, 4.75f);

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _tuning = ScriptableObject.CreateInstance<TuningAsset>();
            _tuning.waveSpeed = WaveSpeed;
            _tuning.lifeSeconds = LifeSeconds;
            _tuning.bounceKeep = BounceKeep;
            _tuning.holdSeconds = 4f;
            _tuning.fadeSeconds = 3f;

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

            var placeholderMat = new Material(Shader.Find("Sprites/Default"));
            _gpuGo = new GameObject("TestSurfaceMemoryGpu", typeof(SurfaceMemoryGpu));
            _gpu = _gpuGo.GetComponent<SurfaceMemoryGpu>();
            _gpu.tuning = _tuning;
            _gpu.room = _room;
            _gpu.revealMaterial = placeholderMat;
            _gpu.trailMaterial = placeholderMat;
            _gpu.Initialize();

            // EchoAudio.Awake() reads tuning immediately, and
            // EchoScheduler.Awake() immediately subscribes to waveSystem -
            // both run synchronously the instant AddComponent attaches them
            // to an active GameObject, before the next line could assign
            // those fields. Build each one inactive, wire it up, then
            // activate - the same seam Unity itself requires for
            // Awake-time dependencies set up outside the Inspector.
            _audioGo = new GameObject("TestAudio");
            _audioGo.SetActive(false);
            _audio = _audioGo.AddComponent<EchoAudio>();
            _audio.tuning = _tuning;
            _audio.room = _room;
            _audioGo.SetActive(true);

            _playerGo = new GameObject("TestPlayer");

            _schedGo = new GameObject("TestScheduler");
            _schedGo.SetActive(false);
            _sched = _schedGo.AddComponent<EchoScheduler>();
            _sched.tuning = _tuning;
            _sched.room = _room;
            _sched.waveSystem = _wave;
            _sched.surfaceMemoryGpu = _gpu;
            _sched.echoAudio = _audio;
            _sched.player = _playerGo.transform;
            _schedGo.SetActive(true);

            DebugSeams.AdvanceClock(0f);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            ClockDriver.EchoClock.Manual = false;
            Object.Destroy(_roomGo);
            Object.Destroy(_waveGo);
            Object.Destroy(_gpuGo);
            Object.Destroy(_schedGo);
            Object.Destroy(_audioGo);
            Object.Destroy(_playerGo);
            Object.Destroy(_tuning);
            yield return null;
        }

        private IEnumerator VoiceAndDrain(Vector2 at)
        {
            _playerGo.transform.position = at;
            yield return null;
            _wave.EmitVoice(at);
            yield return null;
            // Every echo that can come back at all is home within
            // 2 * reach / waveSpeed (~1.1 s here); 2 s lets them all arrive
            // while still well inside holdSeconds (4), so a lit point reads
            // at its full hold brightness - reflectivity x 1.
            DebugSeams.AdvanceClock(2f);
            for (int i = 0; i < 40; i++) yield return null;
        }

        [UnityTest]
        public IEnumerator FullReflectivityWall_Reveals_WithFullStrength()
        {
            yield return VoiceAndDrain(FullReflectivityRoomCentre);

            var probes = RevealProbe.PointsOn(FullWallLeft, FullWallRight);
            Assert.Greater(probes.Count, 0, "vacuity guard");

            bool anyRevealed = false;
            foreach (var p in probes)
            {
                if (_gpu.StateAt(p) == MemoryState.Forgotten) continue;
                anyRevealed = true;
                Assert.AreEqual(1f, _gpu.BrightnessAt(p), 0.05f,
                    $"point {p} on the fully-reflective far wall must reveal at full strength");
            }
            Assert.IsTrue(anyRevealed, "the fully-reflective wall must reveal at least one point (control case)");
        }

        [UnityTest]
        public IEnumerator ZeroReflectivityWall_NeverReveals()
        {
            yield return VoiceAndDrain(ZeroReflectivityRoomCentre);

            var probes = RevealProbe.PointsOn(ZeroWallLeft, ZeroWallRight);
            Assert.Greater(probes.Count, 0, "vacuity guard");
            Assert.Greater(RevealProbe.CountLit(_gpu, _room), 0,
                "vacuity guard: the press must light something else in this room, or 'nothing on the far wall' proves nothing");

            foreach (var p in probes)
            {
                Assert.AreEqual(MemoryState.Forgotten, _gpu.StateAt(p),
                    $"point {p} on the fully-absorbing far wall must never reveal");
                Assert.AreEqual(0f, _gpu.BrightnessAt(p), 1e-5f);
            }
        }

        [UnityTest]
        public IEnumerator PartialReflectivityWall_Reveals_ButAtMeasurablyLowerStrength()
        {
            yield return VoiceAndDrain(PartialReflectivityRoomCentre);

            var probes = RevealProbe.PointsOn(PartialWallLeft, PartialWallRight);
            Assert.Greater(probes.Count, 0, "vacuity guard");

            bool anyRevealed = false;
            foreach (var p in probes)
            {
                if (_gpu.StateAt(p) == MemoryState.Forgotten) continue;
                anyRevealed = true;
                float strength = _gpu.BrightnessAt(p);
                Assert.AreEqual(0.2f, strength, 0.05f,
                    $"point {p} on the 20%-reflective far wall must reveal at ~0.2 strength");
                Assert.Less(strength, 1f, "must be measurably lower than the full-reflectivity control case");
            }
            Assert.IsTrue(anyRevealed, "the 20%-reflective wall must still reveal at least one point");
        }
    }
}
