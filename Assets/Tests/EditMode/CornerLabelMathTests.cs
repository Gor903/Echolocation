using System.Linq;
using NUnit.Framework;
using EchoLocation.Core;

namespace EchoLocation.Tests
{
    public class CornerLabelMathTests
    {
        [Test]
        public void LetterSegments_A_SixSegments_NoBottom()
        {
            var segs = CornerLabelMath.LetterSegments('A', Vec2.Zero, 1f);
            Assert.AreEqual(6, segs.Count);
            // Bottom segment is the one running along y = 0 for both endpoints.
            Assert.IsFalse(segs.Any(s => s.a.Y == 0f && s.b.Y == 0f));
        }

        [Test]
        public void LetterSegments_B_FiveSegments_LowercaseShape_NoTopOrTopRight()
        {
            var segs = CornerLabelMath.LetterSegments('B', Vec2.Zero, 1f);
            Assert.AreEqual(5, segs.Count);
            // No Top segment (both endpoints at y = 1).
            Assert.IsFalse(segs.Any(s => s.a.Y == 1f && s.b.Y == 1f));
            // No TopRight segment (vertical stroke on the right spanning y in [0.5, 1]).
            Assert.IsFalse(segs.Any(s => s.a.X == 0.6f && s.b.X == 0.6f && System.MathF.Max(s.a.Y, s.b.Y) == 1f));
        }

        [Test]
        public void LetterSegments_C_FourSegments_NoMiddleNoRightStrokes()
        {
            var segs = CornerLabelMath.LetterSegments('C', Vec2.Zero, 1f);
            Assert.AreEqual(4, segs.Count);
            Assert.IsFalse(segs.Any(s => s.a.Y == 0.5f && s.b.Y == 0.5f)); // no Middle
            Assert.IsFalse(segs.Any(s => s.a.X == 0.6f && s.b.X == 0.6f)); // no right-side vertical stroke
        }

        // G deliberately deviates from a "6 with no top-right" shape: that
        // collides bit-for-bit with RulerMath's digit "6" glyph, which would
        // be ambiguous since both appear on the same overlay. Dropping the
        // Middle segment too keeps G visually open (no crossbar) and unique.
        [Test]
        public void LetterSegments_G_FiveSegments_NoTopRightNoMiddle_DistinctFromDigitSix()
        {
            var segs = CornerLabelMath.LetterSegments('G', Vec2.Zero, 1f);
            Assert.AreEqual(5, segs.Count);
            Assert.IsFalse(segs.Any(s => s.a.X == 0.6f && s.b.X == 0.6f && System.MathF.Max(s.a.Y, s.b.Y) == 1f)); // no TopRight
            Assert.IsFalse(segs.Any(s => s.a.Y == 0.5f && s.b.Y == 0.5f)); // no Middle - this is what distinguishes G from digit "6"
        }

        // Regression test for a glyph-table bug caught during visual
        // verification: an earlier draft of 'G' used exactly RulerMath's
        // digit "6" segment pattern, so a corner literally rendered as "6"
        // in-game instead of "G". The two glyph sets share the same overlay,
        // so no letter may collide with any digit 0-9 RulerMath draws.
        [Test]
        public void LetterSegments_G_DoesNotCollideWithDigitSix()
        {
            var g = CornerLabelMath.LetterSegments('G', Vec2.Zero, 1f);
            var six = RulerMath.DigitSegments(6, Vec2.Zero, 1f);
            CollectionAssert.AreNotEqual(g, six);
        }

        [Test]
        public void LetterSegments_UnsupportedLetter_ReturnsEmpty()
        {
            var segs = CornerLabelMath.LetterSegments('Z', Vec2.Zero, 1f);
            Assert.AreEqual(0, segs.Count);
        }

        [Test]
        public void LetterSegments_ScaleAndAnchor_AreApplied()
        {
            var anchor = new Vec2(3f, 4f);
            float scale = 2f;
            var unitSegs = CornerLabelMath.LetterSegments('E', Vec2.Zero, 1f);
            var scaledSegs = CornerLabelMath.LetterSegments('E', anchor, scale);

            Assert.AreEqual(unitSegs.Count, scaledSegs.Count);
            for (int i = 0; i < unitSegs.Count; i++)
            {
                Assert.AreEqual(anchor.X + unitSegs[i].a.X * scale, scaledSegs[i].a.X, 1e-4f);
                Assert.AreEqual(anchor.Y + unitSegs[i].a.Y * scale, scaledSegs[i].a.Y, 1e-4f);
            }
        }

        // Hand-computable convex corner: a CCW unit square's bottom-right
        // corner, travelling (1,0) along the bottom edge into the corner
        // then (0,1) up the right edge out of it. Interior is up-and-left
        // (the square's inside), so "outward" at this corner is obviously
        // down-and-right by inspection - away from the square entirely.
        [Test]
        public void OutwardBisector_RightAngleCorner_PointsAwayFromInterior()
        {
            var incoming = new Vec2(1f, 0f);
            var outgoing = new Vec2(0f, 1f);

            var outward = CornerLabelMath.OutwardBisector(incoming, outgoing);

            var expected = new Vec2(1f, -1f).Normalized();
            Assert.AreEqual(expected.X, outward.X, 1e-4f);
            Assert.AreEqual(expected.Y, outward.Y, 1e-4f);
        }

        [Test]
        public void OutwardBisector_ReturnsUnitLength()
        {
            var outward = CornerLabelMath.OutwardBisector(new Vec2(2f, 0f), new Vec2(0f, 3f));
            Assert.AreEqual(1f, outward.Length, 1e-4f);
        }

        // Regression test for the same bug class RulerMath.LabelAnchor was
        // fixed for: an upright glyph's own bounding box, projected onto a
        // genuinely diagonal outward direction, can retreat by up to its own
        // diagonal relative to its anchor. At a room corner this is MORE
        // likely than on a ruler tick, since corners are exactly where wall
        // angles change. Uses the real room's corner at (-6, 8) (between
        // edges (5,6)-(-6,8) and (-6,8)-(-12,4) - neither axis-aligned).
        [Test]
        public void LabelAnchor_DiagonalRoomCorner_LetterNeverRetreatsPastTheCorner()
        {
            var corner = new Vec2(-6f, 8f);
            var incomingEdgeDir = (corner - new Vec2(5f, 6f)).Normalized();
            var outgoingEdgeDir = (new Vec2(-12f, 4f) - corner).Normalized();
            float scale = 0.5f;

            var outward = CornerLabelMath.OutwardBisector(incomingEdgeDir, outgoingEdgeDir);
            var anchor = CornerLabelMath.LabelAnchor(corner, outward, scale);
            var segments = CornerLabelMath.LetterSegments('F', anchor, scale);

            Assert.Greater(segments.Count, 0);
            foreach (var seg in segments)
            {
                Assert.Greater(Vec2.Dot(seg.a - corner, outward), 0f,
                    "a letter stroke endpoint retreated back past the corner on a diagonal wall");
                Assert.Greater(Vec2.Dot(seg.b - corner, outward), 0f,
                    "a letter stroke endpoint retreated back past the corner on a diagonal wall");
            }
        }

        [Test]
        public void LabelAnchor_AxisAlignedCorner_StillClearsPastTheCorner()
        {
            var corner = Vec2.Zero;
            var outward = new Vec2(1f, 1f).Normalized();
            float scale = 0.5f;

            var anchor = CornerLabelMath.LabelAnchor(corner, outward, scale);
            var segments = CornerLabelMath.LetterSegments('A', anchor, scale);

            foreach (var seg in segments)
            {
                Assert.Greater(Vec2.Dot(seg.a - corner, outward), 0f);
                Assert.Greater(Vec2.Dot(seg.b - corner, outward), 0f);
            }
        }
    }
}
