using NUnit.Framework;
using EchoLocation.Core;

namespace EchoLocation.Tests
{
    public class GameClockTests
    {
        [Test]
        public void Tick_AccumulatesMonotonically()
        {
            var c = new GameClock();
            c.Tick(1f);
            c.Tick(2f);
            Assert.AreEqual(3f, c.Now, 1e-5f);
        }

        [Test]
        public void Tick_Exact_IsExact()
        {
            var c = new GameClock();
            c.Tick(0.25f);
            c.Tick(0.25f);
            Assert.AreEqual(0.5f, c.Now, 1e-5f);
        }
    }
}
