using System;
using System.Collections.Generic;

namespace EchoLocation.Core
{
    // One occluding wall/object edge, in a flat, ordering-free list - the
    // unit Visibility.Compute sweeps over instead of per-sample points.
    public readonly struct Segment
    {
        public readonly int Id;
        public readonly Vec2 A, B;
        public readonly float Reflectivity;
        public readonly int MaterialId;
        public readonly bool InteriorIsLeft;

        public Segment(int id, Vec2 a, Vec2 b, float reflectivity, int materialId, bool interiorIsLeft)
        {
            Id = id;
            A = a;
            B = b;
            Reflectivity = reflectivity;
            MaterialId = materialId;
            InteriorIsLeft = interiorIsLeft;
        }

        // Unit normal pointing to the segment's interior side: left of A->B
        // when InteriorIsLeft (a room wall walked CCW), right of it otherwise
        // (an object outline, facing out of the object).
        public Vec2 Normal => InteriorIsLeft ? (B - A).Normalized().Perp() : -(B - A).Normalized().Perp();
        public float Length => Vec2.Distance(A, B);
        public Vec2 PointAt(float t) => Vec2.Lerp(A, B, t);

        // Parameter of the point on [t0, t1] of this segment closest to p.
        public float ClosestT(Vec2 p, float t0 = 0f, float t1 = 1f)
        {
            var ab = B - A;
            float len2 = Vec2.Dot(ab, ab);
            float t = len2 < 1e-12f ? t0 : Vec2.Dot(p - A, ab) / len2;
            return t < t0 ? t0 : (t > t1 ? t1 : t);
        }
    }

    // One closed polygon's worth of segments, before they are flattened and
    // numbered into a RoomSegments - the room's own walls, or one object's
    // silhouette.
    public readonly struct SegmentSource
    {
        public readonly Vec2[] Points;
        public readonly bool InteriorIsLeft;
        public readonly float[] EdgeReflectivity; // null => every edge is 1f
        public readonly int MaterialId;

        public SegmentSource(Vec2[] points, bool interiorIsLeft, float[] edgeReflectivity, int materialId)
        {
            Points = points;
            InteriorIsLeft = interiorIsLeft;
            EdgeReflectivity = edgeReflectivity;
            MaterialId = materialId;
        }
    }

    // The whole scene's occluders, flattened into one contiguously-numbered
    // list - what Visibility.Compute sweeps.
    public sealed class RoomSegments
    {
        private readonly Segment[] _all;
        public IReadOnlyList<Segment> All => _all;

        private RoomSegments(Segment[] all)
        {
            _all = all;
        }

        public static RoomSegments From(IReadOnlyList<SegmentSource> sources)
        {
            var list = new List<Segment>();
            int id = 0;
            foreach (var source in sources)
            {
                int n = source.Points.Length;
                for (int i = 0; i < n; i++)
                {
                    var a = source.Points[i];
                    var b = source.Points[(i + 1) % n];
                    float reflectivity = source.EdgeReflectivity != null ? source.EdgeReflectivity[i] : 1f;
                    list.Add(new Segment(id, a, b, reflectivity, source.MaterialId, source.InteriorIsLeft));
                    id++;
                }
            }
            return new RoomSegments(list.ToArray());
        }

        // A copy with some segments moved (same ids, reflectivity and
        // material). Used for open doors: their edges are parked as tiny
        // segments far outside the room (ParkedAt), so ids stay stable for
        // everything keyed by them while the doorway itself is clear.
        public RoomSegments WithMoved(IReadOnlyDictionary<int, (Vec2 a, Vec2 b)> moved)
        {
            var copy = (Segment[])_all.Clone();
            foreach (var kv in moved)
            {
                var s = copy[kv.Key];
                copy[kv.Key] = new Segment(s.Id, kv.Value.a, kv.Value.b, s.Reflectivity, s.MaterialId, s.InteriorIsLeft);
            }
            return new RoomSegments(copy);
        }

        // Where segment id is parked when it should not exist: a 1 cm stub
        // far from any room, so it is never inside a wave's reach or a
        // player's sight, and never zero-length.
        public static (Vec2 a, Vec2 b) ParkedAt(int id)
        {
            var a = new Vec2(-1000f - 0.1f * id, -1000f);
            return (a, a + new Vec2(0f, 0.01f));
        }

        // Evenly-spaced points on a circle, walked CCW - used for the pillar
        // (and any other round object) as a regular polygon stand-in.
        public static Vec2[] Ngon(Vec2 centre, float radius, int sides)
        {
            var points = new Vec2[sides];
            for (int i = 0; i < sides; i++)
            {
                float angle = 2f * MathF.PI * i / sides;
                points[i] = centre + new Vec2(MathF.Cos(angle), MathF.Sin(angle)) * radius;
            }
            return points;
        }
    }
}
