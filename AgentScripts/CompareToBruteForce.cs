using System;
using System.Collections.Generic;
using System.Text;
using EchoLocation.Core;

// Ground-truth check: does the sweep's reported coverage per segment match a
// dense brute-force line-of-sight sample? Reports only material disagreements.
public static class CompareToBruteForce
{
    private const float Eps = 1e-6f;
    private const int Samples = 400;

    public static string Run()
    {
        var layout = HotelLayout.Default;
        var sources = new List<SegmentSource>
        {
            new SegmentSource(layout.Points, true, layout.EdgeReflectivity, 0),
        };
        for (int i = 0; i < 4; i++)
            sources.Add(new SegmentSource(RoomSegments.Ngon(new Vec2(2f + i * 3f, -1.0f), 0.35f, 16), false, null, 3));
        var segments = RoomSegments.From(sources);
        var all = segments.All;

        var sb = new StringBuilder();
        sb.AppendLine($"segments = {all.Count}");

        // Only positions the player can actually occupy: inside, and at least
        // playerRadius (0.3) clear of every wall. A grazing origin 0.05 m from
        // a wall is unreachable in game and not worth chasing.
        var origins = new List<Vec2>();
        for (int xi = 0; xi < 24; xi++)
        {
            for (int yi = 0; yi < 10; yi++)
            {
                var o = new Vec2(-2.5f + xi * 0.9f, -3.6f + yi * 0.6f);
                if (Legal(o, all)) origins.Add(o);
            }
        }
        sb.AppendLine($"legal player positions sampled = {origins.Count}");

        var intervals = new List<VisibleInterval>();
        int bad = 0;
        float worstOver = 0f, worstUnder = 0f;

        foreach (var o in origins)
        {
            Visibility.Compute(o, segments, 50f, intervals);

            // Reported coverage mask per segment.
            var covered = new Dictionary<int, bool[]>();
            foreach (var iv in intervals)
            {
                if (!covered.TryGetValue(iv.SegmentId, out var mask))
                    covered[iv.SegmentId] = mask = new bool[Samples];
                for (int s = 0; s < Samples; s++)
                {
                    float t = (s + 0.5f) / Samples;
                    if (t >= iv.T0 && t <= iv.T1) mask[s] = true;
                }
            }

            for (int i = 0; i < all.Count; i++)
            {
                var seg = all[i];
                covered.TryGetValue(i, out var mask);
                int missing = 0, extra = 0;
                for (int s = 0; s < Samples; s++)
                {
                    float t = (s + 0.5f) / Samples;
                    bool truth = Clear(o, seg.PointAt(t), all, i);
                    bool rep = mask != null && mask[s];
                    if (truth && !rep) missing++;
                    if (!truth && rep) extra++;
                }
                float missM = missing / (float)Samples * seg.Length;
                float extraM = extra / (float)Samples * seg.Length;
                if (missM > worstUnder) worstUnder = missM;
                if (extraM > worstOver) worstOver = extraM;
                if (missM > 0.15f || extraM > 0.15f)
                {
                    bad++;
                    if (bad <= 12)
                        sb.AppendLine($"  o=({o.X:F1},{o.Y:F1}) seg {i} len={seg.Length:F2}: missing={missM:F2}m extra={extraM:F2}m");
                }
            }
        }

        sb.AppendLine($"\nsegment/position pairs disagreeing >0.15 m: {bad} (of {all.Count * origins.Count})");
        sb.AppendLine($"worst MISSING (visible but unreported) = {worstUnder:F3} m");
        sb.AppendLine($"worst EXTRA   (reported but occluded)  = {worstOver:F3} m");
        return sb.ToString();
    }

    private static bool Clear(Vec2 o, Vec2 p, IReadOnlyList<Segment> all, int skip)
    {
        for (int i = 0; i < all.Count; i++)
        {
            if (i == skip) continue;
            if (SegmentsCross(o, p, all[i].A, all[i].B)) return false;
        }
        return true;
    }

    private static bool SegmentsCross(Vec2 p1, Vec2 p2, Vec2 p3, Vec2 p4)
    {
        float d1 = Cross(p3, p4, p1), d2 = Cross(p3, p4, p2);
        float d3 = Cross(p1, p2, p3), d4 = Cross(p1, p2, p4);
        return ((d1 > Eps && d2 < -Eps) || (d1 < -Eps && d2 > Eps))
            && ((d3 > Eps && d4 < -Eps) || (d3 < -Eps && d4 > Eps));
    }

    private static float Cross(Vec2 a, Vec2 b, Vec2 c)
        => (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);

    // Inside the room (odd crossings) and clear of every wall by playerRadius.
    private static bool Legal(Vec2 o, IReadOnlyList<Segment> all)
    {
        int crossings = 0;
        var far = new Vec2(o.X + 1000f, o.Y + 0.0001f);
        for (int i = 0; i < all.Count; i++)
        {
            if (SegmentsCross(o, far, all[i].A, all[i].B)) crossings++;
            if (PointSegDist(o, all[i].A, all[i].B) < 0.3f) return false;
        }
        return (crossings % 2) == 1;
    }

    private static float PointSegDist(Vec2 p, Vec2 a, Vec2 b)
    {
        var ab = b - a;
        float len2 = ab.X * ab.X + ab.Y * ab.Y;
        if (len2 < Eps) return Vec2.Distance(p, a);
        float t = ((p.X - a.X) * ab.X + (p.Y - a.Y) * ab.Y) / len2;
        t = Math.Max(0f, Math.Min(1f, t));
        return Vec2.Distance(p, a + ab * t);
    }
}
