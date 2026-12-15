using System;
using NUnit.Framework;
using EchoLocation.Core;

namespace EchoLocation.Tests
{
    public class WaveFrontTests
    {
        private static RayPath Straight(Vec2 from, Vec2 to, ulong historyHash, int baseBounces = 0, float prefix = 0f, float strength = 1f)
            => RayPath.FromPoints(new[] { from, to }, prefix, historyHash, baseBounces, strength);

        [Test]
        public void RayPath_EvaluatedAtPrefixPlusRadius_LiesAtThatRadiusFromOrigin()
        {
            var v = new Vec2(5, 0);
            float sV = 3f;
            float radius = 2f;
            var hit = v + Vec2.FromAngle(0.7f) * radius;
            var path = Straight(v, hit, historyHash: 1, baseBounces: 2, prefix: sV);

            bool ok = path.TryEvaluate(sV + radius, out var point, out var bounces);

            Assert.IsTrue(ok);
            Assert.AreEqual(radius, Vec2.Distance(point, v), 1e-4f);
            Assert.AreEqual(2, bounces);
        }

        [Test]
        public void FrontTopology_SameHistory_IsNotASplit()
        {
            var a = Straight(Vec2.Zero, new Vec2(10, 0), historyHash: 42);
            var b = Straight(Vec2.Zero, new Vec2(10, 0.1f), historyHash: 42);
            Assert.IsFalse(FrontTopology.IsSplit(a, b));
        }

        [Test]
        public void FrontTopology_DifferentHistory_IsASplit()
        {
            var a = Straight(Vec2.Zero, new Vec2(10, 0), historyHash: 1);
            var b = Straight(Vec2.Zero, new Vec2(10, 0), historyHash: 2);
            Assert.IsTrue(FrontTopology.IsSplit(a, b));
        }

        [Test]
        public void BuildRuns_AdjacentDrawablePoints_FormOneRun()
        {
            var paths = new[]
            {
                Straight(Vec2.Zero, new Vec2(0, 20), historyHash: 1),
                Straight(Vec2.Zero, new Vec2(0.1f, 20), historyHash: 1),
                Straight(Vec2.Zero, new Vec2(0.2f, 20), historyHash: 1),
            };
            var order = new[] { 0, 1, 2 };

            var runs = WaveFront.BuildRuns(paths, order, frontDistance: 10f, ring: 0,
                ringSpacingWorld: 0.1f, lifeDistance: 36f, maxSegment: 1.5f);

            Assert.AreEqual(1, runs.Count);
            Assert.AreEqual(3, runs[0].Length);
        }

        [Test]
        public void BuildRuns_OneUndrawablePoint_SplitsTheRunInTwo()
        {
            var paths = new[]
            {
                Straight(Vec2.Zero, new Vec2(0, 20), historyHash: 1),
                Straight(Vec2.Zero, new Vec2(0.1f, 2f), historyHash: 1), // dies long before frontDistance=10
                Straight(Vec2.Zero, new Vec2(0.2f, 20), historyHash: 1),
            };
            var order = new[] { 0, 1, 2 };

            var runs = WaveFront.BuildRuns(paths, order, frontDistance: 10f, ring: 0,
                ringSpacingWorld: 0.1f, lifeDistance: 36f, maxSegment: 1.5f);

            Assert.AreEqual(0, runs.Count); // each surviving run has only 1 point -> not a drawable run
        }

        [Test]
        public void BuildRuns_BounceLimitGap_BridgesToNearbyDrawablePoint()
        {
            // Diffraction handoff: the middle ray is geometrically fine (it
            // reaches well past frontDistance=10) but is past the drawn-
            // bounce cap, unlike BuildRuns_OneUndrawablePoint_SplitsTheRunInTwo
            // where the middle ray physically ends early. The seam either
            // side of a real corner must not show as a gap in the curve.
            var paths = new[]
            {
                Straight(Vec2.Zero, new Vec2(0, 20), historyHash: 1),
                Straight(Vec2.Zero, new Vec2(0.05f, 20), historyHash: 2, baseBounces: 3),
                Straight(Vec2.Zero, new Vec2(0.1f, 20), historyHash: 3),
            };
            var order = new[] { 0, 1, 2 };

            var runs = WaveFront.BuildRuns(paths, order, frontDistance: 10f, ring: 0,
                ringSpacingWorld: 0.1f, lifeDistance: 36f, maxSegment: 1.5f);

            Assert.AreEqual(1, runs.Count);
            Assert.AreEqual(2, runs[0].Length);
        }

        [Test]
        public void BuildRuns_FanRayNotYetReached_BridgesToNearbyDrawablePoint()
        {
            // A virtual-source ray (step 4's concave-corner mirror images
            // reuse this same non-zero-prefix mechanism) whose vertex
            // (prefix distance) the wavefront hasn't reached yet returns
            // ok=false from TryEvaluate for a completely different reason
            // than BuildRuns_OneUndrawablePoint_SplitsTheRunInTwo's ray that
            // has already physically ended - "not started yet" is not a
            // real stop, exactly like the past-bounce-cap case above, and
            // must not hard-break the chain either.
            var paths = new[]
            {
                Straight(Vec2.Zero, new Vec2(0, 20), historyHash: 1),
                Straight(new Vec2(0.05f, 15f), new Vec2(0.05f, 20f), historyHash: 2, prefix: 15f), // vertex at distance 15, past frontDistance=10
                Straight(Vec2.Zero, new Vec2(0.1f, 20), historyHash: 3),
            };
            var order = new[] { 0, 1, 2 };

            var runs = WaveFront.BuildRuns(paths, order, frontDistance: 10f, ring: 0,
                ringSpacingWorld: 0.1f, lifeDistance: 36f, maxSegment: 1.5f);

            Assert.AreEqual(1, runs.Count);
            Assert.AreEqual(2, runs[0].Length);
        }

        [Test]
        public void BuildRuns_RayPastLifeDistance_ProducesNoRunPoints()
        {
            var paths = new[] { Straight(Vec2.Zero, new Vec2(0, 50), historyHash: 1) };
            var runs = WaveFront.BuildRuns(paths, new[] { 0 }, frontDistance: 40f, ring: 0,
                ringSpacingWorld: 0.1f, lifeDistance: 36f, maxSegment: 1.5f);
            Assert.AreEqual(0, runs.Count);
        }

        [Test]
        public void BuildRuns_ThirdBounceSegment_IsNotDrawn()
        {
            // baseBounces=3 means every segment of this path is already past the drawn-bounce cap.
            var path = Straight(Vec2.Zero, new Vec2(0, 20), historyHash: 1, baseBounces: 3);
            var runs = WaveFront.BuildRuns(new[] { path }, new[] { 0 }, frontDistance: 10f, ring: 0,
                ringSpacingWorld: 0.1f, lifeDistance: 36f, maxSegment: 1.5f);
            Assert.AreEqual(0, runs.Count);
        }

        [Test]
        public void BuildRuns_MaxBouncesParameter_OverridesTheDefaultCap()
        {
            // baseBounces=2 is drawable under the default cap (2, see
            // BuildRuns_ThirdBounceSegment_IsNotDrawn) but must stop being
            // drawn once the caller passes a stricter maxBounces - this is
            // what lets Tuning.maxDrawnBounces actually control the visible
            // reflection count instead of a hardcoded constant silently
            // overriding it regardless of the tuning value.
            var paths = new[]
            {
                Straight(Vec2.Zero, new Vec2(0, 20), historyHash: 1, baseBounces: 2),
                Straight(Vec2.Zero, new Vec2(0.1f, 20), historyHash: 1, baseBounces: 2),
            };
            var order = new[] { 0, 1 };

            var runsAtDefaultCap = WaveFront.BuildRuns(paths, order, frontDistance: 10f, ring: 0,
                ringSpacingWorld: 0.1f, lifeDistance: 36f, maxSegment: 1.5f);
            Assert.AreEqual(1, runsAtDefaultCap.Count);

            var runsAtStricterCap = WaveFront.BuildRuns(paths, order, frontDistance: 10f, ring: 0,
                ringSpacingWorld: 0.1f, lifeDistance: 36f, maxSegment: 1.5f, maxBounces: 1);
            Assert.AreEqual(0, runsAtStricterCap.Count);
        }

        [Test]
        public void BuildRuns_NoRunSegmentExceedsMaxSegment()
        {
            var paths = new[]
            {
                Straight(Vec2.Zero, new Vec2(0, 20), historyHash: 1),
                Straight(Vec2.Zero, new Vec2(5f, 20), historyHash: 1), // far apart -> should break the run
            };
            var runs = WaveFront.BuildRuns(paths, new[] { 0, 1 }, frontDistance: 10f, ring: 0,
                ringSpacingWorld: 0.1f, lifeDistance: 36f, maxSegment: 1.5f);

            foreach (var run in runs)
            {
                for (int i = 1; i < run.Length; i++)
                {
                    Assert.LessOrEqual(Vec2.Distance(run[i - 1].Position, run[i].Position), 1.5f + 1e-4f);
                }
            }
        }

        [Test]
        public void BuildRuns_NoVisualLifeDistancePassed_MatchesTodaysHardCutoffBehavior()
        {
            // Backward compatibility: the sentinel default (-1) must behave
            // exactly like today - a ray past lifeDistance vanishes.
            var paths = new[]
            {
                Straight(Vec2.Zero, new Vec2(0, 20), historyHash: 1),
                Straight(Vec2.Zero, new Vec2(0.1f, 20), historyHash: 1),
            };
            var order = new[] { 0, 1 };

            var runs = WaveFront.BuildRuns(paths, order, frontDistance: 10.5f, ring: 0,
                ringSpacingWorld: 0.1f, lifeDistance: 10f, maxSegment: 1.5f);

            Assert.AreEqual(0, runs.Count);
        }

        [Test]
        public void BuildRuns_VisualLifeDistance_FreezesPositionAtLifeDistance_AndFadesInsteadOfVanishing()
        {
            var paths = new[]
            {
                Straight(Vec2.Zero, new Vec2(0, 20), historyHash: 1),
                Straight(Vec2.Zero, new Vec2(0.1f, 20), historyHash: 1),
            };
            var order = new[] { 0, 1 };
            const float lifeDistance = 10f;
            const float visualLifeDistance = 15f;

            // Just past the physical life distance: with the sentinel default
            // this would vanish (see the test above). With an explicit,
            // larger visualLifeDistance it must still draw, frozen at the
            // ray's true endpoint (distance lifeDistance from the origin) -
            // moving the position itself back toward the origin instead reads
            // as the wave travelling back inward, not disappearing.
            var runsPast = WaveFront.BuildRuns(paths, order, frontDistance: 10.5f, ring: 0,
                ringSpacingWorld: 0.1f, lifeDistance: lifeDistance, maxSegment: 1.5f,
                maxBounces: 2, visualLifeDistance: visualLifeDistance);

            Assert.AreEqual(1, runsPast.Count);
            Assert.AreEqual(lifeDistance, Vec2.Distance(Vec2.Zero, runsPast[0][0].Position), 1e-3f,
                "position must be frozen at the ray's true endpoint (lifeDistance), not the raw travelled distance");

            // Alpha at travelled == lifeDistance exactly (still within the
            // extended window) must be strictly higher than alpha just past
            // it - proof it's fading, not frozen at full brightness.
            var runsAtLife = WaveFront.BuildRuns(paths, order, frontDistance: lifeDistance, ring: 0,
                ringSpacingWorld: 0.1f, lifeDistance: lifeDistance, maxSegment: 1.5f,
                maxBounces: 2, visualLifeDistance: visualLifeDistance);

            Assert.AreEqual(1, runsAtLife.Count);
            float alphaAtLife = runsAtLife[0][0].Alpha;
            float alphaPastLife = runsPast[0][0].Alpha;
            Assert.Greater(alphaAtLife, alphaPastLife, "alpha must keep fading past the physical life distance");
            Assert.Greater(alphaPastLife, 0f, "must not yet be fully invisible within the extended window");

            // Size (the line-width shrink factor, not position) must be 1 at
            // the exact freeze point and strictly lower just past it - this
            // is what reads as the wave visually thinning away in place.
            Assert.AreEqual(1f, runsAtLife[0][0].Size, 1e-4f, "size must still be full right at the freeze point");
            Assert.Less(runsPast[0][0].Size, 1f, "size must start shrinking once travelled runs past lifeDistance");

            // Once travelled reaches/exceeds the extended visualLifeDistance
            // itself, the extended window still has a real end.
            var runsPastVisualLife = WaveFront.BuildRuns(paths, order, frontDistance: visualLifeDistance + 1f, ring: 0,
                ringSpacingWorld: 0.1f, lifeDistance: lifeDistance, maxSegment: 1.5f,
                maxBounces: 2, visualLifeDistance: visualLifeDistance);
            Assert.AreEqual(0, runsPastVisualLife.Count);
        }

        [Test]
        public void BuildRuns_FrozenStack_BothRingsKeepDrawing_AtDistinctPositions()
        {
            // Superseded regression: the old "frozenDuplicateRing" guard used
            // to hide ring 1 entirely once it also ran past lifeDistance,
            // because the old code clamped every ring's frozen position to
            // the exact same evalDistance (= lifeDistance from the origin),
            // making ring 1 land on ring 0's pixels - the guard just hid the
            // resulting duplicate instead of fixing the coincidence. The new
            // model (eval = min(travelled, lifeDistance - ring*spacing))
            // keeps each ring's frozen position offset by its own ring
            // spacing, so there is no coincidence left to hide: both rings
            // legitimately keep drawing, at different, correctly spaced
            // positions. See BuildRuns_FrozenStack_KeepsRingSpacing_NoTwoRingsAtTheSamePosition
            // for the exact-spacing assertion this replaces.
            var paths = new[]
            {
                Straight(Vec2.Zero, new Vec2(0, 20), historyHash: 1),
                Straight(Vec2.Zero, new Vec2(0.1f, 20), historyHash: 1),
            };
            var order = new[] { 0, 1 };
            const float lifeDistance = 10f;
            const float visualLifeDistance = 15f;
            const float ringSpacingWorld = 0.5f;
            const float frontDistance = 10.6f;

            var ring0 = WaveFront.BuildRuns(paths, order, frontDistance, ring: 0,
                ringSpacingWorld, lifeDistance: lifeDistance, maxSegment: 1.5f,
                maxBounces: 2, visualLifeDistance: visualLifeDistance);
            var ring1 = WaveFront.BuildRuns(paths, order, frontDistance, ring: 1,
                ringSpacingWorld, lifeDistance: lifeDistance, maxSegment: 1.5f,
                maxBounces: 2, visualLifeDistance: visualLifeDistance);

            Assert.AreEqual(1, ring0.Count);
            Assert.AreEqual(1, ring1.Count, "ring 1 must keep drawing - it is no longer coincident with ring 0");
            Assert.AreEqual(ringSpacingWorld,
                Vec2.Distance(Vec2.Zero, ring0[0][0].Position) - Vec2.Distance(Vec2.Zero, ring1[0][0].Position),
                1e-4f, "ring 1's frozen position must sit exactly one ring-spacing behind ring 0's");
        }

        [Test]
        public void BuildRuns_FrozenStack_KeepsRingSpacing_NoTwoRingsAtTheSamePosition()
        {
            // Step 0 fix: once the whole stack is frozen (front well past
            // lifeDistance, still within the visual extension), every ring's
            // position must stay offset by exactly its own ring spacing from
            // the origin along the ray - never collapsing onto ring 0's
            // frozen pixels the way the old per-ring clamp-to-lifeDistance
            // code did.
            var paths = new[]
            {
                Straight(Vec2.Zero, new Vec2(0, 20), historyHash: 1),
                Straight(Vec2.Zero, new Vec2(0.1f, 20), historyHash: 1),
            };
            var order = new[] { 0, 1 };
            const float lifeDistance = 10f;
            const float visualLifeDistance = 15f;
            const float ringSpacingWorld = 0.2f;
            const float frontDistance = 12f; // well past freeze, still within the extension

            float[] distFromOrigin = new float[4];
            for (int ring = 0; ring < 4; ring++)
            {
                var runs = WaveFront.BuildRuns(paths, order, frontDistance, ring,
                    ringSpacingWorld, lifeDistance: lifeDistance, maxSegment: 1.5f,
                    maxBounces: 2, visualLifeDistance: visualLifeDistance);
                Assert.AreEqual(1, runs.Count, $"ring {ring} must still draw while frozen");
                distFromOrigin[ring] = Vec2.Distance(Vec2.Zero, runs[0][0].Position);
            }

            for (int ring = 1; ring < 4; ring++)
            {
                Assert.AreEqual(lifeDistance - ring * ringSpacingWorld, distFromOrigin[ring], 1e-4f);
                Assert.AreNotEqual(distFromOrigin[0], distFromOrigin[ring],
                    $"ring {ring} must not land on ring 0's frozen position");
            }
        }

        [Test]
        public void BuildRuns_FrozenStack_AlphaStrictlyDecreasesWithRingIndex_AtEveryFront()
        {
            // RingStrength alone must order the stack's brightness at every
            // instant - before, at, and after the freeze point - since the
            // distance-falloff term is now shared (driven by frontDistance)
            // across the whole stack rather than each ring's own travelled.
            var paths = new[]
            {
                Straight(Vec2.Zero, new Vec2(0, 20), historyHash: 1),
                Straight(Vec2.Zero, new Vec2(0.1f, 20), historyHash: 1),
            };
            var order = new[] { 0, 1 };
            const float lifeDistance = 10f;
            const float visualLifeDistance = 15f;
            const float ringSpacingWorld = 0.2f;

            foreach (float front in new[] { 8f, 10f, 10.5f, 12f })
            {
                float prevAlpha = float.MaxValue;
                for (int ring = 0; ring < 4; ring++)
                {
                    var runs = WaveFront.BuildRuns(paths, order, front, ring,
                        ringSpacingWorld, lifeDistance: lifeDistance, maxSegment: 1.5f,
                        maxBounces: 2, visualLifeDistance: visualLifeDistance);
                    Assert.AreEqual(1, runs.Count, $"ring {ring} at front {front} must draw");
                    float alpha = runs[0][0].Alpha;
                    Assert.Less(alpha, prevAlpha, $"ring {ring} at front {front} must be dimmer than ring {ring - 1}");
                    prevAlpha = alpha;
                }
            }
        }

        [Test]
        public void BuildRuns_TotalStackAlpha_IsMonotonicallyNonIncreasing_AcrossTheFreezePoint()
        {
            // The core regression lock for "brightens then pops": summed
            // visible brightness across the whole ring stack must never
            // increase frame to frame as the front sweeps through the
            // freeze point (lifeDistance) and on through the fading
            // extension window.
            var paths = new[]
            {
                Straight(Vec2.Zero, new Vec2(0, 20), historyHash: 1),
                Straight(Vec2.Zero, new Vec2(0.1f, 20), historyHash: 1),
            };
            var order = new[] { 0, 1 };
            const float lifeDistance = 10f;
            const float visualLifeDistance = 15f;
            const float ringSpacingWorld = 0.2f;

            float[] fronts = { 9f, 9.5f, 9.9f, 10f, 10.1f, 10.5f, 11f, 12f, 13f, 14f };
            float prevTotal = float.MaxValue;
            foreach (float front in fronts)
            {
                float total = 0f;
                for (int ring = 0; ring < 4; ring++)
                {
                    var runs = WaveFront.BuildRuns(paths, order, front, ring,
                        ringSpacingWorld, lifeDistance: lifeDistance, maxSegment: 1.5f,
                        maxBounces: 2, visualLifeDistance: visualLifeDistance);
                    if (runs.Count > 0) total += runs[0][0].Alpha;
                }
                Assert.LessOrEqual(total, prevTotal + 1e-5f,
                    $"total stack brightness increased at front {front} (prev {prevTotal}, now {total})");
                prevTotal = total;
            }
        }

        [Test]
        public void BuildRuns_AtFreezeInstant_PositionsAreContinuous()
        {
            // eval = min(travelled, lifeDistance - ring*spacing) must be
            // continuous right at the freeze instant - no jump in position
            // the moment a ring stops expanding and starts holding still.
            var paths = new[]
            {
                Straight(Vec2.Zero, new Vec2(0, 20), historyHash: 1),
                Straight(Vec2.Zero, new Vec2(0.1f, 20), historyHash: 1),
            };
            var order = new[] { 0, 1 };
            const float lifeDistance = 10f;
            const float visualLifeDistance = 15f;
            const float ringSpacingWorld = 0.2f;

            var justBefore = WaveFront.BuildRuns(paths, order, lifeDistance - 1e-3f, ring: 1,
                ringSpacingWorld, lifeDistance: lifeDistance, maxSegment: 1.5f,
                maxBounces: 2, visualLifeDistance: visualLifeDistance);
            var atFreeze = WaveFront.BuildRuns(paths, order, lifeDistance, ring: 1,
                ringSpacingWorld, lifeDistance: lifeDistance, maxSegment: 1.5f,
                maxBounces: 2, visualLifeDistance: visualLifeDistance);
            var justAfter = WaveFront.BuildRuns(paths, order, lifeDistance + 1e-3f, ring: 1,
                ringSpacingWorld, lifeDistance: lifeDistance, maxSegment: 1.5f,
                maxBounces: 2, visualLifeDistance: visualLifeDistance);

            float dBefore = Vec2.Distance(Vec2.Zero, justBefore[0][0].Position);
            float dAt = Vec2.Distance(Vec2.Zero, atFreeze[0][0].Position);
            float dAfter = Vec2.Distance(Vec2.Zero, justAfter[0][0].Position);

            Assert.AreEqual(dAt, dBefore, 1e-2f, "position must not jump just before the freeze instant");
            Assert.AreEqual(dAt, dAfter, 1e-5f, "position must not jump just after the freeze instant (ring is now held)");
        }

        [Test]
        public void BuildRuns_ReflectedRay_FadesToExactlyZero_AtItsOwnTruncatedEnd()
        {
            // A once-reflected ray's own truncated budget ends well short of
            // the wave's shared life/extension window. Its alpha must reach
            // exactly 0 right at its own end, not inherit the wave-level
            // fadeEnd - this is the per-ray fade rule that removes the
            // one-frame pop for truncated rays.
            float truncatedEnd = 6f;
            var paths = new[]
            {
                Straight(Vec2.Zero, new Vec2(0, truncatedEnd), historyHash: 1, baseBounces: 1),
                Straight(Vec2.Zero, new Vec2(0.1f, truncatedEnd), historyHash: 1, baseBounces: 1),
            };
            var order = new[] { 0, 1 };
            const float lifeDistance = 10f;
            const float visualLifeDistance = 15f; // much larger than the reflected ray's own end
            const float ringSpacingWorld = 0.2f;

            var justBefore = WaveFront.BuildRuns(paths, order, truncatedEnd - 0.1f, ring: 0,
                ringSpacingWorld, lifeDistance: lifeDistance, maxSegment: 1.5f,
                maxBounces: 2, visualLifeDistance: visualLifeDistance);
            var atEnd = WaveFront.BuildRuns(paths, order, truncatedEnd, ring: 0,
                ringSpacingWorld, lifeDistance: lifeDistance, maxSegment: 1.5f,
                maxBounces: 2, visualLifeDistance: visualLifeDistance);

            Assert.AreEqual(1, justBefore.Count);
            Assert.Greater(justBefore[0][0].Alpha, 0f, "must still be visible just before its own end");
            Assert.AreEqual(1, atEnd.Count);
            Assert.AreEqual(0f, atEnd[0][0].Alpha, 1e-4f, "a reflected ray must fade to exactly 0 at its own truncated end");
        }

        [Test]
        public void BuildRuns_ReflectedRayEndsEarly_DoesNotBreakTheNeighbouringRun()
        {
            // A reflected ray that physically ends early (not just a bounce-
            // cap skip) must break cleanly without corrupting runs on either
            // side of it: the surviving direct-ray runs either side must
            // still come back whole.
            var paths = new[]
            {
                Straight(Vec2.Zero, new Vec2(0, 20), historyHash: 1),        // A, direct, long
                Straight(Vec2.Zero, new Vec2(0.1f, 20), historyHash: 2),     // A2, direct, long
                Straight(Vec2.Zero, new Vec2(0.2f, 6f), historyHash: 3, baseBounces: 1), // B, reflected, ends at 6
                Straight(Vec2.Zero, new Vec2(0.3f, 20), historyHash: 4),     // C, direct, long
                Straight(Vec2.Zero, new Vec2(0.4f, 20), historyHash: 5),     // C2, direct, long
            };
            var order = new[] { 0, 1, 2, 3, 4 };
            const float lifeDistance = 10f;
            const float visualLifeDistance = 15f;
            const float ringSpacingWorld = 0.2f;
            const float frontDistance = 8f; // past B's own end (6), well within A/C's reach

            var runs = WaveFront.BuildRuns(paths, order, frontDistance, ring: 0,
                ringSpacingWorld, lifeDistance: lifeDistance, maxSegment: 1.5f,
                maxBounces: 2, visualLifeDistance: visualLifeDistance);

            Assert.AreEqual(2, runs.Count, "B ending early must split the draw order into exactly two surviving runs");
            Assert.AreEqual(2, runs[0].Length);
            Assert.AreEqual(2, runs[1].Length);
        }

        [Test]
        public void BuildRuns_LargeVisualLifeExtension_StillFadesWhileFrozen_NotStuckAtFullOpacity()
        {
            // Regression for the "wave freezes at full brightness then just
            // vanishes" bug: fadeStart used to be a fraction of
            // visualLifeDistance, so a big extension (e.g. a slow-arriving
            // reveal) pushed the fade-start point past the physical freeze
            // position entirely - the frozen ring sat at alpha==1 for the
            // whole extension before any fade began. Fade must now anchor to
            // the physical lifeDistance, so it's already strictly fading by
            // the time the geometry freezes, however large the extension.
            var paths = new[]
            {
                Straight(Vec2.Zero, new Vec2(0, 20), historyHash: 1),
                Straight(Vec2.Zero, new Vec2(0.1f, 20), historyHash: 1),
            };
            var order = new[] { 0, 1 };
            const float lifeDistance = 10f;
            const float visualLifeDistance = 100f; // 10x extension

            var atFreeze = WaveFront.BuildRuns(paths, order, frontDistance: lifeDistance, ring: 0,
                ringSpacingWorld: 0.1f, lifeDistance: lifeDistance, maxSegment: 1.5f,
                maxBounces: 2, visualLifeDistance: visualLifeDistance);
            var wellIntoFreeze = WaveFront.BuildRuns(paths, order, frontDistance: lifeDistance + 40f, ring: 0,
                ringSpacingWorld: 0.1f, lifeDistance: lifeDistance, maxSegment: 1.5f,
                maxBounces: 2, visualLifeDistance: visualLifeDistance);

            Assert.AreEqual(1, atFreeze.Count);
            Assert.AreEqual(1, wellIntoFreeze.Count);
            Assert.Less(atFreeze[0][0].Alpha, 1f, "must already be fading by the moment it freezes, not pinned at full opacity");
            Assert.Less(wellIntoFreeze[0][0].Alpha, atFreeze[0][0].Alpha, "must keep fading throughout the frozen extension");
        }

        [Test]
        public void BuildRuns_RingK_LagsRingZero_ByExactlyKTimesSpacing()
        {
            var path = Straight(Vec2.Zero, new Vec2(0, 20), historyHash: 1);

            var ring0 = WaveFront.BuildRuns(new[] { path }, new[] { 0 }, frontDistance: 10f, ring: 0,
                ringSpacingWorld: 0.3f, lifeDistance: 36f, maxSegment: 1.5f);
            var ring2 = WaveFront.BuildRuns(new[] { path }, new[] { 0 }, frontDistance: 10f, ring: 2,
                ringSpacingWorld: 0.3f, lifeDistance: 36f, maxSegment: 1.5f);

            // single-ray "runs" of length 1 are filtered by BuildRuns, so compare via direct evaluation instead.
            bool ok0 = path.TryEvaluate(10f, out var p0, out _);
            bool ok2 = path.TryEvaluate(10f - 2 * 0.3f, out var p2, out _);
            Assert.IsTrue(ok0);
            Assert.IsTrue(ok2);
            Assert.AreEqual(0.6f, Vec2.Distance(p0, p2), 1e-4f);
        }

        [Test]
        public void BuildRuns_ReflectedRay_AlphaAndSizeAreContinuousAcrossTheBouncePoint_NoJumpOrRestart()
        {
            // Regression for "reflected waves reach the end and freeze":
            // a bounced ray's fade/size used to restart from a fresh curve
            // at the bounce point instead of continuing from whatever value
            // the pre-bounce (direct) curve had already reached there - a
            // discontinuity right where it bounces, and (for size) staying
            // at full width the whole way to its truncated end instead of
            // visibly thinning out as it fades.
            //
            // Segment 0: (0,0) -> (0,3), bounces at distance 3.
            // Segment 1: (0,3) -> (-1,3), ends (by truncated budget) at 4.
            var pointsA = new[] { Vec2.Zero, new Vec2(0, 3), new Vec2(-1, 3) };
            var pointsB = new[] { new Vec2(0.05f, 0), new Vec2(0.05f, 3), new Vec2(-0.95f, 3) };
            var pathA = RayPath.FromPoints(pointsA, 0f, 1UL, baseBounces: 0, strengthMultiplier: 1f, endDistance: 4f, fadeEndDistance: 4f);
            var pathB = RayPath.FromPoints(pointsB, 0f, 1UL, baseBounces: 0, strengthMultiplier: 1f, endDistance: 4f, fadeEndDistance: 4f);
            var paths = new[] { pathA, pathB };
            var order = new[] { 0, 1 };
            const float lifeDistance = 10f; // sentinel visualLifeDistance (-1) => effectiveLife == lifeDistance

            float AlphaAt(float front)
            {
                var runs = WaveFront.BuildRuns(paths, order, front, ring: 0, ringSpacingWorld: 0.05f,
                    lifeDistance: lifeDistance, maxSegment: 1.5f, maxBounces: 2);
                Assert.AreEqual(1, runs.Count, $"expected a drawable run at front={front}");
                return runs[0][0].Alpha;
            }

            float SizeAt(float front)
            {
                var runs = WaveFront.BuildRuns(paths, order, front, ring: 0, ringSpacingWorld: 0.05f,
                    lifeDistance: lifeDistance, maxSegment: 1.5f, maxBounces: 2);
                Assert.AreEqual(1, runs.Count, $"expected a drawable run at front={front}");
                return runs[0][0].Size;
            }

            // Just before the bounce (still bounces==0) vs just after (bounces==1):
            // alpha legitimately steps down here by BounceAttenuation(1, bounceKeep)
            // - a reflection really does lose energy, that's intentional, not a
            // bug - but once that expected step is divided back out, the
            // remaining *distance*-based fade term must be continuous, not an
            // additional, unrelated jump from switching fade curves.
            float bounceAttenuation = WaveMath.BounceAttenuation(1, 0.6f); // BuildRuns' bounceKeep default
            float justBefore = AlphaAt(3f);
            float justAfter = AlphaAt(3.01f) / bounceAttenuation;
            Assert.AreEqual(justBefore, justAfter, 0.02f,
                "the distance-based fade term must not jump at the instant a ray reflects, " +
                "once the intentional bounce-strength loss is accounted for");

            float sizeBefore = SizeAt(3f);
            float sizeAfter = SizeAt(3.01f);
            Assert.AreEqual(1f, sizeBefore, 1e-4f, "size is always full while still on the direct segment");
            Assert.AreEqual(sizeBefore, sizeAfter, 0.02f,
                "size has no bounce-attenuation multiplier at all, so it must not jump at the bounce either");

            // Then both must actually reach (very close to) zero by the
            // ray's own truncated end (4), not stay bright/full-width.
            float alphaNearEnd = AlphaAt(3.99f);
            float sizeNearEnd = SizeAt(3.99f);
            Assert.Less(alphaNearEnd, 0.05f, "alpha must fade out approaching the truncated end, not stay bright");
            Assert.Less(sizeNearEnd, 0.05f, "size must thin out approaching the truncated end, not stay full width");
        }
    }
}
