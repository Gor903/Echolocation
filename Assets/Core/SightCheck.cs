using System.Collections.Generic;

namespace EchoLocation.Core
{
    // "Can the player still see this point on this wall?" asked of the
    // player's own visible intervals (Visibility.Compute's output), not of
    // the visibility polygon with a point-in-triangle test.
    //
    // The polygon test failed for about 1 in 9 wall chunks in the hotel
    // corridor: a chunk's midpoint sits exactly on the polygon's boundary
    // (it is on the wall), and near the far edge of the polygon's radius the
    // boundary is a chord that cuts inside the true circle. EchoScheduler
    // then suppressed those chunks and retracted them from the trail, so
    // the farthest wall lines didn't show until a second press brought an
    // earlier reveal back (Gor's playtest, 17 Dec). The intervals carry the
    // exact segment parameters, so the same position never disagrees with
    // itself.
    public static class SightCheck
    {
        private const float Tolerance = 1e-4f;

        public static bool Sees(IReadOnlyList<VisibleInterval> playerIntervals, int segmentId, float t)
        {
            for (int i = 0; i < playerIntervals.Count; i++)
            {
                var iv = playerIntervals[i];
                if (iv.SegmentId == segmentId && t >= iv.T0 - Tolerance && t <= iv.T1 + Tolerance) return true;
            }
            return false;
        }

        // The player's sight check is about walls in the way, not range:
        // compute their intervals out past anything the wave can have
        // touched, so a chunk at the wave's far edge is never cut by the
        // radius itself.
        public static float PlayerRadius(float lifeDistance) => lifeDistance * 2f;
    }
}
