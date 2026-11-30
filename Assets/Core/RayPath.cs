using System;

namespace EchoLocation.Core
{
    // The travelled history of one cast ray: a polyline from its origin
    // (the voice, or a diffraction vertex for a fan ray) through each bounce,
    // with cumulative distance so any point along it can be found by the
    // distance the wavefront has travelled, not by elapsed time.
    public readonly struct RayPath
    {
        public readonly Vec2[] Points;
        public readonly float[] CumulativeDistance;
        public readonly ulong HistoryHash;
        public readonly int BaseBounces;
        public readonly float StrengthMultiplier;

        public RayPath(Vec2[] points, float[] cumulativeDistance, ulong historyHash, int baseBounces, float strengthMultiplier)
        {
            Points = points;
            CumulativeDistance = cumulativeDistance;
            HistoryHash = historyHash;
            BaseBounces = baseBounces;
            StrengthMultiplier = strengthMultiplier;
        }

        public static RayPath FromPoints(Vec2[] points, float prefixDistance, ulong historyHash, int baseBounces, float strengthMultiplier = 1f)
        {
            var cum = new float[points.Length];
            cum[0] = prefixDistance;
            for (int i = 1; i < points.Length; i++)
            {
                cum[i] = cum[i - 1] + Vec2.Distance(points[i - 1], points[i]);
            }
            return new RayPath(points, cum, historyHash, baseBounces, strengthMultiplier);
        }

        public float TotalDistance => CumulativeDistance[CumulativeDistance.Length - 1];

        // Bounce count folded into the hash so a neighbouring ray's divergence
        // at an earlier or later bounce both count as a split.
        public static ulong HashSegment(ulong running, int colliderId, int edgeIndex)
            => unchecked(running * 1000003UL ^ (ulong)(colliderId * 31 + edgeIndex));

        public bool TryEvaluate(float travelled, out Vec2 point, out int bounces)
        {
            if (travelled < CumulativeDistance[0] - 1e-5f || travelled > TotalDistance + 1e-5f)
            {
                point = Vec2.Zero;
                bounces = 0;
                return false;
            }

            for (int i = 0; i < CumulativeDistance.Length - 1; i++)
            {
                float d0 = CumulativeDistance[i];
                float d1 = CumulativeDistance[i + 1];
                if (travelled <= d1 || i == CumulativeDistance.Length - 2)
                {
                    float t = d1 > d0 ? (travelled - d0) / (d1 - d0) : 0f;
                    point = Vec2.Lerp(Points[i], Points[i + 1], Math.Clamp(t, 0f, 1f));
                    bounces = BaseBounces + i;
                    return true;
                }
            }

            point = Points[Points.Length - 1];
            bounces = BaseBounces + CumulativeDistance.Length - 2;
            return true;
        }
    }
}
