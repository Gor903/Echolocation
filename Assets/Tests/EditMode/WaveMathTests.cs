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
        public void IsDrawn_ThirdBounce_IsFalse()
        {
            Assert.IsFalse(WaveMath.IsDrawn(bounces: 3, travelled: 1f, life: 100f));
            Assert.IsTrue(WaveMath.IsDrawn(bounces: 2, travelled: 1f, life: 100f));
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
        public void LifeDistance_IsOnePointFiveTimesRoomWidth()
        {
            Assert.AreEqual(36f, WaveMath.LifeDistance(roomWidth: 24f), 1e-5f);
        }

        [Test]
        public void CombinedAlpha_SecondRingSecondBounce_EqualsProductOfParts()
        {
            float expected = WaveMath.RingStrength(1) * WaveMath.BounceAttenuation(2)
                           * WaveMath.DistanceFalloff(10f, 100f, 0.6f);
            Assert.AreEqual(expected, WaveMath.CombinedAlpha(ring: 1, bounces: 2, travelled: 10f, life: 100f), 1e-5f);
        }

        [Test]
        public void DiffractionAttenuation_IsMonotonicDecreasing()
        {
            Assert.Greater(WaveMath.DiffractionAttenuation(0f), WaveMath.DiffractionAttenuation(0.5f));
            Assert.Greater(WaveMath.DiffractionAttenuation(0.5f), WaveMath.DiffractionAttenuation(1f));
        }
    }
}
