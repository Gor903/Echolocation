using System.Collections.Generic;
using NUnit.Framework;
using EchoLocation.Core;

namespace EchoLocation.Tests
{
    public class VisibilityPerfTests
    {
        // HotelCorridor's own 52 wall segments plus `pillarCount` 16-gon
        // pillars scattered along the corridor - unlike a convex room seen
        // from its own centre (which hands the sweep a trivially small,
        // constant active-segment set at every event, so linearity was
        // forced by the input rather than measured from the algorithm),
        // this gives every event a real, non-trivial candidate list.
        private static int SegmentTestCountFor(int pillarCount)
        {
            var layout = HotelLayout.Default;
            var sources = new List<SegmentSource>
            {
                new SegmentSource(layout.Points, interiorIsLeft: true, layout.EdgeReflectivity, materialId: 0),
            };
            for (int i = 0; i < pillarCount; i++)
            {
                var centre = new Vec2(-2f + i * 0.3f, 0f);
                var points = RoomSegments.Ngon(centre, 0.2f, sides: 16);
                sources.Add(new SegmentSource(points, interiorIsLeft: false, edgeReflectivity: null, materialId: 3));
            }
            var segments = RoomSegments.From(sources);
            var intervals = new List<VisibleInterval>();
            Visibility.Compute(layout.PlayerSpawn, segments, 50f, intervals);
            return Visibility.LastSegmentTestCount;
        }

        [Test]
        public void Compute_SegmentTestCount_GrowsSubQuadratically_AsOccluderCountGrows()
        {
            // Round 2: the event loop no longer re-scans every segment at
            // every sweep event. It keeps an active set of only the
            // segments currently crossing the sweep ray (ordered by
            // distance, since segments never cross each other), so its real
            // dominant cost - LastSegmentTestCount, incremented once per
            // ray/segment intersection test actually performed, whether
            // that's an active-set insert/remove comparison or the final
            // nearest-query - should grow close to n log n, not n^2.
            //
            // 4 pillars = 116 segments, 16 pillars = 308 segments (~2.65x
            // more). A true O(n^2) cost lands near 2.65^2 = ~7.05x (this is
            // exactly what the previous, quadratic implementation measured
            // here). An O(n log n) cost on this same ratio predicts roughly
            // 2.65 * (log(308)/log(116)) =~ 2.65 * 1.20 =~ 3.2x. The bound
            // below is set generously above that estimate but still well
            // short of quadratic, so it catches a regression back to O(n^2)
            // without being brittle against implementation noise.
            int countSmall = SegmentTestCountFor(4);
            int countBig = SegmentTestCountFor(16);

            Assert.Less(countBig, 5 * countSmall,
                "a sub-quadratic active-set sweep should cost well under the ~7.05x a quadratic scan costs here");
        }
    }
}
