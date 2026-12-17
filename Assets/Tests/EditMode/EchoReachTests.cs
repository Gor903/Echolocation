using NUnit.Framework;
using EchoLocation.Core;

namespace EchoLocation.Tests
{
    public class EchoReachTests
    {
        [Test]
        public void Radius_IsWhereTheReturnBudgetExactlyCoversTheWayBack()
        {
            float r = EchoReach.Radius(lifeDistance: 7.5f, bounceKeep: 0.6f);
            Assert.AreEqual(2.8125f, r, 1e-4f);
            Assert.IsTrue(RevealGate.EchoReachesPlayer(r - 1e-3f, r - 1e-3f, 7.5f, 0.6f));
            Assert.IsFalse(RevealGate.EchoReachesPlayer(r + 1e-3f, r + 1e-3f, 7.5f, 0.6f));
        }

        [Test]
        public void Radius_IsZero_WhenNothingBounces()
        {
            Assert.AreEqual(0f, EchoReach.Radius(7.5f, 0f));
        }

        [Test]
        public void ClipToDisc_KeepsOnlyThePartOfTheWallInsideTheReach()
        {
            // Wall y=2 from x=-5 to x=5, origin at (0,0), radius sqrt(8):
            // inside where x^2 + 4 <= 8, i.e. x in [-2, 2] -> t in [0.3, 0.7].
            var a = new Vec2(-5f, 2f);
            var b = new Vec2(5f, 2f);
            float t0 = 0f, t1 = 1f;
            Assert.IsTrue(EchoReach.ClipToDisc(a, b, Vec2.Zero, System.MathF.Sqrt(8f), ref t0, ref t1));
            Assert.AreEqual(0.3f, t0, 1e-4f);
            Assert.AreEqual(0.7f, t1, 1e-4f);
        }

        [Test]
        public void ClipToDisc_RespectsTheIncomingRange()
        {
            var a = new Vec2(-5f, 2f);
            var b = new Vec2(5f, 2f);
            float t0 = 0.5f, t1 = 0.9f;
            Assert.IsTrue(EchoReach.ClipToDisc(a, b, Vec2.Zero, System.MathF.Sqrt(8f), ref t0, ref t1));
            Assert.AreEqual(0.5f, t0, 1e-4f);
            Assert.AreEqual(0.7f, t1, 1e-4f);
        }

        [Test]
        public void ClipToDisc_WallEntirelyOutOfReach_IsRejected()
        {
            float t0 = 0f, t1 = 1f;
            Assert.IsFalse(EchoReach.ClipToDisc(new Vec2(-5f, 4f), new Vec2(5f, 4f), Vec2.Zero, 3f, ref t0, ref t1));
        }

        [Test]
        public void ClipToDisc_RangeOutsideTheDisc_IsRejected_EvenIfTheWallCrossesIt()
        {
            float t0 = 0.8f, t1 = 1f;
            Assert.IsFalse(EchoReach.ClipToDisc(new Vec2(-5f, 2f), new Vec2(5f, 2f), Vec2.Zero, System.MathF.Sqrt(8f), ref t0, ref t1));
        }
    }
}
