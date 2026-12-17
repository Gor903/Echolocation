using System;
using System.Collections.Generic;

namespace EchoLocation.Core
{
    // The part of the room one wall's reflection (the echo) sweeps through.
    //
    // A wave from origin O that bounces once off wall W reaches P along
    // O -> Q -> P (Q on W), which is a straight line from the mirror source
    // S' (O reflected across W's line) through Q to P. So the echo's ring is
    // a circle around S', but only:
    //  - through the stretch of W that O actually saw (the window), and
    //  - on the room side of W's line: between S' and W the "ray" is the
    //    virtual leg that does not exist, so nothing there may draw and
    //    nothing there may block.
    // Before this, the mirror fan was S' 's own visibility polygon over the
    // whole room, which from behind the wall sees W first and stops - the
    // echo ring was drawn behind the wall, outside the room, and read as an
    // unrelated extra wave instead of the wave coming back.
    public static class MirrorFan
    {
        // The source's mirror image across the line through edgePoint with
        // unit normal edgeNormal.
        public static Vec2 MirrorSource(Vec2 source, Vec2 edgePoint, Vec2 edgeNormal)
            => source - edgeNormal * (2f * Vec2.Dot(source - edgePoint, edgeNormal));

        private const float Epsilon = 1e-4f;
        private const float WindowInset = 1e-3f;
        private const float EndpointNudge = 1e-4f;

        // Fills wallPoints/farPoints with matching pairs, ordered across the
        // window: wallPoints[i] on W's line, farPoints[i] where that ray
        // from S' stops (the first wall on the room side, or maxRadius from
        // S'). The quad strip between them is everything the echo can light.
        // False when there is nothing to draw.
        public static bool Build(Vec2 origin, RoomSegments segments, int wallId, float t0, float t1, float maxRadius,
            List<Vec2> wallPoints, List<Vec2> farPoints, out Vec2 source)
        {
            wallPoints.Clear();
            farPoints.Clear();
            var wall = segments.All[wallId];
            var n = wall.Normal; // points into the room
            source = MirrorSource(origin, wall.A, n);

            // Occluders: every other segment, cut to the room side of W's line.
            var lines = new List<Segment>();
            foreach (var s in segments.All)
            {
                if (s.Id == wallId) continue;
                float da = Vec2.Dot(s.A - wall.A, n);
                float db = Vec2.Dot(s.B - wall.A, n);
                if (da < Epsilon && db < Epsilon) continue;
                Vec2 a = s.A, b = s.B;
                if (da < Epsilon) a = Vec2.Lerp(s.A, s.B, (Epsilon - da) / (db - da));
                else if (db < Epsilon) b = Vec2.Lerp(s.A, s.B, (da - Epsilon) / (da - db));
                lines.Add(new Segment(lines.Count, a, b, s.Reflectivity, s.MaterialId, s.InteriorIsLeft));
            }
            var p0 = wall.PointAt(t0);
            var p1 = wall.PointAt(t1);
            float mid = Angle(Vec2.Lerp(p0, p1, 0.5f) - source);
            float lo = Rel(Angle(p0 - source), mid);
            float hi = Rel(Angle(p1 - source), mid);
            if (hi < lo) (lo, hi) = (hi, lo);
            // Pull the window edges a hair inside: exactly at the wall's own
            // end the ray grazes the corner it shares with the next wall,
            // and which side of that corner it lands on is float noise.
            lo += WindowInset;
            hi -= WindowInset;
            if (hi - lo < 1e-6f) return false;

            // Exact angular sweep by brute force: a ray at the window edges
            // and either side of every occluder endpoint inside the window.
            // Between two neighbouring rays the nearest occluder can't
            // change, so the strip between them is exact. At most ~8 mirrors
            // per press and a few dozen walls - cheap, and only per press.
            var angles = new List<float> { lo, hi };
            foreach (var l in lines)
            {
                foreach (var end in new[] { l.A, l.B })
                {
                    float r = Rel(Angle(end - source), mid);
                    foreach (float a in new[] { r - EndpointNudge, r + EndpointNudge })
                        if (a > lo && a < hi) angles.Add(a);
                }
            }
            angles.Sort();

            var rays = new List<(float rel, Vec2 far)>();
            foreach (float a in angles)
            {
                var dir = new Vec2(MathF.Cos(mid + a), MathF.Sin(mid + a));
                rays.Add((a, source + dir * FirstHit(source, dir, lines, maxRadius)));
            }

            foreach (var (rel, hit) in rays)
            {
                var far = hit;
                var dir = new Vec2(MathF.Cos(mid + rel), MathF.Sin(mid + rel));
                float denom = Vec2.Dot(dir, n);
                if (MathF.Abs(denom) < 1e-9f) continue;
                float sw = Vec2.Dot(wall.A - source, n) / denom;
                var w = source + dir * sw;
                if (Vec2.Distance(far, source) < sw) far = w; // nothing beyond the wall in this direction
                wallPoints.Add(w);
                farPoints.Add(far);
            }
            return wallPoints.Count >= 2;
        }

        private static float FirstHit(Vec2 o, Vec2 dir, List<Segment> lines, float maxRadius)
        {
            float best = maxRadius;
            foreach (var l in lines)
            {
                var e = l.B - l.A;
                float denom = Vec2.Cross(dir, e);
                if (MathF.Abs(denom) < 1e-12f) continue;
                var w = l.A - o;
                float s = Vec2.Cross(w, e) / denom;
                float u = Vec2.Cross(w, dir) / denom;
                if (s > 1e-6f && u >= 0f && u <= 1f && s < best) best = s;
            }
            return best;
        }

        private static float Angle(Vec2 v) => MathF.Atan2(v.Y, v.X);

        private static float Rel(float a, float mid)
        {
            float d = a - mid;
            while (d > MathF.PI) d -= 2f * MathF.PI;
            while (d <= -MathF.PI) d += 2f * MathF.PI;
            return d;
        }
    }
}
