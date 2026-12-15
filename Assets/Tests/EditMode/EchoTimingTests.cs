using NUnit.Framework;
using EchoLocation.Core;

namespace EchoLocation.Tests
{
    public class EchoTimingTests
    {
        [Test]
        public void ReturnTime_DirectHit_IsTwiceDistanceOverSpeed()
        {
            Assert.AreEqual(5.0f, EchoTiming.ReturnTime(distance: 10f, speed: 4f), 1e-5f);
        }

        [Test]
        public void ReturnTime_BouncedPath_IsOutboundPlusStraightReturnOverSpeed()
        {
            float t = EchoTiming.ReturnTime(outbound: 12f, straightReturn: 8f, speed: 4f);
            Assert.AreEqual(5.0f, t, 1e-5f);
        }

        [Test]
        public void ReturnTime_IsStrictlyMonotonicInDistance()
        {
            float a = EchoTiming.ReturnTime(distance: 5f, speed: 4f);
            float b = EchoTiming.ReturnTime(distance: 10f, speed: 4f);
            Assert.Greater(b, a);
        }

        [Test]
        public void ReturnTime_NonPositiveSpeed_Throws()
        {
            Assert.Throws<System.ArgumentException>(() => EchoTiming.ReturnTime(distance: 10f, speed: 0f));
        }
    }
}
