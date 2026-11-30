using NUnit.Framework;
using EchoLocation.Core;

namespace EchoLocation.Tests
{
    public class TuningDataTests
    {
        [Test]
        public void Defaults_MatchTheDesignDocTable()
        {
            var t = TuningData.Default;
            Assert.AreEqual(4f, t.WaveSpeed);
            Assert.AreEqual(1500, t.RayCount);
            Assert.AreEqual(4, t.RingCount);
            Assert.AreEqual(1f, t.RingStrengths[0]);
            Assert.AreEqual(0.6f, t.RingStrengths[1]);
            Assert.AreEqual(0.35f, t.RingStrengths[2]);
            Assert.AreEqual(0.18f, t.RingStrengths[3]);
            Assert.AreEqual(7f, t.RingSpacingPx);
            Assert.AreEqual(1.5f, t.LineWidthPx);
            Assert.AreEqual(1.5f, t.LifeDistanceFactor);
            Assert.AreEqual(0.6f, t.BounceKeep);
            Assert.AreEqual(2, t.MaxDrawnBounces);
            Assert.AreEqual(4f, t.HoldSeconds);
            Assert.AreEqual(3f, t.FadeSeconds);
            Assert.AreEqual(0.5f, t.VoiceCooldown);
            Assert.AreEqual(5, t.ObjectCountMin);
            Assert.AreEqual(8, t.ObjectCountMax);
        }
    }
}
