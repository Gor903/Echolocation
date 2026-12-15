using NUnit.Framework;
using EchoLocation.Core;

namespace EchoLocation.Tests
{
    public class WaveMathTests
    {
        [Test]
        public void BounceAttenuation_ZeroBounces_IsOne()
        {
            Assert.AreEqual(1f, WaveMath.BounceAttenuation(0), 1e-5f);
        }

        [Test]
        public void BounceAttenuation_KeepsSixtyPercentPerBounce()
        {
            Assert.AreEqual(0.6f, WaveMath.BounceAttenuation(1), 1e-5f);
            Assert.AreEqual(0.36f, WaveMath.BounceAttenuation(2), 1e-5f);
        }

        [Test]
        public void IsDrawn_BeyondMaxBounces_IsFalse()
        {
            Assert.IsFalse(WaveMath.IsDrawn(bounces: 3, maxBounces: 2, travelled: 1f, life: 100f));
            Assert.IsTrue(WaveMath.IsDrawn(bounces: 2, maxBounces: 2, travelled: 1f, life: 100f));
        }

        [Test]
        public void IsDrawn_RespectsConfiguredMaxBounces_NotAHardcodedCap()
        {
            // maxDrawnBounces=1 (single-reflection mode): bounce 1 still drawn, bounce 2 is not.
            Assert.IsTrue(WaveMath.IsDrawn(bounces: 1, maxBounces: 1, travelled: 1f, life: 100f));
            Assert.IsFalse(WaveMath.IsDrawn(bounces: 2, maxBounces: 1, travelled: 1f, life: 100f));
        }

        [Test]
        public void RingStrengths_Are_100_60_35_18()
        {
            Assert.AreEqual(1.00f, WaveMath.RingStrength(0), 1e-5f);
            Assert.AreEqual(0.60f, WaveMath.RingStrength(1), 1e-5f);
            Assert.AreEqual(0.35f, WaveMath.RingStrength(2), 1e-5f);
            Assert.AreEqual(0.18f, WaveMath.RingStrength(3), 1e-5f);
        }

        [Test]
        public void DistanceFalloff_FullUntilFadeStart()
        {
            Assert.AreEqual(1f, WaveMath.DistanceFalloff(travelled: 50f, life: 100f, fadeStart: 0.6f), 1e-5f);
        }

        [Test]
        public void DistanceFalloff_HalfAtEightyPercentOfLife()
        {
            Assert.AreEqual(0.5f, WaveMath.DistanceFalloff(travelled: 80f, life: 100f, fadeStart: 0.6f), 1e-4f);
        }

        [Test]
        public void DistanceFalloff_ZeroAtLifeDistance()
        {
            Assert.AreEqual(0f, WaveMath.DistanceFalloff(travelled: 100f, life: 100f, fadeStart: 0.6f), 1e-5f);
        }

        [Test]
        public void DistanceFalloff_ZeroBeyondLife()
        {
            Assert.AreEqual(0f, WaveMath.DistanceFalloff(travelled: 150f, life: 100f, fadeStart: 0.6f), 1e-5f);
        }

        [Test]
        public void DistanceFalloff_FadeStartZero_IsLinearVisibilityTheWholeTrip()
        {
            // The game's actual configured fadeStart (TuningData.DistanceFadeStart):
            // visibility drops in a straight line with distance travelled,
            // from 1 at the start to 0 exactly at life - no full-brightness
            // plateau at the start of the trip.
            Assert.AreEqual(1f, WaveMath.DistanceFalloff(travelled: 0f, life: 10f, fadeStart: 0f), 1e-5f);
            Assert.AreEqual(0.5f, WaveMath.DistanceFalloff(travelled: 5f, life: 10f, fadeStart: 0f), 1e-5f);
            Assert.AreEqual(0f, WaveMath.DistanceFalloff(travelled: 10f, life: 10f, fadeStart: 0f), 1e-5f);
        }

        [Test]
        public void LifeDistance_IsSpeedTimesSeconds()
        {
            // Life is a time budget (waveSpeed * lifeSeconds), not a
            // room-relative distance - deliberately decoupled from room size.
            Assert.AreEqual(4f, WaveMath.LifeDistance(waveSpeed: 4f, lifeSeconds: 1f), 1e-5f);
            Assert.AreEqual(6f, WaveMath.LifeDistance(waveSpeed: 4f, lifeSeconds: 1.5f), 1e-5f);
        }

        [Test]
        public void CombinedAlpha_SecondRingSecondBounce_EqualsProductOfParts()
        {
            float expected = WaveMath.RingStrength(1) * WaveMath.BounceAttenuation(2)
                           * WaveMath.DistanceFalloff(10f, 100f, 0.6f);
            Assert.AreEqual(expected, WaveMath.CombinedAlpha(ring: 1, bounces: 2, travelled: 10f, life: 100f), 1e-5f);
        }

        [Test]
        public void ReflectedEndDistance_EqualsHitPlusKeptRemainder()
        {
            // d=2, L=5, k=0.6 -> endDistance = 2 + 0.6*(5-2) = 3.8
            Assert.AreEqual(3.8f, WaveMath.ReflectedEndDistance(hitDistance: 2f, lifeDistance: 5f, bounceKeep: 0.6f), 1e-5f);
        }

        [Test]
        public void ReflectedEndDistance_BounceAtTheOrigin_IsKeepTimesLife()
        {
            Assert.AreEqual(3.0f, WaveMath.ReflectedEndDistance(hitDistance: 0f, lifeDistance: 5f, bounceKeep: 0.6f), 1e-5f);
        }

        [Test]
        public void ReflectedEndDistance_BounceAtTheVeryEnd_IsLife()
        {
            Assert.AreEqual(5.0f, WaveMath.ReflectedEndDistance(hitDistance: 5f, lifeDistance: 5f, bounceKeep: 0.6f), 1e-5f);
        }

        [Test]
        public void ReflectedEndDistance_IsMonotoneIncreasingInHitDistance()
        {
            float near = WaveMath.ReflectedEndDistance(1f, 5f, 0.6f);
            float far = WaveMath.ReflectedEndDistance(3f, 5f, 0.6f);
            Assert.Greater(far, near);
        }

        [Test]
        public void EchoReturnBudget_UserWorkedExample_WallAt2Point5m_LeavesOnly1Point5mToReturn()
        {
            // waveSpeed=5, lifeSeconds=1 -> lifeDistance=5; wall 2.5m away:
            // remaining budget at the wall is 2.5m, cut to 60% on touch -> 1.5m.
            Assert.AreEqual(1.5f, WaveMath.EchoReturnBudget(outbound: 2.5f, lifeDistance: 5f, bounceKeep: 0.6f), 1e-5f);
        }

        [Test]
        public void EchoReturnBudget_TouchAtTheOrigin_IsKeepTimesFullLife()
        {
            Assert.AreEqual(3f, WaveMath.EchoReturnBudget(outbound: 0f, lifeDistance: 5f, bounceKeep: 0.6f), 1e-5f);
        }

        [Test]
        public void EchoReturnBudget_TouchAtTheVeryEdgeOfLife_IsZero()
        {
            Assert.AreEqual(0f, WaveMath.EchoReturnBudget(outbound: 5f, lifeDistance: 5f, bounceKeep: 0.6f), 1e-5f);
        }

        [Test]
        public void EchoReturnBudget_NeverNegative_EvenPastLifeDistance()
        {
            Assert.AreEqual(0f, WaveMath.EchoReturnBudget(outbound: 6f, lifeDistance: 5f, bounceKeep: 0.6f), 1e-5f);
        }

        [Test]
        public void ReflectedBudgetAndStrength_DropByTheSameFactor()
        {
            // The doc's own invariant: (endDistance - d)/(L - d) == BounceAttenuation(1, k) == k.
            const float d = 2f, L = 5f, k = 0.6f;
            float endDistance = WaveMath.ReflectedEndDistance(d, L, k);
            float budgetFactor = (endDistance - d) / (L - d);
            Assert.AreEqual(k, budgetFactor, 1e-5f);
            Assert.AreEqual(WaveMath.BounceAttenuation(1, k), budgetFactor, 1e-5f);
        }

        [Test]
        public void BounceAttenuation_UsesTheConfiguredKeep_NotAHardcodedSixtyPercent()
        {
            Assert.AreEqual(0.3f, WaveMath.BounceAttenuation(1, bounceKeep: 0.3f), 1e-5f);
            Assert.AreEqual(0.09f, WaveMath.BounceAttenuation(2, bounceKeep: 0.3f), 1e-5f);
            Assert.AreEqual(1f, WaveMath.BounceAttenuation(0, bounceKeep: 0.3f), 1e-5f);
        }

        [Test]
        public void BounceAttenuation_LegacyOneArgOverload_StillDefaultsToSixtyPercent()
        {
            // Kept for any caller not yet migrated to the configured-keep overload.
            Assert.AreEqual(0.6f, WaveMath.BounceAttenuation(1), 1e-5f);
        }

        [Test]
        public void ReflectedBudget_AtFullReflectivity_EqualsReflectedEndDistance()
        {
            float expected = WaveMath.ReflectedEndDistance(hitDistance: 2f, lifeDistance: 5f, bounceKeep: 0.6f);
            Assert.AreEqual(expected, WaveMath.ReflectedBudget(hitDistance: 2f, life: 5f, bounceKeep: 0.6f, reflectivity: 1f), 1e-5f);
        }

        [Test]
        public void ReflectedBudget_BounceAtTheOrigin_AtZeroReflectivity_IsZero()
        {
            // Hitting right at the origin with a fully absorbing surface
            // leaves no reflected segment at all - 0 is both the hit point
            // and the end of the wave's travel.
            Assert.AreEqual(0f, WaveMath.ReflectedBudget(hitDistance: 0f, life: 5f, bounceKeep: 0.6f, reflectivity: 0f), 1e-5f);
        }

        [Test]
        public void ReflectedBudget_AtZeroReflectivity_EqualsTheHitDistanceItself()
        {
            // A fully absorbing wall stops the wave exactly where it hit -
            // no reflected segment beyond hitDistance.
            Assert.AreEqual(2f, WaveMath.ReflectedBudget(hitDistance: 2f, life: 5f, bounceKeep: 0.6f, reflectivity: 0f), 1e-5f);
        }

        [Test]
        public void ReflectedBudget_IsLinearInReflectivity()
        {
            float atHalf = WaveMath.ReflectedBudget(hitDistance: 2f, life: 5f, bounceKeep: 0.6f, reflectivity: 0.5f);
            float atFull = WaveMath.ReflectedBudget(hitDistance: 2f, life: 5f, bounceKeep: 0.6f, reflectivity: 1f);
            // budget = hitDistance + bounceKeep*reflectivity*(life-hitDistance), so at r=0.5
            // the extra-over-hitDistance portion is exactly half of the r=1 case's extra portion.
            Assert.AreEqual((atFull - 2f) * 0.5f, atHalf - 2f, 1e-5f);
        }

        [Test]
        public void VisualEndDistance_ReturnsTheEffectiveLifeUnchanged_NoRingStackTerm()
        {
            // Step 0: the ring stack now freezes together and fades out
            // together (driven by frontDistance, not each ring's own
            // travelled), so the whole stack is gone exactly at the
            // effective life - no extra "+ ringCount*ringSpacing" tail is
            // needed to cover trailing rings still catching up.
            Assert.AreEqual(15f, WaveMath.VisualEndDistance(visualLifeDistance: 15f), 1e-5f);
        }
    }
}
