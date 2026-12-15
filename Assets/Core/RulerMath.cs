using System.Collections.Generic;

namespace EchoLocation.Core
{
    // Pure geometry for the always-on wall-ruler overlay (Game.WallRuler):
    // tick marks + 7-segment-stroke digit labels along a wall edge, like a
    // tape measure. No UnityEngine - this is a measurement/debug tool, not
    // part of the reveal mechanic, but it is still engine-free geometry so
    // it lives in Core like every other pure-math piece.
    public static class RulerMath
    {
        public readonly struct Tick
        {
            public readonly Vec2 Position;
            public readonly float Distance;
            public readonly bool IsMajor;

            public Tick(Vec2 position, float distance, bool isMajor)
            {
                Position = position;
                Distance = distance;
                IsMajor = isMajor;
            }
        }

        // Ticks at distance 0, interval, 2*interval, ... up to the largest
        // clean multiple of `interval` that does not exceed the edge length.
        // A trailing tick snapped to the edge's true end is only emitted if
        // it lands within floating-point tolerance of a clean multiple -
        // otherwise the edge simply stops one interval short, rather than
        // drawing an odd-spaced tick at the very end.
        public static IEnumerable<Tick> TickPositions(Vec2 a, Vec2 b, float interval, int majorEvery)
        {
            float length = Vec2.Distance(a, b);
            var dir = (b - a).Normalized();
            int count = (int)System.MathF.Floor(length / interval + 1e-4f);
            for (int i = 0; i <= count; i++)
            {
                float d = i * interval;
                bool isMajor = majorEvery > 0 && i % majorEvery == 0;
                yield return new Tick(a + dir * d, d, isMajor);
            }
        }

        public readonly struct TickMark
        {
            public readonly Vec2 Start;
            public readonly Vec2 End;

            public TickMark(Vec2 start, Vec2 end)
            {
                Start = start;
                End = end;
            }
        }

        // A short stroke starting exactly on the wall at `position` and
        // extending `length` inward along `inwardNormal` (need not be unit
        // length) - minor ticks pass a shorter length, major ticks a longer
        // one, same convention as a real ruler.
        public static TickMark BuildTickMark(Vec2 position, Vec2 inwardNormal, float length)
        {
            var n = inwardNormal.Normalized();
            return new TickMark(position, position + n * length);
        }

        // Where a major tick's distance label should anchor so the digit
        // stays upright (never rotated to match the wall - confirmed fine
        // with the user) WITHOUT ever swinging back across the wall line.
        // Bug this fixes: an upright glyph's own bounding box, projected
        // onto the wall's inward normal, can retreat by up to its diagonal
        // (up to sqrt(width^2+height^2)*scale) relative to its anchor - on
        // an axis-aligned wall that retreat is orthogonal to "inward" and
        // harmless, but on a genuinely diagonal wall it is not, and a
        // clearance of just `tickLength` let the glyph cross back over the
        // wall/tick line (looked like a broken zigzag instead of a digit).
        // Clearing by the label's full diagonal (with a 1.2x margin) past
        // the tick guarantees no overlap regardless of wall angle.
        // alongEdge only nudges the label sideways, off the tick's own
        // stroke, for readability - it plays no part in the safety margin.
        public static Vec2 LabelAnchor(Vec2 tickPosition, Vec2 inwardNormal, Vec2 alongEdge, float tickLength, float digitScale, int digitCount)
        {
            float width = NumberWidth(digitCount) * digitScale;
            float height = DigitHeight * digitScale;
            float diagonal = System.MathF.Sqrt(width * width + height * height);
            float clearance = tickLength + diagonal * 1.2f;

            var n = inwardNormal.Normalized();
            var along = alongEdge.Normalized();
            return tickPosition + n * clearance + along * (digitScale * 0.4f);
        }

        // Total width (at scale=1) of an N-digit label built by
        // NumberSegments - same digit-cell-plus-gap layout, exposed so
        // LabelAnchor can size its clearance to the actual label about to
        // be drawn rather than assuming a fixed digit count.
        public static float NumberWidth(int digitCount) =>
            digitCount <= 0 ? 0f : (digitCount - 1) * (DigitWidth + DigitGapFactor) + DigitWidth;

        // Number of digits NumberSegments(value, ...) will draw - needed by
        // callers (WallRuler) that must compute a LabelAnchor before they
        // have the segments themselves.
        public static int DigitCountOf(int value) => DigitsOf(System.Math.Max(0, value)).Count;

        // Segment indices, matching the standard 7-segment display naming
        // (a=Top, b=TopRight, c=BottomRight, d=Bottom, e=BottomLeft,
        // f=TopLeft, g=Middle), reordered here as Top/TopLeft/TopRight/
        // Middle/BottomLeft/BottomRight/Bottom for readability.
        private const int Top = 0, TopLeft = 1, TopRight = 2, Middle = 3, BottomLeft = 4, BottomRight = 5, Bottom = 6;

        // Unit digit cell: 0.6 wide, 1.0 tall, origin at the bottom-left -
        // compact but still readable as line strokes at small world scale.
        private const float DigitWidth = 0.6f;
        private const float DigitHeight = 1f;
        private const float DigitGapFactor = 0.3f; // gap between digits, as a fraction of DigitWidth * scale

        private static readonly (Vec2 a, Vec2 b)[] SegmentLocalPoints =
        {
            (new Vec2(0f, 1f), new Vec2(0.6f, 1f)),   // Top
            (new Vec2(0f, 1f), new Vec2(0f, 0.5f)),   // TopLeft
            (new Vec2(0.6f, 1f), new Vec2(0.6f, 0.5f)), // TopRight
            (new Vec2(0f, 0.5f), new Vec2(0.6f, 0.5f)), // Middle
            (new Vec2(0f, 0.5f), new Vec2(0f, 0f)),   // BottomLeft
            (new Vec2(0.6f, 0.5f), new Vec2(0.6f, 0f)), // BottomRight
            (new Vec2(0f, 0f), new Vec2(0.6f, 0f)),   // Bottom
        };

        // Standard 7-segment truth table, one row per digit 0-9, columns in
        // Top/TopLeft/TopRight/Middle/BottomLeft/BottomRight/Bottom order.
        private static readonly bool[][] DigitSegmentTable =
        {
            new[] { true,  true,  true,  false, true,  true,  true  }, // 0
            new[] { false, false, true,  false, false, true,  false }, // 1
            new[] { true,  false, true,  true,  true,  false, true  }, // 2
            new[] { true,  false, true,  true,  false, true,  true  }, // 3
            new[] { false, true,  true,  true,  false, true,  false }, // 4
            new[] { true,  true,  false, true,  false, true,  true  }, // 5
            new[] { true,  true,  false, true,  true,  true,  true  }, // 6
            new[] { true,  false, true,  false, false, true,  false }, // 7
            new[] { true,  true,  true,  true,  true,  true,  true  }, // 8
            new[] { true,  true,  true,  true,  false, true,  true  }, // 9
        };

        // World-space line segments for one digit's "on" strokes, upright
        // (never rotated to match a wall's angle - confirmed fine with the
        // user), anchored at its bottom-left corner and scaled uniformly.
        public static List<(Vec2 a, Vec2 b)> DigitSegments(int digit, Vec2 anchor, float scale)
        {
            digit = System.Math.Clamp(digit, 0, 9);
            var flags = DigitSegmentTable[digit];
            var result = new List<(Vec2 a, Vec2 b)>();
            for (int s = 0; s < flags.Length; s++)
            {
                if (!flags[s]) continue;
                var local = SegmentLocalPoints[s];
                result.Add((anchor + local.a * scale, anchor + local.b * scale));
            }
            return result;
        }

        // Full multi-digit label for a non-negative distance value (negative
        // input is clamped to 0 - distances are never negative), digits laid
        // out left to right with a small gap, anchored at the first digit's
        // bottom-left corner.
        public static List<(Vec2 a, Vec2 b)> NumberSegments(int value, Vec2 anchor, float scale)
        {
            value = System.Math.Max(0, value);
            var digits = DigitsOf(value);

            float advance = (DigitWidth + DigitGapFactor) * scale;
            var result = new List<(Vec2 a, Vec2 b)>();
            for (int i = 0; i < digits.Count; i++)
            {
                var cellAnchor = anchor + new Vec2(advance * i, 0f);
                result.AddRange(DigitSegments(digits[i], cellAnchor, scale));
            }
            return result;
        }

        private static List<int> DigitsOf(int value)
        {
            if (value == 0) return new List<int> { 0 };
            var digits = new List<int>();
            while (value > 0)
            {
                digits.Insert(0, value % 10);
                value /= 10;
            }
            return digits;
        }
    }
}
