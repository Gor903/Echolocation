using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.SceneManagement;
using EchoLocation.Core;
using EchoLocation.Game;

namespace EchoLocation.Tests
{
    // Findings.txt rules 1-3: a wall the echo cannot come straight back from
    // must stay dark. Room corners (RoomBuilder.RoomPoints): A(-3,-3) B(3,-3)
    // C(3,1) D(1,1) E(1,3) F(-1,3) G(-3,1). DE (x=1, y in [1,3]) is the
    // occluding wall for every scenario below.
    //
    // Stage 6: reads SurfaceMemoryGpu.StateAt at probe points every 0.25 m
    // along a wall (RevealProbe) instead of the CPU SurfaceMemory's sample
    // indices. The expected lit/dark pattern for each position was checked
    // against Core.Visibility + EchoReach offline before being written down.
    // "Bounced-only touches never reveal" lives in BouncedRevealTests: this
    // room is too small for a one-bounce path to reach anything the direct
    // wave cannot (checked by brute force over the whole floor), which is
    // why the old version of that test here could only ever pass vacuously.
    public class RevealGatingTests
    {
        private PlayerController _player;
        private WaveSystem _waveSystem;
        private SurfaceMemoryGpu _gpu;
        private RoomBuilder _room;
        private EchoScheduler _scheduler;

        private static readonly Vector2 A = new Vector2(-3, -3);
        private static readonly Vector2 B = new Vector2(3, -3);
        private static readonly Vector2 C = new Vector2(3, 1);
        private static readonly Vector2 D = new Vector2(1, 1);
        private static readonly Vector2 E = new Vector2(1, 3);
        private static readonly Vector2 F = new Vector2(-1, 3);
        private static readonly Vector2 G = new Vector2(-3, 1);

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            // A dedicated walls-only twin of Gameplay (SceneBuilder.
            // BuildRevealGatingTestScene) - not Gameplay itself, which now
            // spawns objects per contract §2 and would shift every
            // hand-verified RevealedCount/occlusion number below. Listed in
            // EditorBuildSettings.scenes but disabled, so it never ships in
            // a real Player build yet is still resolvable by name here.
            SceneManager.LoadScene("RevealGatingTest");
            yield return null;
            yield return null; // let Awake/Start finish wiring the scene

            _player = Object.FindFirstObjectByType<PlayerController>();
            _waveSystem = Object.FindFirstObjectByType<WaveSystem>();
            _gpu = Object.FindFirstObjectByType<SurfaceMemoryGpu>();
            _room = Object.FindFirstObjectByType<RoomBuilder>();
            _scheduler = Object.FindFirstObjectByType<EchoScheduler>();

            DebugSeams.SwapInputSource(_player, new FakeInputSource());
            DebugSeams.AdvanceClock(0f); // engage manual clock mode for deterministic timing
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            ClockDriver.EchoClock.Manual = false;
            yield return null;
        }

        private IEnumerator VoiceAndDrain(Vector2 at)
        {
            DebugSeams.ForcePlayerAt(_player, at);
            yield return null;
            DebugSeams.ForceVoice(_waveSystem, at);
            yield return null;
            DebugSeams.AdvanceClock(6f);
            for (int i = 0; i < 40; i++) yield return null;
        }

        private float LifeDistance => WaveMath.LifeDistance(_room.tuning.waveSpeed, _room.tuning.lifeSeconds);

        private void AssertAllDark(Vector2 a, Vector2 b, string what)
        {
            var probes = RevealProbe.PointsOn(a, b);
            Assert.Greater(probes.Count, 0);
            foreach (var p in probes)
            {
                Assert.AreEqual(MemoryState.Forgotten, _gpu.StateAt(p), $"{what}: point {p} must stay dark");
            }
        }

        // Points on a wall the press origin has no straight line to must
        // stay dark; points it can see may light (Gor, 17 Dec: every wall
        // the wave touches, by the straight-path rule).
        private void AssertDarkWhereHidden(Vector2 from, Vector2 a, Vector2 b, string what)
        {
            var poly = Visibility.Compute(from.ToCore(), _room.Segments, LifeDistance, new List<VisibleInterval>());
            var inward = Vector2.Perpendicular(b - a).normalized * 0.02f;
            foreach (var p in RevealProbe.PointsOn(a, b))
            {
                bool seen = Visibility.IsVisible(poly, (p + inward).ToCore()) || Visibility.IsVisible(poly, (p - inward).ToCore());
                if (seen) continue;
                Assert.AreEqual(MemoryState.Forgotten, _gpu.StateAt(p), $"{what}: point {p} is hidden and must stay dark");
            }
        }

        [UnityTest]
        public IEnumerator FromCornerC_WallEF_StaysDark_AndFG_OnlyWhereSeen()
        {
            var at = new Vector2(2.6f, 0.6f);
            yield return VoiceAndDrain(at);

            Assert.Greater(RevealProbe.CountLit(_gpu, _room), 0,
                "vacuity guard: something else must have revealed, or this test is meaningless");
            AssertAllDark(E, F, "wall EF from corner C");
            AssertDarkWhereHidden(at, F, G, "wall FG from corner C");
        }

        [UnityTest]
        public IEnumerator FromWallCD_NearD_WallEF_StaysDark_AndFG_Lights()
        {
            var at = new Vector2(1.3f, 0.85f);
            yield return VoiceAndDrain(at);

            AssertAllDark(E, F, "wall EF from near D");
            var fgMid = (F + G) * 0.5f;
            Assert.AreNotEqual(MemoryState.Forgotten, _gpu.StateAt(fgMid),
                "FG is in plain view from near D, so it lights (Gor's straight-path decision)");
        }

        // Used to pass vacuously (stage 4 report): with the GPU flags on, the
        // CPU SurfaceMemory it read was never fed, so "mid-EF is dark" was
        // true of every point in the room. Now it reads what is drawn, and
        // two guards make the darkness mean something: mid-EF is inside the
        // echo's reach from near D (so only occlusion can explain it), and
        // the very same point does light up from a spot with a clear view.
        [UnityTest]
        public IEnumerator Occlusion_IsNotExemptedByASharedCollider()
        {
            var midEf = new Vector2(0f, 3f);
            var nearD = new Vector2(1.3f, 0.85f);
            float reach = EchoReach.Radius(LifeDistance, _room.tuning.bounceKeep);
            Assume.That(Vector2.Distance(nearD, midEf), Is.LessThan(reach),
                "test geometry: mid-EF must be within echo reach from near D, so only occlusion can keep it dark");

            yield return VoiceAndDrain(nearD);
            Assert.Greater(RevealProbe.CountLit(_gpu, _room), 0, "vacuity guard: the press from near D must light something");
            Assert.AreEqual(MemoryState.Forgotten, _gpu.StateAt(midEf),
                "mid-EF must stay dark from near D: wall DE stands between them, and must not be " +
                "exempted from blocking because it belongs to the same wall outline as EF");

            // Let the first press fully fade, then press again from straight
            // below mid-EF with nothing in between.
            DebugSeams.AdvanceClock(_room.tuning.holdSeconds + _room.tuning.fadeSeconds + 1f);
            yield return null;
            Assert.AreEqual(MemoryState.Forgotten, _gpu.StateAt(midEf));

            yield return VoiceAndDrain(new Vector2(0f, 0.85f));
            Assert.AreNotEqual(MemoryState.Forgotten, _gpu.StateAt(midEf),
                "control: with a clear line of sight the same point must reveal, so its darkness above was occlusion");
        }

        [UnityTest]
        public IEnumerator FromWallCD_NearD_WallEF_IsOnlyHalfRevealed()
        {
            // From here the near-E end of EF (x >= 0.5) is hidden behind DE,
            // the rest has a clear view. Checked offline against
            // Core.Visibility.
            var playerPos = new Vector2(1.1f, 0.7f);
            yield return VoiceAndDrain(playerPos);

            var efProbes = RevealProbe.PointsOn(E, F);
            Assert.Greater(efProbes.Count, 0);

            foreach (var p in efProbes)
            {
                if (p.x < 0.5f) continue;
                Assert.AreEqual(MemoryState.Forgotten, _gpu.StateAt(p),
                    $"EF point {p} (near E) must stay dark - occluded by wall DE");
            }

            var clearPoint = new Vector2(0f, 3f);
            var poly = Visibility.Compute(playerPos.ToCore(), _room.Segments, LifeDistance, new List<VisibleInterval>());
            Assume.That(Visibility.IsVisible(poly, clearPoint.ToCore()), Is.True,
                "test assumption: this EF point must have a clear line of sight in this geometry");
            Assert.AreNotEqual(MemoryState.Forgotten, _gpu.StateAt(clearPoint),
                "this EF point has a clear line of sight and must be revealed");

            int revealedOnEf = efProbes.Count(p => _gpu.StateAt(p) != MemoryState.Forgotten);
            Assert.Less(revealedOnEf, efProbes.Count,
                "wall EF must not be fully revealed - the near-E portion is occluded by DE");
        }

        // Every reveal the scheduler queues must come from the press
        // origin's own direct view: its stretch must lie inside one of the
        // origin's visible intervals on the same segment.
        [UnityTest]
        public IEnumerator ScheduledReveals_AreAllDirectEchoes()
        {
            DebugSeams.ForcePlayerAt(_player, Vector2.zero);
            yield return null;
            DebugSeams.ForceVoice(_waveSystem, Vector2.zero);
            yield return null;

            var chunksField = typeof(EchoScheduler).GetField("_revealChunks",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var chunks = (System.Collections.IList)chunksField.GetValue(_scheduler);
            Assert.Greater(chunks.Count, 0, "vacuity guard: a voice press from the room centre must schedule something");

            var direct = new List<VisibleInterval>();
            Visibility.Compute(Vector2.zero.ToCore(), _room.Segments, LifeDistance, direct);

            const float slack = 1e-4f;
            foreach (var chunk in chunks)
            {
                var type = chunk.GetType();
                int segmentId = (int)type.GetField("SegmentId").GetValue(chunk);
                float t0 = (float)type.GetField("T0").GetValue(chunk);
                float t1 = (float)type.GetField("T1").GetValue(chunk);
                bool inDirectView = direct.Any(iv => iv.SegmentId == segmentId && t0 >= iv.T0 - slack && t1 <= iv.T1 + slack);
                Assert.IsTrue(inDirectView,
                    $"findings.txt rule 3: chunk on segment {segmentId} [{t0:F3},{t1:F3}] is not in the origin's direct view");
            }
        }
    }
}
