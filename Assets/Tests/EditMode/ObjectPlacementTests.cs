using NUnit.Framework;
using EchoLocation.Core;

namespace EchoLocation.Tests
{
    public class ObjectPlacementTests
    {
        private static Vec2[] RoomPoints() => new[]
        {
            new Vec2(-12, -8), new Vec2(12, -8), new Vec2(12, 0),
            new Vec2(5, 0), new Vec2(5, 6), new Vec2(-6, 8), new Vec2(-12, 4),
        };

        [Test]
        public void Places_RequestedCount_WhenRoomIsRoomy()
        {
            var poly = new Polygon(RoomPoints());
            var result = ObjectPlacement.Place(poly, count: 6, footprintRadius: 0.6f,
                avoid: new Vec2(-4, -2), avoidRadius: 1.5f, seed: 1);
            Assert.AreEqual(6, result.Length);
        }

        [Test]
        public void NoTwoFootprintsOverlap_Over200SeededRuns()
        {
            var poly = new Polygon(RoomPoints());
            for (int seed = 1; seed <= 200; seed++)
            {
                var placed = ObjectPlacement.Place(poly, count: 8, footprintRadius: 0.6f,
                    avoid: new Vec2(-4, -2), avoidRadius: 1.5f, seed: seed);
                for (int i = 0; i < placed.Length; i++)
                {
                    for (int j = i + 1; j < placed.Length; j++)
                    {
                        float d = Vec2.Distance(placed[i], placed[j]);
                        Assert.GreaterOrEqual(d, 1.2f - 1e-3f,
                            $"seed {seed}: objects {i} and {j} overlap ({d})");
                    }
                }
            }
        }

        [Test]
        public void AllFootprintsInsidePolygon_IncludingTheNotch()
        {
            var poly = new Polygon(RoomPoints());
            var placed = ObjectPlacement.Place(poly, count: 8, footprintRadius: 0.6f,
                avoid: new Vec2(-4, -2), avoidRadius: 1.5f, seed: 7);
            foreach (var p in placed)
            {
                Assert.IsTrue(poly.Contains(p), $"object at {p} is outside the room");
            }
        }

        [Test]
        public void AllFootprintsClearOfPlayerSpawn()
        {
            var poly = new Polygon(RoomPoints());
            var spawn = new Vec2(-4, -2);
            var placed = ObjectPlacement.Place(poly, count: 8, footprintRadius: 0.6f,
                avoid: spawn, avoidRadius: 1.5f, seed: 3);
            foreach (var p in placed)
            {
                Assert.GreaterOrEqual(Vec2.Distance(p, spawn), 1.5f - 1e-3f);
            }
        }

        [Test]
        public void SameSeed_SamePlacement()
        {
            var poly = new Polygon(RoomPoints());
            var a = ObjectPlacement.Place(poly, 6, 0.6f, new Vec2(-4, -2), 1.5f, seed: 42);
            var b = ObjectPlacement.Place(poly, 6, 0.6f, new Vec2(-4, -2), 1.5f, seed: 42);
            Assert.AreEqual(a.Length, b.Length);
            for (int i = 0; i < a.Length; i++)
            {
                Assert.AreEqual(a[i].X, b[i].X, 1e-6f);
                Assert.AreEqual(a[i].Y, b[i].Y, 1e-6f);
            }
        }

        [Test]
        public void TinyRoom_ReturnsFewerThanRequested_RatherThanHanging()
        {
            var tiny = new Polygon(new[]
            {
                new Vec2(-1, -1), new Vec2(1, -1), new Vec2(1, 1), new Vec2(-1, 1),
            });
            var placed = ObjectPlacement.Place(tiny, count: 8, footprintRadius: 0.6f,
                avoid: new Vec2(0, 0), avoidRadius: 0.5f, seed: 1, maxAttempts: 200);
            Assert.Less(placed.Length, 8);
        }
    }
}
