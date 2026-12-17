using System;
using System.Collections.Generic;
using NUnit.Framework;
using EchoLocation.Core;

namespace EchoLocation.Tests
{
    // findings.txt (repo root), Gor's 12 Dec playtest notes, turned into
    // checks. Positions are in the heptagon room those notes were written
    // in (RoomBuilder's SingleRoom layout, still used by RevealGatingTest):
    // A(-3,-3) B(3,-3) C(3,1) D(1,1) E(1,3) F(-1,3) G(-3,1). The player's
    // collider radius is 0.3 (Tuning.asset playerRadius), so "in corner C"
    // means the player's centre sits at (2.7, 0.7), not on C itself.
    //
    // With useVisibilityGating on, a wall chunk lights only if it is in the
    // voice origin's visibility polygon (the wave touched it on a straight
    // line) and in the player's own polygon when the echo arrives (it came
    // straight back) - so these tests pin the geometry that decides it.
    public class PlaytestFindingsTests
    {
        private const float PlayerRadius = 0.3f;
        private const float LifeDistance = 7.5f; // waveSpeed 5 * lifeSeconds 1.5

        private const int WallDE = 3;
        private const int WallEF = 4;
        private const int WallFG = 5;

        private static readonly Vec2[] Heptagon =
        {
            new Vec2(-3, -3), new Vec2(3, -3), new Vec2(3, 1),
            new Vec2(1, 1), new Vec2(1, 3), new Vec2(-1, 3), new Vec2(-3, 1),
        };

        private static RoomSegments HeptagonSegments() =>
            RoomSegments.From(new[] { new SegmentSource(Heptagon, interiorIsLeft: true, edgeReflectivity: null, materialId: 0) });

        private static readonly Vec2 InCornerC = new Vec2(3f - PlayerRadius, 1f - PlayerRadius);
        private static readonly Vec2 OnCdNearD = new Vec2(1f + PlayerRadius, 1f - PlayerRadius);

        private static (VisibilityPolygon poly, List<VisibleInterval> intervals) Hear(Vec2 player, RoomSegments segments)
        {
            var intervals = new List<VisibleInterval>();
            var poly = Visibility.Compute(player, segments, LifeDistance, intervals);
            return (poly, intervals);
        }

        // Count of evenly spaced points along one wall, nudged 1 cm into the
        // room, that the visibility polygon calls visible.
        private static int VisiblePointsOn(RoomSegments segments, VisibilityPolygon poly, int wall, int samples)
        {
            var seg = segments.All[wall];
            var inward = seg.Normal;
            int visible = 0;
            for (int k = 0; k < samples; k++)
            {
                var p = seg.PointAt((k + 0.5f) / samples);
                if (Visibility.IsVisible(poly, new Vec2(p.X + inward.X * 0.01f, p.Y + inward.Y * 0.01f))) visible++;
            }
            return visible;
        }

        private static bool HasInterval(List<VisibleInterval> intervals, int wall)
        {
            foreach (var i in intervals) if (i.SegmentId == wall && i.T1 - i.T0 > 1e-3f) return true;
            return false;
        }

        // Finding 1: "Corner C ... wall EF is visible ... from C corner I
        // can't physically hear echo from EF wall". Corner D sits between
        // C and every point of EF.
        [Test]
        public void Finding1_FromCornerC_WallEF_IsNeverTouchedByTheWave()
        {
            var segments = HeptagonSegments();
            var (poly, intervals) = Hear(InCornerC, segments);

            Assert.IsFalse(HasInterval(intervals, WallEF), "EF must not be in the voice's visibility from corner C");
            Assert.IsFalse(HasInterval(intervals, WallDE), "DE is behind D too");
            Assert.AreEqual(0, VisiblePointsOn(segments, poly, WallEF, 40));
        }

        // Same corner, but anywhere the player can stand in it (their centre
        // can sit anywhere in the 0.3 m square tucked into C).
        [Test]
        public void Finding1_EveryLegalSpotInCornerC_SeesNoPartOfEF()
        {
            var segments = HeptagonSegments();
            for (float dx = 0f; dx <= 0.5f; dx += 0.1f)
            {
                for (float dy = 0f; dy <= 0.5f; dy += 0.1f)
                {
                    var p = new Vec2(InCornerC.X - dx, InCornerC.Y - dy);
                    var (poly, intervals) = Hear(p, segments);
                    Assert.IsFalse(HasInterval(intervals, WallEF), $"EF in visibility from ({p.X},{p.Y})");
                    Assert.AreEqual(0, VisiblePointsOn(segments, poly, WallEF, 40), $"EF IsVisible from ({p.X},{p.Y})");
                }
            }
        }

        // Finding 2, first half: "wall CD, near D corner ... wall EF ...
        // visible (not correct)". Standing on CD with D just to the left,
        // the edge of the notch at D hides all of EF.
        [Test]
        public void Finding2_FromCdNearD_WallEF_IsNotTouched()
        {
            var segments = HeptagonSegments();
            var (poly, intervals) = Hear(OnCdNearD, segments);

            Assert.IsFalse(HasInterval(intervals, WallEF));
            Assert.AreEqual(0, VisiblePointsOn(segments, poly, WallEF, 40));
        }

        // Finding 2, second half: FG. Gor decided (17 Dec) that a wall lights
        // by the straight-path rule - an unblocked straight line out and
        // back - not by mirror reflection. FG is in plain view from CD near
        // D (the line to it passes left of D, inside the room), so under
        // that rule it is expected to light. This pins the decision so a
        // later change to the rule is deliberate.
        [Test]
        public void Finding2_FromCdNearD_WallFG_IsInPlainView_SoItLights()
        {
            var segments = HeptagonSegments();
            var (poly, intervals) = Hear(OnCdNearD, segments);

            Assert.IsTrue(HasInterval(intervals, WallFG));
            Assert.AreEqual(40, VisiblePointsOn(segments, poly, WallFG, 40));
        }

        // Rule 3: "wave touches one object then touches second object it
        // should disappear" - a bounced path never counts as an echo.
        [Test]
        public void Rule3_AnEchoThatBouncedOffAnotherSurfaceFirst_NeverReveals()
        {
            Assert.IsTrue(RevealGate.IsDirectEcho(0));
            Assert.IsFalse(RevealGate.IsDirectEcho(1));
            Assert.IsFalse(RevealGate.IsDirectEcho(2));
        }

        // "if one wave is running, second one can't be started, it will
        // have duration between one and next waves". blockedUntil is how
        // WaveSystem.VoiceBlockedUntil computes it: end of the running wave's
        // life plus the voiceCooldown gap.
        [Test]
        public void SecondWave_CannotStartWhileTheFirstRuns_OrDuringTheGapAfterIt()
        {
            const float waveSpeed = 5f, lifeSeconds = 1.5f, gap = 0.5f;
            var cooldown = new VoiceCooldown(gap);
            float blockedUntil = float.NegativeInfinity;

            Assert.IsTrue(cooldown.TryPress(0f, blockedUntil), "first wave starts");
            blockedUntil = 0f + WaveMath.LifeDistance(waveSpeed, lifeSeconds) / waveSpeed + gap;

            for (float t = 0.05f; t < lifeSeconds; t += 0.05f)
            {
                Assert.IsFalse(cooldown.TryPress(t, blockedUntil), $"second wave started at {t}s, while the first runs");
            }
            Assert.IsFalse(cooldown.TryPress(lifeSeconds + gap * 0.5f, blockedUntil), "second wave started inside the gap");
            Assert.IsTrue(cooldown.TryPress(lifeSeconds + gap, blockedUntil), "second wave allowed once the gap is over");
        }

        // "wave should be visible while his whole life, it is getting weaker
        // and tinier and dimmer, but will be visible for whole life".
        [Test]
        public void Ring_IsVisibleForItsWholeLife_AndOnlyGetsDimmer()
        {
            const float life = LifeDistance, fadeStart = 0f, minAlpha = 0.25f;
            float previous = float.MaxValue;
            for (int i = 0; i <= 1000; i++)
            {
                float travelled = life * i / 1000f;
                float a = WaveMath.RingLifeAlpha(travelled, life, fadeStart, minAlpha);
                Assert.GreaterOrEqual(a, minAlpha - 1e-6f, $"ring nearly invisible at {travelled:F3} of {life}");
                Assert.LessOrEqual(a, previous + 1e-6f, $"ring got brighter at {travelled:F3}");
                previous = a;
            }
            Assert.AreEqual(1f, WaveMath.RingLifeAlpha(0f, life, fadeStart, minAlpha), 1e-6f);
            Assert.AreEqual(0f, WaveMath.RingLifeAlpha(life + 0.01f, life, fadeStart, minAlpha), "gone after its life");
        }

        [Test]
        public void Ring_GetsThinnerOverItsLife_ButNeverVanishes()
        {
            const float life = LifeDistance, endScale = 0.6f;
            Assert.AreEqual(1f, WaveMath.RingWidthScale(0f, life, endScale), 1e-6f);
            Assert.AreEqual(endScale, WaveMath.RingWidthScale(life, life, endScale), 1e-6f);
            float previous = float.MaxValue;
            for (int i = 0; i <= 100; i++)
            {
                float w = WaveMath.RingWidthScale(life * i / 100f, life, endScale);
                Assert.Greater(w, 0f);
                Assert.LessOrEqual(w, previous + 1e-6f);
                previous = w;
            }
        }

        // "wave should be as uninterrupted line, full circle of line". The
        // GPU ring is a circle of radius `front` drawn only inside the voice's
        // visibility fan, so a hole in the fan is a gap in the ring. For
        // every direction, the point the ring passes through (clamped just
        // short of the first wall it reaches) must be inside the fan, from
        // spots all over the room, including the two playtest positions.
        [Test]
        public void Ring_HasNoGaps_FromAnywhereInTheRoom()
        {
            var segments = HeptagonSegments();
            var spots = new List<Vec2> { InCornerC, OnCdNearD };
            for (float x = -2.6f; x <= 2.6f; x += 0.4f)
                for (float y = -2.6f; y <= 0.6f; y += 0.4f)
                    spots.Add(new Vec2(x, y));
            spots.Add(new Vec2(0f, 2.6f));
            spots.Add(new Vec2(-1.8f, 1.2f));

            const int directions = 3600;
            var failures = new List<string>();
            foreach (var origin in spots)
            {
                var (poly, _) = Hear(origin, segments);
                foreach (float front in new[] { 0.5f, 1.5f, 3f, 5f, 7f })
                {
                    int misses = 0;
                    for (int k = 0; k < directions; k++)
                    {
                        double angle = 2.0 * Math.PI * k / directions;
                        var dir = new Vec2((float)Math.Cos(angle), (float)Math.Sin(angle));
                        float wall = FirstWallDistance(origin, dir, segments);
                        float r = Math.Min(front, wall - 0.02f);
                        if (r <= 0.02f) continue;
                        if (!RingPointDrawn(poly, origin, angle, r)) misses++;
                    }
                    if (misses > 0) failures.Add($"origin ({origin.X:F1},{origin.Y:F1}) front {front}: {misses}/{directions} directions missing");
                }
            }
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        // Visibility emits its sweep events a hair (1e-3 rad) either side of
        // each corner's exact angle, so right at a corner that casts a
        // shadow (D, from most of the room) the fan's lit side starts that
        // hair late. At the ring's largest radius that is about 5 mm along
        // the ring - under a pixel at the game's camera scale - and it sits
        // at the shadow edge where the ring ends anyway, so it can't read as
        // a break. Allow 1 cm along the ring either way; anything wider is a
        // real gap.
        private const float RingToleranceWorld = 0.01f;

        private static bool RingPointDrawn(VisibilityPolygon poly, Vec2 origin, double angle, float r)
        {
            double slack = RingToleranceWorld / r;
            foreach (double a in new[] { angle, angle - slack, angle + slack })
            {
                var p = new Vec2(origin.X + (float)Math.Cos(a) * r, origin.Y + (float)Math.Sin(a) * r);
                if (Visibility.IsVisible(poly, p)) return true;
            }
            return false;
        }

        private static float FirstWallDistance(Vec2 origin, Vec2 dir, RoomSegments segments)
        {
            float best = float.MaxValue;
            foreach (var s in segments.All)
            {
                var e = new Vec2(s.B.X - s.A.X, s.B.Y - s.A.Y);
                float denom = dir.X * e.Y - dir.Y * e.X;
                if (Math.Abs(denom) < 1e-9f) continue;
                var ao = new Vec2(s.A.X - origin.X, s.A.Y - origin.Y);
                float t = (ao.X * e.Y - ao.Y * e.X) / denom;
                float u = (ao.X * dir.Y - ao.Y * dir.X) / denom;
                if (t > 1e-6f && u >= 0f && u <= 1f && t < best) best = t;
            }
            return best;
        }
    }
}
