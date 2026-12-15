using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using EchoLocation.Core;

namespace EchoLocation.Tests
{
    public class RulerMathTests
    {
        [Test]
        public void TickPositions_ExactMultipleLength_IncludesEndTick()
        {
            var a = new Vec2(0f, 0f);
            var b = new Vec2(5f, 0f);

            var ticks = RulerMath.TickPositions(a, b, interval: 1f, majorEvery: 5).ToList();

            Assert.AreEqual(6, ticks.Count); // 0,1,2,3,4,5
            for (int i = 0; i < ticks.Count; i++)
            {
                Assert.AreEqual((float)i, ticks[i].Distance, 1e-4f);
                Assert.AreEqual((float)i, ticks[i].Position.X, 1e-4f);
                Assert.AreEqual(0f, ticks[i].Position.Y, 1e-4f);
            }
        }

        [Test]
        public void TickPositions_NonMultipleLength_NoTrailingPartialTick()
        {
            var a = new Vec2(0f, 0f);
            var b = new Vec2(4.3f, 0f);

            var ticks = RulerMath.TickPositions(a, b, interval: 1f, majorEvery: 5).ToList();

            // 4.3 / 1 is not a whole number: ticks stop at the last clean
            // multiple (4), no odd-spaced tick snapped to the edge end (4.3).
            Assert.AreEqual(5, ticks.Count); // 0,1,2,3,4
            Assert.AreEqual(4f, ticks[^1].Distance, 1e-4f);
        }

        [Test]
        public void TickPositions_MajorFlag_SetEveryNthInterval()
        {
            var a = Vec2.Zero;
            var b = new Vec2(10f, 0f);

            var ticks = RulerMath.TickPositions(a, b, interval: 1f, majorEvery: 5).ToList();

            foreach (var t in ticks)
            {
                bool expectedMajor = ((int)System.MathF.Round(t.Distance)) % 5 == 0;
                Assert.AreEqual(expectedMajor, t.IsMajor, $"distance {t.Distance}");
            }
        }

        [Test]
        public void TickPositions_DiagonalEdge_PositionsLerpAlongSegment()
        {
            var a = new Vec2(0f, 0f);
            var b = new Vec2(3f, 4f); // length 5
            var ticks = RulerMath.TickPositions(a, b, interval: 1f, majorEvery: 5).ToList();

            Assert.AreEqual(6, ticks.Count);
            var expected3 = Vec2.Lerp(a, b, 3f / 5f);
            Assert.AreEqual(expected3.X, ticks[3].Position.X, 1e-4f);
            Assert.AreEqual(expected3.Y, ticks[3].Position.Y, 1e-4f);
        }

        [Test]
        public void BuildTickMark_StartsAtPosition_ExtendsInwardByLength()
        {
            var position = new Vec2(2f, 3f);
            var inwardNormal = new Vec2(0f, 1f);
            float length = 0.4f;

            var mark = RulerMath.BuildTickMark(position, inwardNormal, length);

            Assert.AreEqual(position.X, mark.Start.X, 1e-5f);
            Assert.AreEqual(position.Y, mark.Start.Y, 1e-5f);
            Assert.AreEqual(2f, mark.End.X, 1e-5f);
            Assert.AreEqual(3.4f, mark.End.Y, 1e-5f);
        }

        [Test]
        public void BuildTickMark_NonUnitNormal_IsNormalizedBeforeScalingByLength()
        {
            var position = Vec2.Zero;
            var inwardNormal = new Vec2(0f, 2f); // length 2, not unit
            float length = 1f;

            var mark = RulerMath.BuildTickMark(position, inwardNormal, length);

            Assert.AreEqual(length, Vec2.Distance(mark.Start, mark.End), 1e-5f);
        }

        [Test]
        public void BuildTickMark_StrokeIsPerpendicularToEdgeDirection()
        {
            var edgeDir = new Vec2(1f, 0f);
            var inwardNormal = edgeDir.Perp(); // perpendicular to the edge, like SurfaceSampling.EdgeNormal
            var mark = RulerMath.BuildTickMark(new Vec2(1f, 1f), inwardNormal, 0.5f);

            var strokeDir = (mark.End - mark.Start).Normalized();
            Assert.AreEqual(0f, Vec2.Dot(strokeDir, edgeDir), 1e-5f);
        }

        [Test]
        public void BuildTickMark_MajorLongerThanMinor_WhenGivenALargerLength()
        {
            var position = new Vec2(5f, 5f);
            var inward = new Vec2(1f, 0f);

            var minor = RulerMath.BuildTickMark(position, inward, 0.1f);
            var major = RulerMath.BuildTickMark(position, inward, 0.3f);

            Assert.Less(Vec2.Distance(minor.Start, minor.End), Vec2.Distance(major.Start, major.End));
        }

        private static readonly int[] ExpectedSegmentCounts = { 6, 2, 5, 5, 4, 5, 6, 3, 7, 6 };

        [Test]
        public void DigitSegments_AllDigits_MatchStandardSevenSegmentCounts()
        {
            for (int d = 0; d <= 9; d++)
            {
                var segs = RulerMath.DigitSegments(d, Vec2.Zero, 1f);
                Assert.AreEqual(ExpectedSegmentCounts[d], segs.Count, $"digit {d}");
            }
        }

        [Test]
        public void DigitSegments_Zero_HasNoMiddleSegment()
        {
            // "0" is every segment except the middle bar - the digit cell's
            // vertical mid-height (y = 0.5 * scale) should never appear as
            // BOTH endpoints of any one segment (that would be the middle bar).
            var segs = RulerMath.DigitSegments(0, Vec2.Zero, 1f);
            Assert.AreEqual(6, segs.Count);
            Assert.IsFalse(segs.Any(s => s.a.Y == 0.5f && s.b.Y == 0.5f));
        }

        [Test]
        public void DigitSegments_One_IsExactlyTwoVerticalStrokesOnTheRight()
        {
            var segs = RulerMath.DigitSegments(1, Vec2.Zero, 1f);
            Assert.AreEqual(2, segs.Count);
            foreach (var s in segs)
            {
                Assert.AreEqual(s.a.X, s.b.X, 1e-5f); // each stroke is vertical
                Assert.Greater(s.a.X, 0f); // on the right half of the cell
            }
        }

        [Test]
        public void DigitSegments_Eight_UsesAllSevenSegments()
        {
            var segs = RulerMath.DigitSegments(8, Vec2.Zero, 1f);
            Assert.AreEqual(7, segs.Count);
        }

        [Test]
        public void DigitSegments_ScaleAndAnchor_AreApplied()
        {
            var anchor = new Vec2(10f, 20f);
            float scale = 2f;
            var unitSegs = RulerMath.DigitSegments(7, Vec2.Zero, 1f);
            var scaledSegs = RulerMath.DigitSegments(7, anchor, scale);

            Assert.AreEqual(unitSegs.Count, scaledSegs.Count);
            for (int i = 0; i < unitSegs.Count; i++)
            {
                Assert.AreEqual(anchor.X + unitSegs[i].a.X * scale, scaledSegs[i].a.X, 1e-4f);
                Assert.AreEqual(anchor.Y + unitSegs[i].a.Y * scale, scaledSegs[i].a.Y, 1e-4f);
            }
        }

        [Test]
        public void NumberSegments_SingleDigit_MatchesDigitSegments()
        {
            var number = RulerMath.NumberSegments(7, Vec2.Zero, 1f);
            var digit = RulerMath.DigitSegments(7, Vec2.Zero, 1f);
            Assert.AreEqual(digit.Count, number.Count);
        }

        [Test]
        public void NumberSegments_MultiDigit_LaysOutLeftToRight_NoOverlap()
        {
            var ticks = RulerMath.NumberSegments(10, Vec2.Zero, 1f);
            var zero = RulerMath.DigitSegments(0, Vec2.Zero, 1f);
            var one = RulerMath.DigitSegments(1, Vec2.Zero, 1f);

            Assert.AreEqual(one.Count + zero.Count, ticks.Count);

            // Second digit ('0') must be shifted strictly to the right of the first ('1').
            float firstDigitMaxX = one.Max(s => System.MathF.Max(s.a.X, s.b.X));
            float secondDigitMinX = ticks.Skip(one.Count).Min(s => System.MathF.Min(s.a.X, s.b.X));
            Assert.Greater(secondDigitMinX, firstDigitMaxX);
        }

        [Test]
        public void NumberSegments_ZeroValue_RendersSingleZeroDigit()
        {
            var segs = RulerMath.NumberSegments(0, Vec2.Zero, 1f);
            Assert.AreEqual(6, segs.Count); // "0" alone
        }

        [Test]
        public void NumberSegments_NegativeValue_ClampedToZero()
        {
            var segs = RulerMath.NumberSegments(-5, Vec2.Zero, 1f);
            Assert.AreEqual(6, segs.Count); // treated as "0"
        }

        [Test]
        public void DigitCountOf_MatchesNumberOfDigitsNumberSegmentsWillDraw()
        {
            Assert.AreEqual(1, RulerMath.DigitCountOf(0));
            Assert.AreEqual(1, RulerMath.DigitCountOf(7));
            Assert.AreEqual(2, RulerMath.DigitCountOf(15));
            Assert.AreEqual(1, RulerMath.DigitCountOf(-5)); // clamped to 0, same as NumberSegments' own clamp -> single "0" digit
        }

        // Regression test for a real bug: on a genuinely diagonal (non
        // axis-aligned) wall, an upright digit anchored only `tickLength`
        // past the tick swung back across the wall/tick line (its own
        // upright bounding box, projected onto the wall's perpendicular,
        // was bigger than the clearance it was given) - it rendered as a
        // broken zigzag instead of a readable "5". LabelAnchor must clear
        // the wall line regardless of edge angle, not just for axis-aligned
        // edges (where the bug was invisible - an axis-aligned glyph's
        // retreat happens to be parallel to the wall, not across it).
        [Test]
        public void LabelAnchor_DiagonalEdge_SingleDigitLabel_NeverCrossesBackOverTheWallLine()
        {
            var tickPosition = new Vec2(2f, 3f);
            var alongEdge = new Vec2(1f, 2f).Normalized(); // genuinely diagonal - not axis-aligned
            var inward = alongEdge.Perp();
            float tickLength = 0.3f;
            float digitScale = 0.5f;

            var anchor = RulerMath.LabelAnchor(tickPosition, inward, alongEdge, tickLength, digitScale, digitCount: 1);
            var segments = RulerMath.NumberSegments(5, anchor, digitScale);

            var n = inward.Normalized();
            Assert.Greater(segments.Count, 0);
            foreach (var seg in segments)
            {
                float distA = Vec2.Dot(seg.a - tickPosition, n);
                float distB = Vec2.Dot(seg.b - tickPosition, n);
                Assert.Greater(distA, tickLength, "a digit stroke endpoint retreated back past the tick on a diagonal wall");
                Assert.Greater(distB, tickLength, "a digit stroke endpoint retreated back past the tick on a diagonal wall");
            }
        }

        [Test]
        public void LabelAnchor_DiagonalEdge_TwoDigitLabel_NeverCrossesBackOverTheWallLine()
        {
            // A wider (two-digit) label needs more clearance than a single
            // digit - LabelAnchor must size its margin to the actual label
            // (via digitCount), not a fixed single-digit assumption.
            var tickPosition = new Vec2(-1f, 4f);
            var alongEdge = new Vec2(-3f, 1f).Normalized();
            var inward = alongEdge.Perp();
            float tickLength = 0.35f;
            float digitScale = 0.4f;

            var anchor = RulerMath.LabelAnchor(tickPosition, inward, alongEdge, tickLength, digitScale, digitCount: 2);
            var segments = RulerMath.NumberSegments(15, anchor, digitScale);

            var n = inward.Normalized();
            foreach (var seg in segments)
            {
                Assert.Greater(Vec2.Dot(seg.a - tickPosition, n), tickLength);
                Assert.Greater(Vec2.Dot(seg.b - tickPosition, n), tickLength);
            }
        }

        [Test]
        public void LabelAnchor_AxisAlignedEdge_StillClearsTheWallLine()
        {
            // Same safety property must hold in the simple axis-aligned
            // case too (this is the case the original bug hid behind).
            var tickPosition = new Vec2(0f, 0f);
            var alongEdge = new Vec2(1f, 0f);
            var inward = new Vec2(0f, 1f);
            float tickLength = 0.3f;
            float digitScale = 0.5f;

            var anchor = RulerMath.LabelAnchor(tickPosition, inward, alongEdge, tickLength, digitScale, digitCount: 1);
            var segments = RulerMath.NumberSegments(5, anchor, digitScale);

            foreach (var seg in segments)
            {
                Assert.Greater(Vec2.Dot(seg.a - tickPosition, inward), tickLength);
                Assert.Greater(Vec2.Dot(seg.b - tickPosition, inward), tickLength);
            }
        }

        [Test]
        public void NumberWidth_ZeroDigits_IsZero()
        {
            Assert.AreEqual(0f, RulerMath.NumberWidth(0));
        }

        [Test]
        public void NumberWidth_GrowsWithDigitCount()
        {
            float oneDigit = RulerMath.NumberWidth(1);
            float twoDigits = RulerMath.NumberWidth(2);
            Assert.Greater(twoDigits, oneDigit);
        }
    }
}
