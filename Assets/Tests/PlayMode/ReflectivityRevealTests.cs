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
    public class ReflectivityRevealTests
    {
        private GameObject _roomGo, _waveGo, _memGo, _schedGo, _audioGo, _playerGo;
        private RoomBuilder _room;
        private WaveSystem _wave;
        private SurfaceMemory _mem;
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
            _tuning.sampleSpacing = 0.25f;
            _tuning.waveSpeed = WaveSpeed;
            _tuning.lifeSeconds = LifeSeconds;
            _tuning.bounceKeep = BounceKeep;
            _tuning.holdSeconds = 4f;
            _tuning.fadeSeconds = 3f;
            // Isolate reflectivity's effect on reveal strength from the
            // concave-corner interference gain (step 1 feature) - with depth
            // 0 the gain is always exactly 1, so RevealStrengthOf reads back
            // the sample's own reflectivity directly.
            _tuning.interferenceDepth = 0f;
            _tuning.interferenceRevealFloor = 0f;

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
            _memGo = new GameObject("TestMem", typeof(MeshFilter), typeof(MeshRenderer), typeof(SurfaceMemory));
            _mem = _memGo.GetComponent<SurfaceMemory>();
            _mem.tuning = _tuning;
            _mem.room = _room;
            _mem.material = mat;
            _mem.Initialize();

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
            _sched.surfaceMemory = _mem;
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
            Object.Destroy(_memGo);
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
            DebugSeams.AdvanceClock(6f);
            for (int i = 0; i < 40; i++) yield return null;
        }

        // margin trims both ends: the exact corner vertex at t=0/t=len is
        // shared with the adjacent (different-reflectivity) edge - it's
        // that NEXT edge's own sample, not this one's, since
        // RoomBuilder.AddPolygonSamplesWithCorners subdivides [a, b) and
        // excludes the far endpoint. Trimming keeps this helper from
        // accidentally picking up a neighbouring wall's corner sample.
        private System.Collections.Generic.List<int> SamplesOnSegment(Vector2 a, Vector2 b, float margin = 0.1f, float tol = 0.05f)
        {
            var result = new System.Collections.Generic.List<int>();
            var dir = b - a;
            float len = dir.magnitude;
            var dirN = dir / len;
            for (int i = 0; i < _room.Samples.Count; i++)
            {
                var p = _room.Samples.Positions[i];
                var toP = p - a;
                float along = Vector2.Dot(toP, dirN);
                if (along < margin || along > len - margin) continue;
                var closest = a + dirN * Mathf.Clamp(along, 0f, len);
                if (Vector2.Distance(p, closest) <= tol) result.Add(i);
            }
            return result;
        }

        [UnityTest]
        public IEnumerator FullReflectivityWall_Reveals_WithFullStrength()
        {
            yield return VoiceAndDrain(FullReflectivityRoomCentre);

            var wallSamples = SamplesOnSegment(FullWallLeft, FullWallRight);
            Assert.Greater(wallSamples.Count, 0, "vacuity guard");

            bool anyRevealed = false;
            foreach (int i in wallSamples)
            {
                if (_mem.StateOf(i) == MemoryState.Forgotten) continue;
                anyRevealed = true;
                Assert.AreEqual(1f, _mem.RevealStrengthOf(i), 0.05f,
                    $"sample {i} on the fully-reflective far wall must reveal at full strength");
            }
            Assert.IsTrue(anyRevealed, "the fully-reflective wall must reveal at least one sample (control case)");
        }

        [UnityTest]
        public IEnumerator ZeroReflectivityWall_NeverReveals()
        {
            yield return VoiceAndDrain(ZeroReflectivityRoomCentre);

            var wallSamples = SamplesOnSegment(ZeroWallLeft, ZeroWallRight);
            Assert.Greater(wallSamples.Count, 0, "vacuity guard");

            foreach (int i in wallSamples)
            {
                Assert.AreEqual(MemoryState.Forgotten, _mem.StateOf(i),
                    $"sample {i} on the fully-absorbing far wall must never reveal");
            }
        }

        [UnityTest]
        public IEnumerator PartialReflectivityWall_Reveals_ButAtMeasurablyLowerStrength()
        {
            yield return VoiceAndDrain(PartialReflectivityRoomCentre);

            var wallSamples = SamplesOnSegment(PartialWallLeft, PartialWallRight);
            Assert.Greater(wallSamples.Count, 0, "vacuity guard");

            bool anyRevealed = false;
            foreach (int i in wallSamples)
            {
                if (_mem.StateOf(i) == MemoryState.Forgotten) continue;
                anyRevealed = true;
                float strength = _mem.RevealStrengthOf(i);
                Assert.AreEqual(0.2f, strength, 0.05f,
                    $"sample {i} on the 20%-reflective far wall must reveal at ~0.2 strength");
                Assert.Less(strength, 1f, "must be measurably lower than the full-reflectivity control case");
            }
            Assert.IsTrue(anyRevealed, "the 20%-reflective wall must still reveal at least one sample");
        }
    }
}
