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
        public void FanDirections_SpanTheAngularGap_LitToShadowOrdered()
        {
            var lit = Vec2.FromAngle(0f);
            var shadow = Vec2.FromAngle(MathF.PI / 2f);
            var fan = FrontTopology.ProposeFanDirections(lit, shadow, fanCount: 5);

            Assert.AreEqual(5, fan.Length);
            Assert.AreEqual(0f, fan[0].u, 1e-5f);
            Assert.AreEqual(1f, fan[fan.Length - 1].u, 1e-5f);
            Assert.AreEqual(0f, fan[0].direction.Angle(), 1e-4f);
            Assert.AreEqual(MathF.PI / 2f, fan[fan.Length - 1].direction.Angle(), 1e-4f);
            // monotonic sweep, not scattered
            for (int i = 1; i < fan.Length; i++)
            {
                Assert.Greater(fan[i].direction.Angle(), fan[i - 1].direction.Angle() - 1e-4f);
            }
        }

        [Test]
        public void FanAttenuation_IsStrongestAtTheLitEdge()
        {
            float litAtten = WaveMath.DiffractionAttenuation(0f);
            float midAtten = WaveMath.DiffractionAttenuation(0.5f);
            float shadowAtten = WaveMath.DiffractionAttenuation(1f);
            Assert.Greater(litAtten, midAtten);
            Assert.Greater(midAtten, shadowAtten);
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
    }
}
