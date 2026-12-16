using NUnit.Framework;
using EchoLocation.Core;

namespace EchoLocation.Tests
{
    public class RoomSegmentsTests
    {
        // Same compact heptagon RoomBuilder actually builds (RoomBuilder.cs:117-121).
        private static Vec2[] Heptagon() => new[]
        {
            new Vec2(-3, -3), new Vec2(3, -3), new Vec2(3, 1),
            new Vec2(1, 1), new Vec2(1, 3), new Vec2(-1, 3), new Vec2(-3, 1),
        };

        [Test]
        public void From_Heptagon_ProducesSevenSegments_WithInteriorNormalsPointingInward()
        {
            var heptagon = Heptagon();
            var source = new SegmentSource(heptagon, interiorIsLeft: true, edgeReflectivity: null, materialId: 0);
            var segments = RoomSegments.From(new[] { source });

            Assert.AreEqual(7, segments.All.Count);

            var polygon = new Polygon(heptagon);
            const float probe = 0.01f;
            foreach (var segment in segments.All)
            {
                var mid = segment.PointAt(0.5f);
                var inward = mid + segment.Normal * probe;
                var outward = mid - segment.Normal * probe;
                Assert.IsTrue(polygon.Contains(inward), $"segment {segment.Id} normal should point inward");
                Assert.IsFalse(polygon.Contains(outward), $"segment {segment.Id} normal should not point outward");
            }
        }

        [Test]
        public void From_WithPerEdgeReflectivity_CarriesEachEdgesOwnValue()
        {
            var square = new[] { new Vec2(0, 0), new Vec2(4, 0), new Vec2(4, 4), new Vec2(0, 4) };
            var reflectivity = new[] { 1f, 0.8f, 0.4f, 0f };
            var source = new SegmentSource(square, interiorIsLeft: true, reflectivity, materialId: 2);
            var segments = RoomSegments.From(new[] { source });

            Assert.AreEqual(4, segments.All.Count);
            for (int i = 0; i < 4; i++)
            {
                Assert.AreEqual(reflectivity[i], segments.All[i].Reflectivity, 1e-5f);
                Assert.AreEqual(2, segments.All[i].MaterialId);
            }
        }

        [Test]
        public void Ngon_SixteenSides_PutsEveryVertexOnTheCircle_AndClosesTheLoop()
        {
            var centre = new Vec2(2, 3);
            const float radius = 0.4f;
            var points = RoomSegments.Ngon(centre, radius, sides: 16);

            Assert.AreEqual(16, points.Length);
            foreach (var p in points)
            {
                Assert.AreEqual(radius, Vec2.Distance(centre, p), 1e-4f);
            }

            // Fed through SegmentSource/From, the last segment closes back to the first vertex.
            var source = new SegmentSource(points, interiorIsLeft: false, edgeReflectivity: null, materialId: 3);
            var segments = RoomSegments.From(new[] { source });
            Assert.AreEqual(16, segments.All.Count);
            var last = segments.All[15];
            Assert.AreEqual(points[0].X, last.B.X, 1e-5f);
            Assert.AreEqual(points[0].Y, last.B.Y, 1e-5f);
        }
    }
}
