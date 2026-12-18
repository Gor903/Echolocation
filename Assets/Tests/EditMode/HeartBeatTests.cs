using NUnit.Framework;
using EchoLocation.Core;

namespace EchoLocation.Tests
{
    public class HeartBeatTests
    {
        [Test]
        public void StrongBeat_ThenSofterBeat_ThenRest()
        {
            float lub = HeartBeat.Light(0f);
            float dub = HeartBeat.Light(HeartBeat.SecondBeatDelay);
            float rest = HeartBeat.Light(0.7f);
            Assert.AreEqual(1f, lub, 0.01f);
            Assert.AreEqual(HeartBeat.SecondBeatStrength, dub, 0.05f);
            Assert.Less(rest, 0.05f);
            Assert.Less(HeartBeat.Light(0.11f), dub, "a dip between the two beats");
        }

        [Test]
        public void RepeatsEveryPeriod()
        {
            for (float t = 0f; t < 2f; t += 0.13f)
                Assert.AreEqual(HeartBeat.Light(t), HeartBeat.Light(t + HeartBeat.Period), 1e-3f, $"t = {t}");
        }
    }
}
