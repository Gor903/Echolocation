using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using EchoLocation.Core;

// Wall-clock cost of one Visibility.Compute on the shipped layout: the plan's
// real claim is "microseconds per impulse", not a complexity class.
public static class TimeVisibility
{
    public static string Run()
    {
        var sb = new StringBuilder();
        var layout = HotelLayout.Default;
        var segments = RoomSegments.From(new[]
        {
            new SegmentSource(layout.Points, true, layout.EdgeReflectivity, 0),
        });
        sb.AppendLine($"HotelCorridor segments = {segments.All.Count}");

        var origin = new Vec2(-1.9f, 1.2f);
        var intervals = new List<VisibleInterval>();

        // F1 regression: segment 26 must be reported again.
        Visibility.Compute(origin, segments, 50f, intervals);
        bool found26 = false;
        foreach (var iv in intervals)
            if (iv.SegmentId == 26) { found26 = true; sb.AppendLine($"segment 26 -> T=[{iv.T0:F4},{iv.T1:F4}]"); }
        if (!found26) sb.AppendLine("segment 26 -> STILL DROPPED");

        Time(sb, "HotelCorridor (52 seg)", segments, origin, intervals);

        // With pillars, the realistic worst case for a level.
        var sources = new List<SegmentSource>
        {
            new SegmentSource(layout.Points, true, layout.EdgeReflectivity, 0),
        };
        for (int i = 0; i < 8; i++)
        {
            var c = new Vec2(1f + i * 2f, -1.0f);
            sources.Add(new SegmentSource(RoomSegments.Ngon(c, 0.35f, 16), false, null, 3));
        }
        var withPillars = RoomSegments.From(sources);
        sb.AppendLine($"\nwith 8 pillars = {withPillars.All.Count} segments");
        Time(sb, "HotelCorridor + 8 pillars", withPillars, origin, intervals);

        return sb.ToString();
    }

    private static void Time(StringBuilder sb, string label, RoomSegments segs, Vec2 origin, List<VisibleInterval> intervals)
    {
        for (int i = 0; i < 200; i++) Visibility.Compute(origin, segs, 50f, intervals); // warm up / JIT

        const int N = 1000;
        var sw = Stopwatch.StartNew();
        for (int i = 0; i < N; i++) Visibility.Compute(origin, segs, 50f, intervals);
        sw.Stop();
        double usPerCall = sw.Elapsed.TotalMilliseconds * 1000.0 / N;
        sb.AppendLine($"{label}: {usPerCall:F1} us per Compute  ({intervals.Count} intervals)");
    }
}
