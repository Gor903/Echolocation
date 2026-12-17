using System;
using System.Collections.Generic;
using EchoLocation.Core;

namespace EchoLocation.Tests
{
    // Pure geometry (Core only) for RevealGatingTests.BouncedOnlyTouches_NeverReveal:
    // points on the room's surfaces that the wave can only reach by
    // reflecting once off another surface - never in a straight line from
    // the press origin - yet within that reflected leg's travel budget.
    // findings.txt rule 3 says such a touch must never reveal.
    public static class BounceGeometry
    {
        public static List<Vec2> BounceOnlyPoints(Vec2 origin, RoomSegments segments, float life, float bounceKeep, float step = 0.1f)
        {
            var direct = new List<VisibleInterval>();
            Visibility.Compute(origin, segments, life, direct);

            var result = new List<Vec2>();
            var fromBounce = new List<VisibleInterval>();
            foreach (var target in segments.All)
            {
                float len = target.Length;
                if (len < 0.3f) continue;
                for (float d = 0.1f; d <= len - 0.1f; d += step)
                {
                    float t = d / len;
                    if (Covers(direct, target.Id, t, 0.1f / len)) continue; // directly in view (or too close to call)
                    var p = target.PointAt(t);

                    foreach (var iv in direct)
                    {
                        var wall = segments.All[iv.SegmentId];
                        if (wall.Id == target.Id || wall.Reflectivity <= 0.01f) continue;
                        if (!TrySpecularPoint(origin, p, wall, out float u, out Vec2 q)) continue;
                        if (u < iv.T0 || u > iv.T1) continue; // the bounce point itself must be lit directly

                        float outbound = Vec2.Distance(origin, q);
                        float remaining = WaveMath.ReflectedBudget(outbound, life, bounceKeep, wall.Reflectivity) - outbound;
                        float leg = Vec2.Distance(q, p);
                        if (remaining <= 0f || leg > remaining) continue;

                        var from = q + wall.Normal * 1e-3f;
                        Visibility.Compute(from, segments, leg + 0.5f, fromBounce);
                        if (!Covers(fromBounce, target.Id, t, 0f)) continue;

                        result.Add(p);
                        break;
                    }
                }
            }
            return result;
        }

        private static bool Covers(List<VisibleInterval> intervals, int segmentId, float t, float slack)
        {
            foreach (var iv in intervals)
            {
                if (iv.SegmentId == segmentId && t >= iv.T0 - slack && t <= iv.T1 + slack) return true;
            }
            return false;
        }

        // Where on `wall` a ray from origin must hit to reflect into p: the
        // intersection of wall with the line from origin's mirror image
        // (across wall's own line) to p. u is the hit's parameter along wall.
        private static bool TrySpecularPoint(Vec2 origin, Vec2 p, Segment wall, out float u, out Vec2 q)
        {
            u = 0f;
            q = default;
            var n = wall.Normal;
            float sideO = Vec2.Dot(origin - wall.A, n);
            float sideP = Vec2.Dot(p - wall.A, n);
            if (sideO <= 1e-4f || sideP <= 1e-4f) return false; // both must face the wall's reflecting side

            var mirror = origin - n * (2f * sideO);
            var ab = wall.B - wall.A;
            var mp = p - mirror;
            float denom = Vec2.Cross(ab, mp);
            if (MathF.Abs(denom) < 1e-9f) return false;
            u = Vec2.Cross(mirror - wall.A, mp) / denom;
            if (u < 0f || u > 1f) return false;
            q = wall.A + ab * u;
            return true;
        }
    }
}
