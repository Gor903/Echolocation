using NUnit.Framework;
using EchoLocation.Core;

namespace EchoLocation.Tests
{
    public class HotelLayoutTests
    {
        [Test]
        public void Polygon_IsSimple()
        {
            var layout = HotelLayout.Default;
            var poly = new Polygon(layout.Points);
            Assert.IsTrue(poly.IsSimple());
        }

        [Test]
        public void Winding_IsCounterClockwise()
        {
            var layout = HotelLayout.Default;
            var poly = new Polygon(layout.Points);
            Assert.Greater(poly.SignedArea(), 0f);
        }

        [Test]
        public void EdgeReflectivity_HasOneEntryPerEdge()
        {
            var layout = HotelLayout.Default;
            Assert.AreEqual(layout.Points.Length, layout.EdgeReflectivity.Length);
        }

        [Test]
        public void EachRoom_HasExactlyOneFeatureWall_WithItsTargetCoefficient()
        {
            var layout = HotelLayout.Default;
            float[] expected = { 1.0f, 0.8f, 0.6f, 0.4f, 0.2f, 0.0f };

            Assert.AreEqual(6, layout.FeatureEdge.Length);
            Assert.AreEqual(6, new System.Collections.Generic.HashSet<int>(layout.FeatureEdge).Count, "FeatureEdge entries must be distinct");

            for (int i = 0; i < 6; i++)
            {
                Assert.AreEqual(expected[i], layout.EdgeReflectivity[layout.FeatureEdge[i]], 1e-5f, $"room {i}");
            }
        }

        [Test]
        public void EveryNonFeatureEdge_KeepsTheDefaultOne()
        {
            var layout = HotelLayout.Default;
            var featureSet = new System.Collections.Generic.HashSet<int>(layout.FeatureEdge);
            for (int i = 0; i < layout.EdgeReflectivity.Length; i++)
            {
                if (featureSet.Contains(i)) continue;
                Assert.AreEqual(1f, layout.EdgeReflectivity[i], 1e-5f, $"edge {i}");
            }
        }

        [Test]
        public void ExactlyFiveEdges_AreBelowOne()
        {
            var layout = HotelLayout.Default;
            int belowOne = 0;
            foreach (var r in layout.EdgeReflectivity)
            {
                if (r < 1f - 1e-5f) belowOne++;
            }
            Assert.AreEqual(5, belowOne);
        }

        [Test]
        public void PlayerSpawn_IsInsideThePolygon()
        {
            var layout = HotelLayout.Default;
            var poly = new Polygon(layout.Points);
            Assert.IsTrue(poly.Contains(layout.PlayerSpawn));
        }

        [Test]
        public void DoorOpening_IsWiderThanThePlayer()
        {
            // TuningAsset.playerRadius default is 0.3f - the door must clear
            // the player's full diameter plus a comfortable margin.
            const float playerRadius = 0.3f;
            var spec = HotelLayoutSpec.Default;
            Assert.Greater(spec.DoorWidth, 2f * playerRadius + 0.5f);
        }

        [Test]
        public void EveryWallOfARoom_IsWithinEchoReach_FromThatRoomsCentre()
        {
            // waveSpeed=5, lifeSeconds=1.5 -> lifeDistance=7.5; bounceKeep=0.6.
            const float lifeDistance = 7.5f;
            const float bounceKeep = 0.6f;

            var layout = HotelLayout.Default;
            var poly = new Polygon(layout.Points);

            // Figure out which vertex indices belong to each room: walk the
            // feature edges back out to the throat step on either side using
            // the same detour shape every room was built with (8 vertices,
            // feature edge is the 4th one added).
            for (int room = 0; room < 6; room++)
            {
                int featureStart = layout.FeatureEdge[room];
                for (int offset = -3; offset <= 4; offset++)
                {
                    var v = layout.Points[(featureStart + offset + poly.Count) % poly.Count];
                    float outbound = Vec2.Distance(layout.RoomCentre[room], v);
                    bool reaches = RevealGate.EchoReachesPlayer(outbound, outbound, lifeDistance, bounceKeep);
                    Assert.IsTrue(reaches, $"room {room} vertex offset {offset} at distance {outbound} unreachable");
                }
            }
        }

        [Test]
        public void Build_IsDeterministic()
        {
            var reflectivities = new[] { 1f, 0.8f, 0.6f, 0.4f, 0.2f, 0f };
            var a = HotelLayout.Build(HotelLayoutSpec.Default, reflectivities);
            var b = HotelLayout.Build(HotelLayoutSpec.Default, reflectivities);

            CollectionAssert.AreEqual(a.Points, b.Points);
            CollectionAssert.AreEqual(a.EdgeReflectivity, b.EdgeReflectivity);
            CollectionAssert.AreEqual(a.FeatureEdge, b.FeatureEdge);
            CollectionAssert.AreEqual(a.RoomCentre, b.RoomCentre);
        }
    }
}
