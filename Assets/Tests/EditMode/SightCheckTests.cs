using System;
using System.Collections.Generic;
using NUnit.Framework;
using EchoLocation.Core;

namespace EchoLocation.Tests
{
    // Gor's playtest, 17 Dec: some of the farthest wall lines didn't show
    // until a second press. EchoScheduler re-checks each reveal chunk
    // against the player's sight when its time comes; standing still, the
    // answer must always be "yes" for every chunk the press itself lit.
    public class SightCheckTests
    {
        private const float Life = 7.5f;
        private const float ChunkMeters = 0.5f;

        private static RoomSegments Corridor()
        {
            var layout = HotelLayout.Default;
            return RoomSegments.From(new[] { new SegmentSource(layout.Points, true, layout.EdgeReflectivity, 0) });
        }

        private static IEnumerable<(int seg, float t, Vec2 point)> ChunkMidpoints(RoomSegments segments, List<VisibleInterval> pressIntervals)
        {
            foreach (var v in pressIntervals)
            {
                var s = segments.All[v.SegmentId];
                int chunks = Math.Max(1, (int)Math.Ceiling((v.T1 - v.T0) * s.Length / ChunkMeters));
                for (int c = 0; c < chunks; c++)
                {
                    float t = v.T0 + (v.T1 - v.T0) * (c + 0.5f) / chunks;
                    yield return (v.SegmentId, t, s.PointAt(t));
                }
            }
        }

        [Test]
        public void StandingStill_EveryChunkThePressLit_IsStillSeen()
        {
            var segments = Corridor();
            var rnd = new Random(3);
            int total = 0, unseen = 0;
            for (int k = 0; k < 200; k++)
            {
                var origin = new Vec2(-2.5f + (float)rnd.NextDouble() * 18f, -1f + (float)rnd.NextDouble() * 2f);
                var press = new List<VisibleInterval>();
                Visibility.Compute(origin, segments, Life, press);
                var player = new List<VisibleInterval>();
                Visibility.Compute(origin, segments, SightCheck.PlayerRadius(Life), player);

                foreach (var (seg, t, _) in ChunkMidpoints(segments, press))
                {
                    total++;
                    if (!SightCheck.Sees(player, seg, t)) unseen++;
                }
            }
            Assert.Greater(total, 1000, "vacuity guard");
            Assert.AreEqual(0, unseen, $"{unseen} of {total} chunks would be wrongly hidden");
        }

        // The old check, kept as a record of the bug: the polygon
        // point-in-triangle test at the wave's own radius misses a large
        // share of on-wall points near its far edge.
        [Test]
        public void OldPolygonCheck_MissedChunksNearTheFarEdge()
        {
            var segments = Corridor();
            var rnd = new Random(3);
            int unseen = 0;
            for (int k = 0; k < 200; k++)
            {
                var origin = new Vec2(-2.5f + (float)rnd.NextDouble() * 18f, -1f + (float)rnd.NextDouble() * 2f);
                var press = new List<VisibleInterval>();
                var poly = Visibility.Compute(origin, segments, Life, press);
                foreach (var (_, _, p) in ChunkMidpoints(segments, press))
                    if (!Visibility.IsVisible(poly, p)) unseen++;
            }
            Assert.Greater(unseen, 0, "if this ever reaches 0 the polygon test got fixed; the interval check stays either way");
        }

        [Test]
        public void MovingBehindAWall_HidesTheChunk()
        {
            var segments = Corridor();
            // A bottom room's far wall, seen from its doorway, then from far down the corridor.
            var inDoor = new Vec2(0f, -1.6f);
            var press = new List<VisibleInterval>();
            Visibility.Compute(inDoor, segments, Life, press);
            int farWall = -1;
            foreach (var s in segments.All)
                if (Math.Abs(s.A.Y + 4.75f) < 1e-3f && Math.Abs(s.B.Y + 4.75f) < 1e-3f && s.A.X < 0f && s.B.X > 0f) farWall = s.Id;
            Assert.GreaterOrEqual(farWall, 0, "vacuity guard: room 0's far wall");

            var player = new List<VisibleInterval>();
            Visibility.Compute(new Vec2(9f, 1f), segments, SightCheck.PlayerRadius(Life), player);
            Assert.IsFalse(SightCheck.Sees(player, farWall, 0.5f), "from far down the corridor, the room's far wall is hidden");
        }
    }
}
