using System;

namespace EchoLocation.Core
{
    // Deterministic subdivision of a wall/object edge into sample points for
    // the echo scheduler, each with an outward (into-the-room) normal.
    public static class SurfaceSampling
    {
        public static Vec2[] Subdivide(Vec2 a, Vec2 b, float spacing)
        {
            float length = Vec2.Distance(a, b);
            int segments = Math.Max(1, (int)MathF.Ceiling(length / spacing));
            var points = new Vec2[segments + 1];
            for (int i = 0; i <= segments; i++)
            {
                points[i] = Vec2.Lerp(a, b, (float)i / segments);
            }
            return points;
        }

        // For an edge walked in a CCW polygon's vertex order, the interior lies
        // to the left of the travel direction.
        public static Vec2 EdgeNormal(Vec2 a, Vec2 b, bool ccwInteriorIsLeft)
        {
            var dir = (b - a).Normalized();
            var left = dir.Perp();
            return ccwInteriorIsLeft ? left : -left;
        }
    }
}
