using NUnit.Framework;
using EchoLocation.Core;

namespace EchoLocation.Tests
{
    public class PolygonTests
    {
        private static Vec2[] RoomPoints() => new[]
        {
            new Vec2(-12, -8), new Vec2(12, -8), new Vec2(12, 0),
            new Vec2(5, 0), new Vec2(5, 6), new Vec2(-6, 8), new Vec2(-12, 4),
        };

        [Test]
        public void RoomPolygon_IsSimple_NoSelfIntersection()
        {
            var poly = new Polygon(RoomPoints());
            Assert.IsTrue(poly.IsSimple());
        }

        [Test]
        public void RoomPolygon_HasAtLeastOneReflexVertex()
        {
            var poly = new Polygon(RoomPoints());
            bool anyReflex = false;
            for (int i = 0; i < poly.Count; i++)
            {
                if (poly.IsReflex(i)) anyReflex = true;
            }
            Assert.IsTrue(anyReflex);
        }

        [Test]
        public void Contains_PointInsideNotch_IsFalse()
        {
            var poly = new Polygon(RoomPoints());
            // (8, 3) sits in the notch cut out by the reflex corner at (5,0)-(5,6).
            Assert.IsFalse(poly.Contains(new Vec2(8, 3)));
        }

        [Test]
        public void Contains_PointWellInsideMainBody_IsTrue()
        {
            var poly = new Polygon(RoomPoints());
            Assert.IsTrue(poly.Contains(new Vec2(-4, -2)));
        }
    }
}
