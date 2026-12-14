using NUnit.Framework;
using EchoLocation.Core;

namespace EchoLocation.Tests
{
    public class GradientFalloffTests
    {
        [Test]
        public void Alpha_AtWallEdge_IsFullStrength()
        {
            Assert.AreEqual(1f, GradientFalloff.Alpha(0f, 4.5f), 1e-5f);
        }

        [Test]
        public void Alpha_IsMonotonicallyDecreasing()
        {
            float a0 = GradientFalloff.Alpha(0f, 4.5f);
            float aMid = GradientFalloff.Alpha(0.5f, 4.5f);
            float a1 = GradientFalloff.Alpha(1f, 4.5f);

            Assert.Greater(a0, aMid);
            Assert.Greater(aMid, a1);
        }

        [Test]
        public void Alpha_IsNotLinear()
        {
            // A linear ramp would put the midpoint at 0.5; exponential decay
            // drops faster near the source, so the midpoint sits well below it.
            float aMid = GradientFalloff.Alpha(0.5f, 4.5f);
            Assert.Less(aMid, 0.3f);
        }

        [Test]
        public void Alpha_NeverGoesNegative_EvenPastT1()
        {
            Assert.GreaterOrEqual(GradientFalloff.Alpha(1.5f, 4.5f), 0f);
        }
    }
}
