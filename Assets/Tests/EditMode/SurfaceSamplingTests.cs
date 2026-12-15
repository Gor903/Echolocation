using NUnit.Framework;
using EchoLocation.Core;

namespace EchoLocation.Tests
{
    public class SurfaceSamplingTests
    {
        [Test]
        public void Subdivide_ShortEdge_KeepsBothEndpoints()
        {
            var a = new Vec2(0, 0);
            var b = new Vec2(0.1f, 0);
            var pts = SurfaceSampling.Subdivide(a, b, spacing: 0.25f);
            Assert.AreEqual(a.X, pts[0].X, 1e-5f);
            Assert.AreEqual(b.X, pts[pts.Length - 1].X, 1e-5f);
        }

        [Test]
        public void Subdivide_SpacingNeverExceedsRequested()
        {
            var a = new Vec2(0, 0);
            var b = new Vec2(10, 0);
            var pts = SurfaceSampling.Subdivide(a, b, spacing: 0.25f);
            for (int i = 1; i < pts.Length; i++)
            {
                Assert.LessOrEqual(Vec2.Distance(pts[i - 1], pts[i]), 0.25f + 1e-4f);
            }
        }

        [Test]
        public void Normals_PointIntoTheRoomInterior()
        {
            // A horizontal bottom edge of a CCW room polygon: interior is above it (+Y).
            var normal = SurfaceSampling.EdgeNormal(new Vec2(0, 0), new Vec2(1, 0), ccwInteriorIsLeft: true);
            Assert.Greater(normal.Y, 0f);
        }

        [Test]
        public void SampleCount_ForTheRoomPolygon_IsAboutTwoEighty()
        {
            var room = new[]
            {
                new Vec2(-12, -8), new Vec2(12, -8), new Vec2(12, 0),
                new Vec2(5, 0), new Vec2(5, 6), new Vec2(-6, 8), new Vec2(-12, 4),
            };
            int total = 0;
            for (int i = 0; i < room.Length; i++)
            {
                var a = room[i];
                var b = room[(i + 1) % room.Length];
                total += SurfaceSampling.Subdivide(a, b, 0.25f).Length;
            }
            Assert.That(total, Is.InRange(200, 400));
        }
    }
}
