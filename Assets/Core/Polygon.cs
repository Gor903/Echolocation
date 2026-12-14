using System;

namespace EchoLocation.Core
{
    // A simple (non-self-intersecting) polygon, vertices in order. Works for
    // convex or concave (reflex-cornered) shapes alike.
    public readonly struct Polygon
    {
        private readonly Vec2[] _points;

        public Polygon(Vec2[] points)
        {
            _points = points;
        }

        public int Count => _points.Length;
        public Vec2 this[int i] => _points[((i % _points.Length) + _points.Length) % _points.Length];

        public float SignedArea()
        {
            float sum = 0f;
            for (int i = 0; i < Count; i++)
            {
                var a = this[i];
                var b = this[i + 1];
                sum += a.X * b.Y - b.X * a.Y;
            }
            return sum * 0.5f;
        }

        // Standard even-odd ray-casting point-in-polygon test; correct for concave shapes.
        public bool Contains(Vec2 p)
        {
            bool inside = false;
            int n = Count;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                var a = this[i];
                var b = this[j];
                bool crosses = (a.Y > p.Y) != (b.Y > p.Y);
                if (!crosses) continue;
                float t = (p.Y - a.Y) / (b.Y - a.Y);
                float xCross = a.X + t * (b.X - a.X);
                if (p.X < xCross) inside = !inside;
            }
            return inside;
        }

        // Reflex iff the interior angle at vertex i is > 180 degrees, i.e. the
        // turn direction there is opposite the polygon's overall winding.
        public bool IsReflex(int i)
        {
            var prev = this[i - 1];
            var cur = this[i];
            var next = this[i + 1];
            float cross = Vec2.Cross(cur - prev, next - cur);
            return SignedArea() >= 0 ? cross < 0f : cross > 0f;
        }

        public bool IsSimple()
        {
            int n = Count;
            for (int i = 0; i < n; i++)
            {
                for (int j = i + 1; j < n; j++)
                {
                    if (j == i || (j + 1) % n == i || (i + 1) % n == j) continue; // adjacent edges share a vertex
                    if (SegmentsIntersect(this[i], this[i + 1], this[j], this[j + 1]))
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        public (int edgeIndex, Vec2 point, float distance) ClosestEdge(Vec2 p)
        {
            int best = -1;
            Vec2 bestPoint = Vec2.Zero;
            float bestDist = float.MaxValue;
            for (int i = 0; i < Count; i++)
            {
                var a = this[i];
                var b = this[i + 1];
                var proj = ClosestPointOnSegment(p, a, b);
                float d = Vec2.Distance(p, proj);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = i;
                    bestPoint = proj;
                }
            }
            return (best, bestPoint, bestDist);
        }

        // The single nearest point on one specific edge (clamped to its real
        // extent) - used to collapse "an echo came back from this wall" down
        // to one perpendicular point per edge, instead of one per sample
        // along it.
        public Vec2 ClosestPointOnEdge(int edgeIndex, Vec2 p) => ClosestPointOnSegment(p, this[edgeIndex], this[edgeIndex + 1]);

        private static Vec2 ClosestPointOnSegment(Vec2 p, Vec2 a, Vec2 b)
        {
            var ab = b - a;
            float len2 = ab.SqrLength;
            if (len2 < 1e-9f) return a;
            float t = Vec2.Dot(p - a, ab) / len2;
            t = Math.Clamp(t, 0f, 1f);
            return a + ab * t;
        }

        private static bool SegmentsIntersect(Vec2 p1, Vec2 p2, Vec2 p3, Vec2 p4)
        {
            float d1 = Direction(p3, p4, p1);
            float d2 = Direction(p3, p4, p2);
            float d3 = Direction(p1, p2, p3);
            float d4 = Direction(p1, p2, p4);
            if (((d1 > 0 && d2 < 0) || (d1 < 0 && d2 > 0)) &&
                ((d3 > 0 && d4 < 0) || (d3 < 0 && d4 > 0)))
            {
                return true;
            }
            return false;
        }

        private static float Direction(Vec2 a, Vec2 b, Vec2 c) => Vec2.Cross(c - a, b - a);
    }
}
