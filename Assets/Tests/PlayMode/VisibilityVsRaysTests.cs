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
    // Cross-checks the new Visibility sweep (Assets/Core/Visibility.cs)
    // against the old ray-cast WaveSystem it is meant to replace, on the
    // same four reference positions RevealGatingTests already trusts:
    // every direct (unbounced) ray touch the old system finds should also
    // land on a VisibleInterval the new sweep reports, give or take one
    // sample's worth of slop right at a room corner.
    public class VisibilityVsRaysTests
    {
        private PlayerController _player;
        private WaveSystem _waveSystem;
        private RoomBuilder _room;
        private TuningAsset _tuning;

        private static readonly Vector2[] Positions =
        {
            new Vector2(2.6f, 0.6f),
            new Vector2(1.3f, 0.85f),
            new Vector2(1.1f, 0.7f),
            new Vector2(-2.8f, -2.8f),
        };

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            SceneManager.LoadScene("RevealGatingTest");
            yield return null;
            yield return null;

            _player = Object.FindFirstObjectByType<PlayerController>();
            _waveSystem = Object.FindFirstObjectByType<WaveSystem>();
            _room = Object.FindFirstObjectByType<RoomBuilder>();
            _tuning = _waveSystem.tuning;

            DebugSeams.SwapInputSource(_player, new FakeInputSource());
            DebugSeams.AdvanceClock(0f);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            ClockDriver.EchoClock.Manual = false;
            // No existing fixture unloads the scene it loads (the next one's
            // own LoadScene normally replaces it) - but this is the only
            // fixture alphabetically adjacent to one (WaveReflectivityTests)
            // that builds its own room directly in the active scene instead
            // of loading one, so a leftover RevealGatingTest room's walls
            // would otherwise pollute that fixture's raycasts.
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                Object.Destroy(go);
            }
            yield return null;
        }

        private static bool NearAnyRoomVertex(Vec2 p, Polygon roomPolygon, float tol)
        {
            for (int i = 0; i < roomPolygon.Count; i++)
            {
                if (Vec2.Distance(p, roomPolygon[i]) <= tol) return true;
            }
            return false;
        }

        // A hit "covers" a sample position if the position projects onto
        // some segment's own line within 0.05, AND that segment has a
        // VisibleInterval whose [T0,T1] (with a little slack) contains that
        // projected t.
        private static bool CoveredByVisibility(Vec2 p, RoomSegments segments, List<VisibleInterval> intervals)
        {
            const float posTol = 0.05f;
            const float tSlack = 0.02f;
            foreach (var seg in segments.All)
            {
                var ab = seg.B - seg.A;
                float len2 = ab.SqrLength;
                if (len2 < 1e-9f) continue;
                float t = Vec2.Dot(p - seg.A, ab) / len2;
                float tc = Mathf.Clamp01(t);
                var closest = seg.A + ab * tc;
                if (Vec2.Distance(p, closest) > posTol) continue;

                foreach (var iv in intervals)
                {
                    if (iv.SegmentId != seg.Id) continue;
                    if (tc >= iv.T0 - tSlack && tc <= iv.T1 + tSlack) return true;
                }
            }
            return false;
        }

        [UnityTest]
        public IEnumerator VisibilityIntervals_CoverEveryDirectRayTouch_ExceptWithinOneSampleOfACorner()
        {
            foreach (var position in Positions)
            {
                WaveSystem.SampleHit[] captured = null;
                void Capture(Vector2 origin, WaveSystem.SampleHit[] hits) => captured = hits;
                _waveSystem.OnVoiceEmitted += Capture;
                try
                {
                    DebugSeams.ForcePlayerAt(_player, position);
                    yield return null;
                    DebugSeams.ForceVoice(_waveSystem, position);
                    yield return null;
                }
                finally
                {
                    _waveSystem.OnVoiceEmitted -= Capture;
                }

                Assert.IsNotNull(captured, $"no voice emitted from {position}");
                var direct = captured.Where(h => h.Bounces == 0).ToArray();
                Assert.Greater(direct.Length, 0, $"vacuity guard: {position} must produce at least one direct ray touch");

                var intervals = new List<VisibleInterval>();
                Visibility.Compute(position.ToCore(), _room.Segments, 50f, intervals);

                foreach (var hit in direct)
                {
                    var samplePos = _room.Samples.Positions[hit.SampleIndex].ToCore();
                    bool covered = CoveredByVisibility(samplePos, _room.Segments, intervals);
                    bool nearCorner = NearAnyRoomVertex(samplePos, _room.RoomPolygon, _tuning.sampleSpacing);
                    Assert.IsTrue(covered || nearCorner,
                        $"from {position}: direct hit at sample {hit.SampleIndex} ({samplePos.X},{samplePos.Y}) " +
                        "is not covered by any visible interval and is not near a room corner");
                }
            }
        }
    }
}
