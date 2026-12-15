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
    // Findings.txt rules 1-3: a wall must not reveal via another surface's
    // shared collider, and a sample reached only through a prior bounce must
    // never reveal. Room corners (RoomBuilder.RoomPoints): A(-3,-3) B(3,-3)
    // C(3,1) D(1,1) E(1,3) F(-1,3) G(-3,1). DE (x=1, y in [1,3]) is the
    // occluding wall for both scenarios below.
    public class RevealGatingTests
    {
        private PlayerController _player;
        private WaveSystem _waveSystem;
        private SurfaceMemory _surfaceMemory;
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
            _surfaceMemory = Object.FindFirstObjectByType<SurfaceMemory>();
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

        // Sample indices whose position lies on the segment a-b (inclusive),
        // found geometrically since every room wall shares one EdgeCollider2D
        // - Owner can't distinguish "wall EF" from "wall FG".
        private List<int> SamplesOnSegment(Vector2 a, Vector2 b, float tol = 0.05f)
        {
            var result = new List<int>();
            var dir = (b - a);
            float len = dir.magnitude;
            var dirN = dir / len;
            for (int i = 0; i < _room.Samples.Count; i++)
            {
                var p = _room.Samples.Positions[i];
                var toP = p - a;
                float along = Vector2.Dot(toP, dirN);
                if (along < -tol || along > len + tol) continue;
                var closest = a + dirN * Mathf.Clamp(along, 0f, len);
                if (Vector2.Distance(p, closest) <= tol) result.Add(i);
            }
            return result;
        }

        private int NearestSample(Vector2 worldPos)
        {
            int best = -1;
            float bestDist = float.MaxValue;
            for (int i = 0; i < _room.Samples.Count; i++)
            {
                float d = Vector2.Distance(_room.Samples.Positions[i], worldPos);
                if (d < bestDist) { bestDist = d; best = i; }
            }
            return best;
        }

        [UnityTest]
        public IEnumerator FromCornerC_WallEF_AndFG_StayDark()
        {
            // Position verified live against the running Gameplay scene:
            // RevealedCount=21 elsewhere, EF (0/11) and FG (0/15) both dark.
            yield return VoiceAndDrain(new Vector2(2.6f, 0.6f));

            Assert.Greater(_surfaceMemory.RevealedCount, 0,
                "vacuity guard: something else must have revealed, or this test is meaningless");

            foreach (int i in SamplesOnSegment(E, F))
            {
                Assert.AreEqual(MemoryState.Forgotten, _surfaceMemory.StateOf(i),
                    $"wall EF sample {i} at {_room.Samples.Positions[i]} must stay dark from corner C");
            }
            foreach (int i in SamplesOnSegment(F, G))
            {
                Assert.AreEqual(MemoryState.Forgotten, _surfaceMemory.StateOf(i),
                    $"wall FG sample {i} at {_room.Samples.Positions[i]} must stay dark from corner C");
            }
        }

        [UnityTest]
        public IEnumerator FromWallCD_NearD_WallEF_AndFG_StayDark()
        {
            // Position verified live against the running Gameplay scene:
            // RevealedCount=18 elsewhere, EF (0/11) and FG (0/15) both dark.
            yield return VoiceAndDrain(new Vector2(1.3f, 0.85f));

            Assert.Greater(_surfaceMemory.RevealedCount, 0,
                "vacuity guard: something else must have revealed, or this test is meaningless");

            foreach (int i in SamplesOnSegment(E, F))
            {
                Assert.AreEqual(MemoryState.Forgotten, _surfaceMemory.StateOf(i),
                    $"wall EF sample {i} at {_room.Samples.Positions[i]} must stay dark from near D");
            }
            foreach (int i in SamplesOnSegment(F, G))
            {
                Assert.AreEqual(MemoryState.Forgotten, _surfaceMemory.StateOf(i),
                    $"wall FG sample {i} at {_room.Samples.Positions[i]} must stay dark from near D");
            }
        }

        [UnityTest]
        public IEnumerator Occlusion_IsNotExemptedByASharedCollider()
        {
            yield return VoiceAndDrain(new Vector2(1.3f, 0.85f));

            int midEf = NearestSample(new Vector2(0f, 3f));
            Assert.AreEqual(MemoryState.Forgotten, _surfaceMemory.StateOf(midEf),
                "mid-EF sample must stay dark: the occluding DE wall shares a collider with EF, " +
                "and must not be exempted from blocking just because it is 'the sample's own collider'");
        }

        [UnityTest]
        public IEnumerator FromWallCD_NearD_WallEF_IsOnlyHalfRevealed()
        {
            // GA can no longer host this scenario: under the current tuning,
            // a direct echo only reaches back if outbound <= bounceKeep *
            // lifeDistance / (1 + bounceKeep) (~2.81 with this room's
            // Tuning.asset). DE can only occlude a sightline whose player
            // side has x>1 (D/C/B's side), but every point on GA sits at
            // x=-3, at least 4 units away - always out of that reach budget,
            // so GA is either occluded-and-unreachable or simply
            // unreachable, never a genuine mix. Verified live (brute-force
            // grid search over the whole room): no player position gives GA
            // both a reachable-and-blocked sample and a reachable-and-clear
            // one. Wall EF, right across the DE notch from a closer near-D
            // position, does show the same finite-occluder partial-shadow
            // shape and stays within reach, so it replaces GA here.
            // Position and the per-sample occluded/clear split verified
            // live against the running Gameplay scene: near-E samples
            // (x>=0.5) are within reach but raycast-blocked by DE; x in
            // [-0.5,0.25] are within reach and genuinely clear (state Fade);
            // x<=-0.75 falls out of the reach budget entirely.
            yield return VoiceAndDrain(new Vector2(1.1f, 0.7f));

            var efSamples = SamplesOnSegment(E, F);
            Assert.Greater(efSamples.Count, 0);

            foreach (int i in efSamples)
            {
                float x = _room.Samples.Positions[i].x;
                if (x < 0.5f) continue;
                Assert.AreEqual(MemoryState.Forgotten, _surfaceMemory.StateOf(i),
                    $"EF sample {i} at {_room.Samples.Positions[i]} (near E) must stay dark - occluded by wall DE");
            }

            int clearSample = NearestSample(new Vector2(0f, 3f));
            var playerPos = (Vector2)_player.transform.position;
            var samplePos = _room.Samples.Positions[clearSample];
            float dist = Vector2.Distance(playerPos, samplePos);
            // Mirror EchoScheduler.TryReveal's own shortened probe: a full-length
            // raycast to a point that is itself on the wall always "hits" that
            // same wall at the destination, which would make every sample look
            // occluded regardless of real geometry.
            float probeLength = RevealGate.OcclusionProbeLength(dist);
            bool clear = probeLength <= 0f ||
                Physics2D.Raycast(playerPos, (samplePos - playerPos) / dist, probeLength, Layers.SurfacesMask).collider == null;
            Assume.That(clear, Is.True, "test assumption: this EF sample must have a physically clear line of sight in this geometry");
            Assert.AreNotEqual(MemoryState.Forgotten, _surfaceMemory.StateOf(clearSample),
                "this EF sample has clear line of sight and must be revealed");

            int revealedOnEf = efSamples.Count(i => _surfaceMemory.StateOf(i) != MemoryState.Forgotten);
            Assert.Less(revealedOnEf, efSamples.Count,
                "wall EF must not be fully revealed - the near-E portion is occluded by DE");
        }

        [UnityTest]
        public IEnumerator ScheduledReveals_AreAllDirectEchoes()
        {
            DebugSeams.ForcePlayerAt(_player, Vector2.zero);
            yield return null;
            DebugSeams.ForceVoice(_waveSystem, Vector2.zero);
            yield return null;

            // Reflect into EchoScheduler's private pending list, same technique as
            // GameplayTests.Wave_VisualLifeDistance_CoversTheSlowestPendingReveal.
            var pendingField = typeof(EchoScheduler).GetField("_pending",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var pending = (System.Collections.IList)pendingField.GetValue(_scheduler);
            Assert.Greater(pending.Count, 0, "vacuity guard: a voice press from the room centre must schedule something");

            var pendingType = pendingField.FieldType.GetGenericArguments()[0];
            var bouncesField = pendingType.GetField("Bounces", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
            foreach (var item in pending)
            {
                int bounces = (int)bouncesField.GetValue(item);
                Assert.AreEqual(0, bounces, "findings.txt rule 3: only direct echoes (no prior reflection) may be scheduled to reveal");
            }
        }

        [UnityTest]
        public IEnumerator BouncedOnlyTouches_NeverReveal()
        {
            WaveSystem.SampleHit[] captured = null;
            void Capture(Vector2 origin, WaveSystem.SampleHit[] hits) => captured = hits;
            _waveSystem.OnVoiceEmitted += Capture;
            try
            {
                // Unlike the near-D position shared above, a bounced-only
                // hit needs a spot close enough to a concave room corner
                // that a reflection reaches a sample no primary ray sees
                // directly - verified live near corner A.
                yield return VoiceAndDrain(new Vector2(-2.8f, -2.8f));
            }
            finally
            {
                _waveSystem.OnVoiceEmitted -= Capture;
            }

            Assert.IsNotNull(captured);
            var bounced = captured.Where(h => h.Bounces > 0).ToList();
            Assert.Greater(bounced.Count, 0, "vacuity guard: this geometry must produce at least one real bounced hit");
            foreach (var hit in bounced)
            {
                Assert.AreEqual(MemoryState.Forgotten, _surfaceMemory.StateOf(hit.SampleIndex),
                    $"sample {hit.SampleIndex} was only reached via a prior bounce ({hit.Bounces}) and must never reveal");
            }
        }

        [UnityTest]
        public IEnumerator DestructiveNode_SuppressesAReveal_ThatWouldOtherwiseFire()
        {
            // Moved here from GameplayTests: this depends on the room being
            // walls-only (no object may occlude the one destructive sample
            // this test watches, or the before/after RevealedCount
            // comparison goes vacuous - confirmed live once Gameplay.unity
            // started spawning objects per CONTRACT.md §2).
            //
            // Real worst-case destructive sample found by scanning the live
            // room near corner A(-3,-3): gain ~0.463 there at this exact
            // player position. The production interferenceRevealFloor
            // (0.35) is deliberately conservative and this room's geometry
            // doesn't happen to produce a deeper null than ~0.46 anywhere -
            // raise the floor just for this test (0.5) to deterministically
            // demonstrate the suppression wiring without depending on
            // finding a rarer, deeper null.
            _room.tuning.interferenceRevealFloor = 0.5f;
            try
            {
                DebugSeams.ForcePlayerAt(_player, new Vector2(-2.5f, -1.5f));
                yield return null;
                DebugSeams.ForceVoice(_waveSystem, _player.transform.position);
                yield return null;
                DebugSeams.AdvanceClock(6f);
                for (int i = 0; i < 40; i++) yield return null;

                int revealedWithDepth = _surfaceMemory.RevealedCount;

                DebugSeams.AdvanceClock(_room.tuning.holdSeconds + _room.tuning.fadeSeconds + 1f);
                yield return null;

                _room.tuning.interferenceDepth = 0f;
                DebugSeams.ForceVoice(_waveSystem, _player.transform.position);
                yield return null;
                DebugSeams.AdvanceClock(6f);
                for (int i = 0; i < 40; i++) yield return null;

                int revealedWithoutDepth = _surfaceMemory.RevealedCount;

                Assert.Greater(revealedWithoutDepth, revealedWithDepth,
                    "disabling interference (depth=0) must reveal at least the one sample the destructive node suppressed");
            }
            finally
            {
                _room.tuning.interferenceRevealFloor = 0.35f;
                _room.tuning.interferenceDepth = 1f;
            }
        }
    }
}
