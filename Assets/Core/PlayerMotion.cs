using System;
using System.Collections.Generic;

namespace EchoLocation.Core
{
    // Moves the player's circle through the room without ever crossing a
    // wall, object or closed door edge: the move is cut into small steps
    // (a quarter of the radius at most), and after each step the circle is
    // pushed back out of every edge it overlaps, so it slides along walls
    // instead of sticking to them. A step that can't be resolved is not
    // taken. Pure geometry on the same segments Visibility uses, so a thin
    // dividing wall can never be walked through, whatever the frame rate.
    public static class PlayerMotion
    {
        private const int PushPasses = 4;
        // A circle this much inside an edge after the pushes counts as stuck.
        private const float Tolerance = 1e-3f;

        public static Vec2 Move(Vec2 from, Vec2 delta, IReadOnlyList<Segment> segments, float radius, out bool touched)
        {
            touched = false;
            float length = delta.Length;
            if (length <= 0f) return from;
            int steps = Math.Max(1, (int)MathF.Ceiling(length / Math.Max(1e-4f, radius * 0.25f)));
            var step = delta * (1f / steps);

            var p = from;
            for (int s = 0; s < steps; s++)
            {
                var before = p;
                var next = p + step;
                bool ok = true;
                for (int pass = 0; pass < PushPasses; pass++)
                {
                    bool pushed = false;
                    for (int i = 0; i < segments.Count; i++)
                    {
                        var seg = segments[i];
                        var closest = ClosestPoint(next, seg.A, seg.B);
                        var away = next - closest;
                        float d = away.Length;
                        if (d >= radius) continue;
                        touched = true;
                        pushed = true;
                        if (d < 1e-5f)
                        {
                            // Centre right on the edge: no direction to push.
                            ok = false;
                            break;
                        }
                        next = closest + away * (radius / d);
                    }
                    if (!ok || !pushed) break;
                }
                if (ok && Overlaps(next, segments, radius - Tolerance)) ok = false;
                // A push must never carry the circle across an edge.
                if (ok && CrossesAny(before, next, segments)) ok = false;
                if (!ok) return before;
                p = next;
            }
            return p;
        }

        public static bool Overlaps(Vec2 p, IReadOnlyList<Segment> segments, float radius)
        {
            for (int i = 0; i < segments.Count; i++)
            {
                var seg = segments[i];
                if (Vec2.Distance(p, ClosestPoint(p, seg.A, seg.B)) < radius) return true;
            }
            return false;
        }

        private static bool CrossesAny(Vec2 a, Vec2 b, IReadOnlyList<Segment> segments)
        {
            for (int i = 0; i < segments.Count; i++)
            {
                if (SegmentsCross(a, b, segments[i].A, segments[i].B)) return true;
            }
            return false;
        }

        private static bool SegmentsCross(Vec2 p, Vec2 p2, Vec2 q, Vec2 q2)
        {
            var r = p2 - p;
            var s = q2 - q;
            float denom = Vec2.Cross(r, s);
            if (MathF.Abs(denom) < 1e-12f) return false;
            float t = Vec2.Cross(q - p, s) / denom;
            float u = Vec2.Cross(q - p, r) / denom;
            return t >= 0f && t <= 1f && u >= 0f && u <= 1f;
        }

        public static Vec2 ClosestPoint(Vec2 p, Vec2 a, Vec2 b)
        {
            var ab = b - a;
            float len2 = Vec2.Dot(ab, ab);
            float t = len2 < 1e-12f ? 0f : Math.Clamp(Vec2.Dot(p - a, ab) / len2, 0f, 1f);
            return a + ab * t;
        }
    }
}
