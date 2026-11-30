using NUnit.Framework;
using EchoLocation.Core;

namespace EchoLocation.Tests
{
    public class VoiceCooldownTests
    {
        [Test]
        public void FirstPress_Allowed()
        {
            var cd = new VoiceCooldown(0.5f);
            Assert.IsTrue(cd.TryPress(0f));
        }

        [Test]
        public void SecondPressWithinCooldown_Blocked()
        {
            var cd = new VoiceCooldown(0.5f);
            cd.TryPress(0f);
            Assert.IsFalse(cd.TryPress(0.3f));
        }

        [Test]
        public void AtExactlyCooldown_Allowed()
        {
            var cd = new VoiceCooldown(0.5f);
            cd.TryPress(0f);
            Assert.IsTrue(cd.TryPress(0.5f));
        }

        [Test]
        public void AfterCooldown_Allowed()
        {
            var cd = new VoiceCooldown(0.5f);
            cd.TryPress(0f);
            Assert.IsTrue(cd.TryPress(1.0f));
        }

        [Test]
        public void BlockedPress_DoesNotExtendTheCooldown()
        {
            var cd = new VoiceCooldown(0.5f);
            cd.TryPress(0f);
            cd.TryPress(0.3f); // blocked, must not reset the window
            Assert.IsTrue(cd.TryPress(0.5f));
        }
    }
}
