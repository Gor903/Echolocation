using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using EchoLocation.Core;
using EchoLocation.Game;

namespace EchoLocation.Tests
{
    // findings.txt rule 3: a wave that touches one surface and then another
    // must not reveal the second one. Moved here from RevealGatingTests,
    // where it passed vacuously: that heptagon is too small for a single
    // reflection to reach anything the direct wave can't (checked by brute
    // force over its floor), and the CPU SurfaceMemory it read was never
    // fed once the GPU path was on.
    //
    // This room is built for the purpose: 4 x 2 m with a thin wall
    // ("the fin") sticking up from the floor at x = 2, 1.25 m tall. From
    // the left half, the floor and the right wall beyond the fin are out of
    // direct view, but a wave bouncing once off the ceiling reaches them
    // within its budget at the shipped tuning (5 m/s, 1.5 s, bounceKeep 0.6)
    // - BounceGeometry finds 15 such points from Origin, checked offline
    // against the same Core code.
    public class BouncedRevealTests
    {
        private GameObject _roomGo, _waveGo, _gpuGo, _audioGo, _schedGo, _playerGo;
        private RoomBuilder _room;
        private WaveSystem _wave;
        private SurfaceMemoryGpu _gpu;
        private EchoAudio _audio;
        private EchoScheduler _sched;
        private TuningAsset _tuning;

        private static readonly Vector2[] FinRoom =
        {
            new Vector2(0f, 0f), new Vector2(1.95f, 0f), new Vector2(1.95f, 1.25f), new Vector2(2.05f, 1.25f),
            new Vector2(2.05f, 0f), new Vector2(4f, 0f), new Vector2(4f, 2f), new Vector2(0f, 2f),
        };
        private static readonly Vector2 Origin = new Vector2(1f, 0.5f);

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _tuning = ScriptableObject.CreateInstance<TuningAsset>();
            _tuning.waveSpeed = 5f;
            _tuning.lifeSeconds = 1.5f;
            _tuning.bounceKeep = 0.6f;
            _tuning.holdSeconds = 4f;
            _tuning.fadeSeconds = 3f;

            _roomGo = new GameObject("TestFinRoom", typeof(RoomBuilder));
            _room = _roomGo.GetComponent<RoomBuilder>();
            _room.tuning = _tuning;
            _room.customRoomPoints = FinRoom;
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

            // Awake-time dependencies: build inactive, wire, then activate
            // (same seam as EchoSchedulerVisibilityTests).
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
            Object.Destroy(_audioGo);
            Object.Destroy(_schedGo);
            Object.Destroy(_playerGo);
            Object.Destroy(_tuning);
            yield return null;
        }

        [UnityTest]
        public IEnumerator BouncedOnlyTouches_NeverReveal()
        {
            float life = WaveMath.LifeDistance(_tuning.waveSpeed, _tuning.lifeSeconds);
            var bounceOnly = BounceGeometry.BounceOnlyPoints(Origin.ToCore(), _room.Segments, life, _tuning.bounceKeep);
            Assert.Greater(bounceOnly.Count, 0,
                "vacuity guard: this room must have surface points a single bounce reaches but the direct wave cannot");

            _playerGo.transform.position = Origin;
            yield return null;
            _wave.EmitVoice(Origin);
            yield return null;
            // Everything that can come back is home within 2 * reach / speed
            // (~1.1 s); 2 s is still well inside holdSeconds.
            DebugSeams.AdvanceClock(2f);
            for (int i = 0; i < 20; i++) yield return null;

            Assert.AreNotEqual(MemoryState.Forgotten, _gpu.StateAt(new Vector2(0.5f, 0f)),
                "vacuity guard: the floor right in front of the player must reveal");

            foreach (var p in bounceOnly)
            {
                var point = p.ToUnity();
                Assert.AreEqual(MemoryState.Forgotten, _gpu.StateAt(point),
                    $"point {point} is only reachable through a reflection and must never reveal");
            }
        }
    }
}
