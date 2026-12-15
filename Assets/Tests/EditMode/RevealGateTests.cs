using NUnit.Framework;
using EchoLocation.Core;

namespace EchoLocation.Tests
{
    public class RevealGateTests
    {
        [Test]
        public void IsDirectEcho_OnlyZeroBounces()
        {
            Assert.IsTrue(RevealGate.IsDirectEcho(0));
            Assert.IsFalse(RevealGate.IsDirectEcho(1));
            Assert.IsFalse(RevealGate.IsDirectEcho(2));
        }

        [Test]
        public void FacesPlayer_TrueInFront_FalseBehindOrOnSurface()
        {
            var normal = new Vec2(0, 1);
            var sample = new Vec2(0, 0);

            Assert.IsTrue(RevealGate.FacesPlayer(normal, sample, new Vec2(0, 1)));
            Assert.IsFalse(RevealGate.FacesPlayer(normal, sample, new Vec2(0, -1)));
            Assert.IsFalse(RevealGate.FacesPlayer(normal, sample, new Vec2(1, 0)));
        }

        [Test]
        public void OcclusionProbeLength_StopsShortOfTheSurfaceItself()
        {
            float expected = 5f - RevealGate.SurfaceStandoff - RevealGate.OccluderSlack;
            Assert.AreEqual(expected, RevealGate.OcclusionProbeLength(5f), 1e-5f);
        }

        [Test]
        public void OcclusionProbeLength_NeverNegative()
        {
            Assert.AreEqual(0f, RevealGate.OcclusionProbeLength(0.01f), 1e-5f);
        }

        [Test]
        public void PassesInterference_BelowTheFloor_Blocks()
        {
            Assert.IsFalse(RevealGate.PassesInterference(gain: 0.2f, floor: 0.35f));
        }

        [Test]
        public void PassesInterference_AtOrAboveTheFloor_Allows()
        {
            Assert.IsTrue(RevealGate.PassesInterference(gain: 0.35f, floor: 0.35f));
            Assert.IsTrue(RevealGate.PassesInterference(gain: 1.8f, floor: 0.35f));
        }

        [Test]
        public void InterferenceDoesNotRelaxTheDirectEchoRule()
        {
            // Option (b): reflections may modulate a reveal a direct path
            // already earned, never create one on their own. A 1-bounce hit
            // with a strongly constructive gain must still not count as a
            // direct echo - PassesInterference is an additional gate on top
            // of IsDirectEcho, never a substitute for it.
            Assert.IsFalse(RevealGate.IsDirectEcho(bounces: 1));
            Assert.IsTrue(RevealGate.PassesInterference(gain: 2.0f, floor: 0.35f));
        }

        [Test]
        public void EchoReachesPlayer_UserWorkedExample_WallAt2Point5m_NeverArrives()
        {
            // waveSpeed=5, lifeSeconds=1 -> lifeDistance=5, wall 2.5m away:
            // return budget after the touch is 1.5m, but the straight trip
            // back needs 2.5m - the echo is 1m short and must not reveal.
            Assert.IsFalse(RevealGate.EchoReachesPlayer(
                outbound: 2.5f, straightReturn: 2.5f, lifeDistance: 5f, bounceKeep: 0.6f));
        }

        [Test]
        public void EchoReachesPlayer_WhenReturnBudgetExactlyMatches_IsTrue()
        {
            Assert.IsTrue(RevealGate.EchoReachesPlayer(
                outbound: 1f, straightReturn: 1.5f, lifeDistance: 5f, bounceKeep: 0.6f));
        }

        [Test]
        public void EchoReachesPlayer_ACloserWall_StillArrivesWithinTheSameBudget()
        {
            // Same tuning, but 1m away instead of 2.5m: return budget is
            // 0.6*(5-1)=2.4m, comfortably more than the 1m needed back.
            Assert.IsTrue(RevealGate.EchoReachesPlayer(
                outbound: 1f, straightReturn: 1f, lifeDistance: 5f, bounceKeep: 0.6f));
        }

        [Test]
        public void PassesReflectivity_AboveTheFloor_Allows()
        {
            Assert.IsTrue(RevealGate.PassesReflectivity(1.0f));
            Assert.IsTrue(RevealGate.PassesReflectivity(0.2f));
        }

        [Test]
        public void PassesReflectivity_AtZero_Blocks()
        {
            // A separate gate from PassesInterference's 0.35 floor - this
            // one is about a surface being fully absorbing, not about
            // destructive interference.
            Assert.IsFalse(RevealGate.PassesReflectivity(0.0f));
        }
    }
}
