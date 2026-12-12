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
    // never reveal. Room corners (RoomBuilder.RoomPoints): A(-12,-8) B(12,-8)
    // C(12,0) D(5,0) E(5,6) F(-6,8) G(-12,4). DE (x=5, y in [0,6]) is the
    // occluding wall for both scenarios below.
    public class RevealGatingTests
    {
        private PlayerController _player;
        private WaveSystem _waveSystem;
        private SurfaceMemory _surfaceMemory;
        private RoomBuilder _room;
        private EchoScheduler _scheduler;

        private static readonly Vector2 A = new Vector2(-12, -8);
        private static readonly Vector2 B = new Vector2(12, -8);
        private static readonly Vector2 C = new Vector2(12, 0);
        private static readonly Vector2 D = new Vector2(5, 0);
        private static readonly Vector2 E = new Vector2(5, 6);
        private static readonly Vector2 F = new Vector2(-6, 8);
        private static readonly Vector2 G = new Vector2(-12, 4);

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            SceneManager.LoadScene("Gameplay");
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
            yield return VoiceAndDrain(new Vector2(11.6f, -0.4f));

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
            yield return VoiceAndDrain(new Vector2(7f, -0.4f));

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
            yield return VoiceAndDrain(new Vector2(7f, -0.4f));

            int midEf = NearestSample(new Vector2(0f, 7.09f));
            Assert.AreEqual(MemoryState.Forgotten, _surfaceMemory.StateOf(midEf),
                "mid-EF sample must stay dark: the occluding DE wall shares a collider with EF, " +
                "and must not be exempted from blocking just because it is 'the sample's own collider'");
        }

        [UnityTest]
        public IEnumerator FromWallCD_NearD_WallAG_IsOnlyHalfRevealed()
        {
            // Geometry measured with a scratch script (AgentScripts/CheckGaOcclusion.cs)
            // against this exact player position: DE only occludes the sliver of GA
            // near G (observed dark at y=3.25..4.00); the rest, including the area
            // near A, stays clear. "Half" in findings.txt is the player's qualitative
            // read of the live (object-filled) scene, not an exact figure here - the
            // hard assertions below are the near-G dark zone and the near-A lit point;
            // the sanity check only requires GA to be partially, not fully, revealed.
            yield return VoiceAndDrain(new Vector2(7f, -0.4f));

            var gaSamples = SamplesOnSegment(G, A);
            Assert.Greater(gaSamples.Count, 0);

            foreach (int i in gaSamples)
            {
                float y = _room.Samples.Positions[i].y;
                if (y < 3.25f) continue;
                Assert.AreEqual(MemoryState.Forgotten, _surfaceMemory.StateOf(i),
                    $"GA sample {i} at {_room.Samples.Positions[i]} (near G) must stay dark - occluded by wall DE");
            }

            int nearA = NearestSample(new Vector2(-12f, -3f));
            var playerPos = (Vector2)_player.transform.position;
            var samplePos = _room.Samples.Positions[nearA];
            float dist = Vector2.Distance(playerPos, samplePos);
            // Mirror EchoScheduler.TryReveal's own shortened probe: a full-length
            // raycast to a point that is itself on the wall always "hits" that
            // same wall at the destination, which would make every sample look
            // occluded regardless of real geometry.
            float probeLength = RevealGate.OcclusionProbeLength(dist);
            bool clear = probeLength <= 0f ||
                Physics2D.Raycast(playerPos, (samplePos - playerPos) / dist, probeLength, Layers.SurfacesMask).collider == null;
            Assume.That(clear, Is.True, "test assumption: the near-A sample must have a physically clear line of sight in this geometry");
            Assert.AreNotEqual(MemoryState.Forgotten, _surfaceMemory.StateOf(nearA),
                "near-A sample has clear line of sight and must be revealed");

            int revealedOnGa = gaSamples.Count(i => _surfaceMemory.StateOf(i) != MemoryState.Forgotten);
            Assert.Less(revealedOnGa, gaSamples.Count,
                "wall GA must not be fully revealed - the near-G portion is occluded by DE");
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
                yield return VoiceAndDrain(new Vector2(7f, -0.4f));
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
    }
}
