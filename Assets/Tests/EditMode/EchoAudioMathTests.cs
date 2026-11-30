using NUnit.Framework;
using EchoLocation.Core;

namespace EchoLocation.Tests
{
    public class EchoAudioMathTests
    {
        [Test]
        public void Cutoff_AtZeroDistanceNoBounce_IsFullBandwidth()
        {
            Assert.AreEqual(18000f, EchoAudioMath.CutoffHz(distance: 0f, life: 36f, bounces: 0), 1f);
        }

        [Test]
        public void Cutoff_FallsWithDistance()
        {
            float near = EchoAudioMath.CutoffHz(5f, 36f, 0);
            float far = EchoAudioMath.CutoffHz(30f, 36f, 0);
            Assert.Greater(near, far);
        }

        [Test]
        public void Cutoff_FallsWithBounces()
        {
            float b0 = EchoAudioMath.CutoffHz(10f, 36f, 0);
            float b2 = EchoAudioMath.CutoffHz(10f, 36f, 2);
            Assert.Greater(b0, b2);
        }

        [Test]
        public void Cutoff_ClampedAtFloor()
        {
            float cutoff = EchoAudioMath.CutoffHz(1000f, 36f, 5);
            Assert.GreaterOrEqual(cutoff, 700f);
        }

        [Test]
        public void Volume_SecondBounce_IsThirtySixPercentOfDirect()
        {
            float direct = EchoAudioMath.Volume(baseVolume: 1f, bounces: 0, travelled: 10f, life: 100f, reflectivity: 1f);
            float twice = EchoAudioMath.Volume(baseVolume: 1f, bounces: 2, travelled: 10f, life: 100f, reflectivity: 1f);
            Assert.AreEqual(0.36f, twice / direct, 1e-4f);
        }
    }
}
