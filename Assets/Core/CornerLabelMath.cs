using System.Collections.Generic;

namespace EchoLocation.Core
{
    // Pure geometry for labelling each room-polygon corner with a letter
    // (A, B, C, ... in order around the room), so walls can be named by
    // their endpoints (e.g. "wall AB"). Sibling to RulerMath - same
    // 7-segment-stroke glyph convention, same engine-free Core placement,
    // same diagonal-clearance bug class fixed below (see LabelAnchor).
    public static class CornerLabelMath
    {
        // Same segment naming/order and unit cell (0.6 wide, 1.0 tall) as
        // RulerMath's digit table, so the two glyph families read as one
        // visual system.
        private const int Top = 0, TopLeft = 1, TopRight = 2, Middle = 3, BottomLeft = 4, BottomRight = 5, Bottom = 6;
        private const float LetterWidth = 0.6f;
        private const float LetterHeight = 1f;

        private static readonly (Vec2 a, Vec2 b)[] SegmentLocalPoints =
        {
            (new Vec2(0f, 1f), new Vec2(0.6f, 1f)),     // Top
            (new Vec2(0f, 1f), new Vec2(0f, 0.5f)),     // TopLeft
            (new Vec2(0.6f, 1f), new Vec2(0.6f, 0.5f)), // TopRight
            (new Vec2(0f, 0.5f), new Vec2(0.6f, 0.5f)), // Middle
            (new Vec2(0f, 0.5f), new Vec2(0f, 0f)),     // BottomLeft
            (new Vec2(0.6f, 0.5f), new Vec2(0.6f, 0f)), // BottomRight
            (new Vec2(0f, 0f), new Vec2(0.6f, 0f)),     // Bottom
        };

        // Standard 7-segment hex-digit truth table, columns in Top/TopLeft/
        // TopRight/Middle/BottomLeft/BottomRight/Bottom order. B and D use
        // their conventional lowercase shapes (b, d) - the usual 7-segment
        // display convention for hex digits, since uppercase B/D would be
        // easily confused with 8/0. G has no standard hex-digit glyph, so
        // its shape is this font's own choice (see the ask) - EXCEPT the
        // literal segment list the ask proposed (Top+TopLeft+BottomLeft+
        // Bottom+BottomRight+Middle) is bit-for-bit identical to digit "6"
        // in RulerMath.DigitSegmentTable, which the ask itself requires
        // these NOT collide with (they sit on the same overlay as the
        // ruler's digits). Dropping Middle (Top+TopLeft+BottomLeft+Bottom+
        // BottomRight, 5 segments) keeps a recognizable G-ish open shape
        // while being unique against every digit 0-9 and every other
        // letter here - confirmed by hand against the full truth table.
        private static readonly Dictionary<char, bool[]> LetterSegmentTable = new Dictionary<char, bool[]>
        {
            ['A'] = new[] { true, true, true, true, true, true, false },
            ['B'] = new[] { false, true, false, true, true, true, true },
            ['C'] = new[] { true, true, false, false, true, false, true },
            ['D'] = new[] { false, false, true, true, true, true, true },
            ['E'] = new[] { true, true, false, true, true, false, true },
            ['F'] = new[] { true, true, false, true, true, false, false },
            ['G'] = new[] { true, true, false, false, true, true, true },
        };

        // World-space line segments for one corner letter's "on" strokes,
        // upright (never rotated to match a wall's angle), anchored at its
        // bottom-left corner and scaled uniformly. Only 'A'..'G' are
        // supported - this is not a general font, it exists only to label
        // this room's 7 corners - anything else returns an empty list.
        public static List<(Vec2 a, Vec2 b)> LetterSegments(char letter, Vec2 anchor, float scale)
        {
            var result = new List<(Vec2 a, Vec2 b)>();
            if (!LetterSegmentTable.TryGetValue(letter, out var flags)) return result;

            for (int s = 0; s < flags.Length; s++)
            {
                if (!flags[s]) continue;
                var local = SegmentLocalPoints[s];
                result.Add((anchor + local.a * scale, anchor + local.b * scale));
            }
            return result;
        }

        // The direction a corner label should sit away from the room: the
        // negated, averaged bisector of the two adjacent edges' interior
        // (left-of-travel) normals. The room polygon winds CCW, so
        // edgeDir.Normalized().Perp() (a +90 degree/left rotation) already
        // points toward the interior for both the incoming and outgoing
        // edge - negating their averaged sum points away from the room.
        public static Vec2 OutwardBisector(Vec2 incomingEdgeDir, Vec2 outgoingEdgeDir)
        {
            var interior = incomingEdgeDir.Normalized().Perp() + outgoingEdgeDir.Normalized().Perp();
            return (-interior).Normalized();
        }

        // Where a corner letter should anchor so the glyph stays upright
        // WITHOUT ever swinging back across the corner itself. Bug this
        // avoids (same class RulerMath.LabelAnchor was fixed for): an
        // upright glyph's own bounding box, projected onto `outwardDir`,
        // can retreat by up to its own diagonal (sqrt(width^2+height^2)*
        // scale) relative to its anchor - harmless on an axis-aligned
        // reference direction (the retreat is orthogonal to it), but not at
        // a genuinely diagonal one. Corners are exactly where wall angles
        // change, so this is MORE likely here than on a per-edge ruler tick.
        // Clearing the anchor outward by the glyph's own worst-case
        // diagonal (with a 1.2x margin, same choice RulerMath made) before
        // drawing guarantees no retreat past the corner, regardless of the
        // corner's angle. Simpler than RulerMath.LabelAnchor: a single
        // letter has no NumberWidth/digit-count to size for.
        public static Vec2 LabelAnchor(Vec2 cornerPosition, Vec2 outwardDir, float scale)
        {
            float width = LetterWidth * scale;
            float height = LetterHeight * scale;
            float diagonal = System.MathF.Sqrt(width * width + height * height);
            float clearance = diagonal * 1.2f;

            return cornerPosition + outwardDir.Normalized() * clearance;
        }
    }
}
