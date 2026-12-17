using NUnit.Framework;
using EchoLocation.Core;

namespace EchoLocation.Tests
{
    public class StarPulseTests
    {
        [Test]
        public void Brightness_StaysWithinZeroToOne()
        {
            for (int i = 0; i < 2000; i++)
            {
                float b = StarPulse.Brightness(i * 0.013f, 1.8f);
                Assert.That(b, Is.InRange(0f, 1f));
            }
        }

        [Test]
        public void Brightness_ActuallyPulses()
        {
            float min = 1f, max = 0f;
            for (int i = 0; i < 2000; i++)
            {
                float b = StarPulse.Brightness(i * 0.01f, 1.8f);
                if (b < min) min = b;
                if (b > max) max = b;
            }
            Assert.That(max - min, Is.GreaterThan(0.7f));
        }

        [Test]
        public void Brightness_IsContinuous_NoVisibleJumps()
        {
            float dt = 1f / 60f;
            float prev = StarPulse.Brightness(0f, 1.8f);
            for (int i = 1; i < 600; i++)
            {
                float b = StarPulse.Brightness(i * dt, 1.8f);
                Assert.That(System.MathF.Abs(b - prev), Is.LessThan(0.1f));
                prev = b;
            }
        }

        [Test]
        public void Brightness_NonPositivePeriod_IsSteadyFull()
        {
            Assert.That(StarPulse.Brightness(3f, 0f), Is.EqualTo(1f));
        }
    }
}
