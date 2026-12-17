using System.Collections.Generic;
using NUnit.Framework;
using EchoLocation.Core;

namespace EchoLocation.Tests
{
    // The echo: one wall's reflection of the voice wave (MirrorFan). It must
    // live inside the room, starting at the wall and coming back toward the
    // player - not behind the wall, where the old mirror fan put it.
    public class MirrorFanTests
    {
        private const float Life = 7.5f;

        private static RoomSegments Corridor(out HotelLayout layout)
        {
            layout = HotelLayout.Default;
            return RoomSegments.From(new[] { new SegmentSource(layout.Points, true, layout.EdgeReflectivity, 0) });
        }

        private static int FindSegment(RoomSegments segments, Vec2 a, Vec2 b)
        {
            foreach (var s in segments.All)
                if (Vec2.Distance(s.A, a) < 1e-3f && Vec2.Distance(s.B, b) < 1e-3f) return s.Id;
            return -1;
        }

        private static VisibleInterval IntervalOf(Vec2 origin, RoomSegments segments, int id)
        {
            var intervals = new List<VisibleInterval>();
            Visibility.Compute(origin, segments, Life, intervals);
            foreach (var iv in intervals) if (iv.SegmentId == id) return iv;
            Assert.Fail("vacuity guard: the wall must be visible from the origin");
            return default;
        }

        // Inside or within 1 cm of the room outline (ray ends sit on walls).
        private static bool InsideRoom(Vec2[] poly, Vec2 p)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                var a = poly[i]; var b = poly[j];
                if (DistToSeg(p, a, b) < 0.01f) return true;
                if ((a.Y > p.Y) != (b.Y > p.Y) && p.X < (b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y) + a.X) inside = !inside;
            }
            return inside;
        }

        private static float DistToSeg(Vec2 p, Vec2 a, Vec2 b)
        {
            var ab = b - a;
            float t = System.Math.Clamp(Vec2.Dot(p - a, ab) / Vec2.Dot(ab, ab), 0f, 1f);
            return Vec2.Distance(p, a + ab * t);
        }

        private static bool InQuad(Vec2 p, Vec2 a, Vec2 b, Vec2 c, Vec2 d)
            => InTri(p, a, b, c) || InTri(p, a, c, d);

        private static bool InTri(Vec2 p, Vec2 a, Vec2 b, Vec2 c)
        {
            float c1 = Vec2.Cross(b - a, p - a), c2 = Vec2.Cross(c - b, p - b), c3 = Vec2.Cross(a - c, p - c);
            bool neg = c1 < -1e-6f || c2 < -1e-6f || c3 < -1e-6f;
            bool pos = c1 > 1e-6f || c2 > 1e-6f || c3 > 1e-6f;
            return !(neg && pos);
        }

        [Test]
        public void Echo_OffTheCorridorFloorWall_StaysOnTheRoomSide_AndComesBackOverThePlayer()
        {
            var segments = Corridor(out var layout);
            var origin = new Vec2(-2.5f, 0f);
            int floor = FindSegment(segments, new Vec2(-3f, -1.25f), new Vec2(-0.8f, -1.25f));
            Assert.GreaterOrEqual(floor, 0, "vacuity guard: corridor's first bottom wall");
            var iv = IntervalOf(origin, segments, floor);

            var wall = new List<Vec2>();
            var far = new List<Vec2>();
            Assert.IsTrue(MirrorFan.Build(origin, segments, floor, iv.T0, iv.T1, Life, wall, far, out var source));

            Assert.AreEqual(-2.5f, source.X, 1e-4f);
            Assert.AreEqual(-2.5f, source.Y, 1e-4f, "mirror source is the player reflected across y = -1.25");
            Assert.GreaterOrEqual(wall.Count, 2);
            for (int i = 0; i < wall.Count; i++)
            {
                Assert.AreEqual(-1.25f, wall[i].Y, 1e-3f, $"strip must start on the wall, got {wall[i].X},{wall[i].Y}");
                Assert.GreaterOrEqual(far[i].Y, -1.25f - 1e-3f, $"strip point behind the wall: {far[i].X},{far[i].Y}");
                Assert.IsTrue(InsideRoom(layout.Points, far[i]), $"strip ends outside the room: {far[i].X},{far[i].Y}");
            }

            bool overPlayer = false;
            for (int i = 0; i + 1 < wall.Count; i++)
                if (InQuad(origin, wall[i], far[i], far[i + 1], wall[i + 1])) overPlayer = true;
            Assert.IsTrue(overPlayer, "the echo off the wall below must pass back over the player");
        }

        [Test]
        public void Echo_NeverCoversAPointBehindItsWall()
        {
            var segments = Corridor(out _);
            var origin = new Vec2(-2.5f, 0f);
            int floor = FindSegment(segments, new Vec2(-3f, -1.25f), new Vec2(-0.8f, -1.25f));
            var iv = IntervalOf(origin, segments, floor);
            var wall = new List<Vec2>();
            var far = new List<Vec2>();
            MirrorFan.Build(origin, segments, floor, iv.T0, iv.T1, Life, wall, far, out _);

            foreach (var behind in new[] { new Vec2(-2.5f, -2f), new Vec2(-2f, -1.5f), new Vec2(-1.5f, -2.4f) })
            {
                for (int i = 0; i + 1 < wall.Count; i++)
                    Assert.IsFalse(InQuad(behind, wall[i], far[i], far[i + 1], wall[i + 1]), $"echo drawn behind the wall at {behind.X},{behind.Y}");
            }
        }

        [Test]
        public void Echo_StopsAtTheNextWall_ItDoesNotBounceTwice()
        {
            var segments = Corridor(out _);
            var origin = new Vec2(-2.5f, 0f);
            int floor = FindSegment(segments, new Vec2(-3f, -1.25f), new Vec2(-0.8f, -1.25f));
            var iv = IntervalOf(origin, segments, floor);
            var wall = new List<Vec2>();
            var far = new List<Vec2>();
            MirrorFan.Build(origin, segments, floor, iv.T0, iv.T1, Life, wall, far, out var source);

            // Straight up from the wall, the reflected wave crosses the
            // corridor and ends on the top wall (y = 1.25), 2.5 m away.
            for (int i = 0; i < far.Count; i++)
            {
                if (System.Math.Abs(far[i].X - wall[i].X) > 0.5f || Vec2.Distance(far[i], wall[i]) < 0.5f) continue;
                Assert.AreEqual(1.25f, far[i].Y, 0.02f, $"ray from wall {wall[i].X} ended at {far[i].X},{far[i].Y}");
            }
        }

        [Test]
        public void MirrorSource_AcrossAnAxisAlignedWall_ReflectsThePerpendicularComponentOnly()
        {
            var source = new Vec2(2, 3);
            var edgePoint = new Vec2(0, 0);
            var normal = new Vec2(0, 1);

            var mirror = MirrorFan.MirrorSource(source, edgePoint, normal);

            Assert.AreEqual(source.X, mirror.X, 1e-4f, "the component parallel to the wall must be unchanged");
            Assert.AreEqual(-source.Y, mirror.Y, 1e-4f, "the perpendicular component must flip across the wall");
        }

        [Test]
        public void MirrorSource_PathLength_EqualsIncidentPlusReflected()
        {
            // Symmetric setup on a y=0 wall: source S above, target X on the
            // same side, both at height 3, 4 apart horizontally. The
            // straight line from the mirror image to X crosses the wall at
            // the true specular reflection point; the mirror-image theorem
            // says |mirror - X| must equal the real bounced path length
            // |S - P| + |P - X|.
            var source = new Vec2(0, 3);
            var edgePoint = new Vec2(0, 0);
            var normal = new Vec2(0, 1);
            var target = new Vec2(4, 3);

            var mirror = MirrorFan.MirrorSource(source, edgePoint, normal);

            // Find where segment (mirror -> target) crosses the wall line y=0.
            float t = (0f - mirror.Y) / (target.Y - mirror.Y);
            var specular = Vec2.Lerp(mirror, target, t);

            float bouncedPath = Vec2.Distance(source, specular) + Vec2.Distance(specular, target);
            float mirrorPath = Vec2.Distance(mirror, target);

            Assert.AreEqual(mirrorPath, bouncedPath, 1e-3f);
        }
    }
}
