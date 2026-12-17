using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using EchoLocation.Core;
using EchoLocation.Game;

namespace EchoLocation.Tests
{
    // Stage 4 (visibility-polygon refactor): EchoScheduler's visibility-
    // gated path, the only path since stage 6. Own hand-built room/wave/scheduler
    // trio (same pattern as WaveRendererGpuTests/ReflectivityRevealTests),
    // on RoomBuilder's default SingleRoom heptagon - the same room and the
    // same two reference positions RevealGatingTests already trusts
    // (A(-3,-3) B(3,-3) C(3,1) D(1,1) E(1,3) F(-1,3) G(-3,1); EF is segment
    // id 4, occluded from corner C but partly visible from near D).
    public class EchoSchedulerVisibilityTests
    {
        private GameObject _roomGo, _waveGo, _gpuGo, _audioGo, _schedGo, _playerGo;
        private RoomBuilder _room;
        private WaveSystem _wave;
        private SurfaceMemoryGpu _gpu;
        private EchoAudio _audio;
        private EchoScheduler _sched;
        private TuningAsset _tuning;

        private const float WaveSpeed = 5f;
        private const float LifeSeconds = 1.5f;
        private const float BounceKeep = 0.6f;

        // Verified live against RevealGatingTests: from NearD, part of wall
        // EF (segment id 4, E(1,3)->F(-1,3)) is visible; from CornerC, EF is
        // fully occluded by wall DE.
        private static readonly Vector2 NearD = new Vector2(1.1f, 0.7f);
        private static readonly Vector2 CornerC = new Vector2(2.6f, 0.6f);
        private const int WallEfSegmentId = 4;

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
            // build each one inactive, wire it up, then activate (same seam
            // ReflectivityRevealTests/SurfaceMemoryGpuTests already use).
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

            DebugSeams.AdvanceClock(0f); // engage manual clock mode for deterministic timing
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

        private IList RevealChunks()
        {
            var field = typeof(EchoScheduler).GetField("_revealChunks",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            return (IList)field.GetValue(_sched);
        }

        private IList AudioEvents()
        {
            var field = typeof(EchoScheduler).GetField("_audioEvents",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            return (IList)field.GetValue(_sched);
        }

        private static int FieldInt(object chunk, string name) =>
            (int)chunk.GetType().GetField(name).GetValue(chunk);

        private static float FieldFloat(object chunk, string name) =>
            (float)chunk.GetType().GetField(name).GetValue(chunk);

        private static Vector2 FieldVector2(object chunk, string name) =>
            (Vector2)chunk.GetType().GetField(name).GetValue(chunk);

        [UnityTest]
        public IEnumerator PlayerWalksBehindAWall_BeforeTheEchoReturns_ChunkIsSuppressed_AndNoClickPlays()
        {
            _playerGo.transform.position = NearD;
            yield return null;
            _wave.EmitVoice(NearD);
            yield return null;

            // Find the EF reveal chunk this press scheduled, before it resolves.
            var chunks = RevealChunks();
            Assert.Greater(chunks.Count, 0, "vacuity guard: a press from NearD must schedule at least one reveal chunk");

            object efChunk = null;
            foreach (var c in chunks)
            {
                if (FieldInt(c, "SegmentId") == WallEfSegmentId) { efChunk = c; break; }
            }
            Assert.IsNotNull(efChunk, "vacuity guard: wall EF (segment 4) must be part of this press - NearD sees part of it");

            int slot = FieldInt(efChunk, "MeshSlot");
            int vertexStart = FieldInt(efChunk, "VertexStart");
            int vertexCount = FieldInt(efChunk, "VertexCount");
            float chunkRevealAt = FieldFloat(efChunk, "RevealAt");
            var efMidpoint = _room.Segments.All[WallEfSegmentId]
                .PointAt((FieldFloat(efChunk, "T0") + FieldFloat(efChunk, "T1")) * 0.5f).ToUnity();

            // The audio candidate for the same wall is a separate entry (one
            // per visible interval, not per mesh chunk) - find it by its own
            // closest point to the EF chunk's midpoint.
            object efAudio = null;
            float bestDist = float.MaxValue;
            foreach (var a in AudioEvents())
            {
                float d = Vector2.Distance(FieldVector2(a, "Point"), efMidpoint);
                if (d < bestDist) { bestDist = d; efAudio = a; }
            }
            Assert.IsNotNull(efAudio, "vacuity guard: an audio candidate must exist for wall EF too");
            float audioRevealAt = FieldFloat(efAudio, "RevealAt");

            // Walk the player behind wall DE (corner C), well before either
            // RevealAt, so by the time the echo would return, EF is no
            // longer visible from the player's current position.
            float earliest = Mathf.Min(chunkRevealAt, audioRevealAt);
            Assert.Greater(earliest, 0.2f, "test setup: NearD must be far enough that the move at 0.2s lands before RevealAt");
            DebugSeams.AdvanceClock(0.2f);
            yield return null;
            _playerGo.transform.position = CornerC;
            yield return null;

            // Drain everything up to just before EF's own two RevealAt times
            // (any other, nearer wall's legitimate echo may fire in here -
            // that is correct behaviour, not what this test is about).
            float settleTo = earliest - 0.05f;
            if (settleTo > ClockDriver.EchoClock.Now)
            {
                DebugSeams.AdvanceClock(settleTo - ClockDriver.EchoClock.Now);
                yield return null;
            }

            int eventsBefore = _audio.EventsPlayed;
            float latest = Mathf.Max(chunkRevealAt, audioRevealAt);
            DebugSeams.AdvanceClock(latest - ClockDriver.EchoClock.Now + 0.1f);
            for (int i = 0; i < 10; i++) yield return null;

            var colors = new List<Color>();
            _gpu.SlotMesh(slot).GetColors(colors);
            for (int i = vertexStart; i < vertexStart + vertexCount; i++)
            {
                Assert.AreEqual(0f, colors[i].a, 1e-4f,
                    $"EF chunk vertex {i} must be suppressed (COLOR.a == 0) once the player can no longer see it");
            }
            Assert.AreEqual(eventsBefore, _audio.EventsPlayed,
                "no audio click may play for a reveal the player walked out of view of before it arrived");
            // Stage 6: the suppressed stretch is also taken back out of the
            // ledger, so it can't resurface later in the trail.
            Assert.AreEqual(MemoryState.Forgotten, _gpu.StateAt(efMidpoint),
                "a suppressed chunk must not stay in the reveal ledger (the trail is rebuilt from it)");
        }

        // "No physics in Update", made checkable without a raycast counter:
        // with every collider in the room switched off, Physics2D sees
        // nothing at all, yet a full voice cycle must still reveal walls and
        // queue echo audio - because the scheduler never asks Physics2D
        // anything. (The legacy path's per-reveal raycasts, and the
        // LineCastsIssuedThisFrame counter that watched them, were deleted
        // in stage 6.)
        [UnityTest]
        public IEnumerator Scheduler_RevealsAndPlaysEchoes_WithEveryColliderDisabled()
        {
            var colliders = _roomGo.GetComponentsInChildren<Collider2D>(true);
            Assert.Greater(colliders.Length, 0, "test setup: the room must have colliders to switch off");
            foreach (var collider in colliders) collider.enabled = false;

            _playerGo.transform.position = Vector2.zero;
            yield return null;
            _wave.EmitVoice(Vector2.zero);
            yield return null;
            Assert.Greater(AudioEvents().Count, 0, "the press must queue echo audio without any physics");

            DebugSeams.AdvanceClock(2f);
            for (int i = 0; i < 20; i++) yield return null;

            Assert.Greater(RevealProbe.CountLit(_gpu, _room), 0,
                "walls must still reveal with every collider off - the scheduler and SurfaceMemoryGpu use geometry, not Physics2D");
        }
    }
}
