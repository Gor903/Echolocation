using System;

namespace EchoLocation.Core
{
    // The direct-echo reach cutoff in geometric form. A touch at distance d
    // returns to its own origin only if bounceKeep * (life - d) >= d
    // (RevealGate.EchoReachesPlayer with outbound == straightReturn == d),
    // which is d <= life * bk / (1 + bk): a disc around the press origin.
    // Uses bounceKeep alone, never bounceKeep x reflectivity (D5) - the
    // same cutoff SurfaceReveal.shader clips each fragment with, so the CPU
    // ledger and what the GPU draws agree on where a wall stops lighting.
    public static class EchoReach
    {
        public static float Radius(float lifeDistance, float bounceKeep)
            => bounceKeep <= 0f ? 0f : lifeDistance * bounceKeep / (1f + bounceKeep);

        // Narrows [t0,t1] on segment a->b to the part inside the disc
        // (center, radius). False when no part of [t0,t1] is inside.
        public static bool ClipToDisc(Vec2 a, Vec2 b, Vec2 center, float radius, ref float t0, ref float t1)
        {
            if (radius <= 0f || t1 < t0) return false;

            var d = b - a;
            var f = a - center;
            float qa = Vec2.Dot(d, d);
            float qc = Vec2.Dot(f, f) - radius * radius;
            if (qa < 1e-12f) return qc <= 0f; // degenerate segment: a single point

            float qb = 2f * Vec2.Dot(f, d);
            float disc = qb * qb - 4f * qa * qc;
            if (disc < 0f) return false;

            float sq = MathF.Sqrt(disc);
            float enter = (-qb - sq) / (2f * qa);
            float exit = (-qb + sq) / (2f * qa);
            float lo = MathF.Max(t0, enter);
            float hi = MathF.Min(t1, exit);
            if (hi <= lo) return false;

            t0 = lo;
            t1 = hi;
            return true;
        }
    }
}
