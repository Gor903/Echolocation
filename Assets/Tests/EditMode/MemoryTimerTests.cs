using NUnit.Framework;
using EchoLocation.Core;

namespace EchoLocation.Tests
{
    public class MemoryTimerTests
    {
        private static MemoryTimer Fresh() => new MemoryTimer(holdSeconds: 4f, fadeSeconds: 3f);

        [Test]
        public void NewPoint_IsFullBrightness()
        {
            var t = Fresh();
            t.Refresh();
            Assert.AreEqual(1f, t.Brightness, 1e-5f);
            Assert.AreEqual(MemoryState.Hold, t.State);
        }

        [Test]
        public void AtExactlyHoldEnd_IsStillFull()
        {
            var t = Fresh();
            t.Refresh();
            t.Advance(4.0f);
            Assert.AreEqual(1f, t.Brightness, 1e-5f);
        }

        [Test]
        public void JustPastHoldEnd_HasBegunFading()
        {
            var t = Fresh();
            t.Refresh();
            t.Advance(4.0001f);
            Assert.Less(t.Brightness, 1f);
            Assert.AreEqual(MemoryState.Fade, t.State);
        }

        [Test]
        public void MidFade_IsHalf()
        {
            var t = Fresh();
            t.Refresh();
            t.Advance(5.5f);
            Assert.AreEqual(0.5f, t.Brightness, 1e-4f);
        }

        [Test]
        public void AtExactlyHoldPlusFade_IsZeroAndForgotten()
        {
            var t = Fresh();
            t.Refresh();
            t.Advance(7.0f);
            Assert.AreEqual(0f, t.Brightness, 1e-5f);
            Assert.AreEqual(MemoryState.Forgotten, t.State);
        }

        [Test]
        public void BeyondTotal_StaysForgotten()
        {
            var t = Fresh();
            t.Refresh();
            t.Advance(50f);
            Assert.AreEqual(MemoryState.Forgotten, t.State);
            Assert.AreEqual(0f, t.Brightness, 1e-5f);
        }

        [Test]
        public void Refresh_DuringFade_ResetsToFullHold()
        {
            var t = Fresh();
            t.Refresh();
            t.Advance(5.5f);
            t.Refresh();
            t.Advance(3.9f);
            Assert.AreEqual(1f, t.Brightness, 1e-5f);
        }

        [Test]
        public void Refresh_AfterForgotten_RevealsAgain()
        {
            var t = Fresh();
            t.Refresh();
            t.Advance(10f);
            t.Refresh();
            Assert.AreEqual(1f, t.Brightness, 1e-5f);
            Assert.AreEqual(MemoryState.Hold, t.State);
        }

        [Test]
        public void Advance_ZeroDelta_IsIdentity()
        {
            var t = Fresh();
            t.Refresh();
            t.Advance(2f);
            float before = t.Brightness;
            t.Advance(0f);
            Assert.AreEqual(before, t.Brightness, 1e-6f);
        }

        [Test]
        public void Advance_InSevenThousandSmallSteps_MatchesOneBigStep()
        {
            var small = Fresh();
            small.Refresh();
            for (int i = 0; i < 7000; i++)
            {
                small.Advance(0.001f);
            }

            var big = Fresh();
            big.Refresh();
            big.Advance(7.0f);

            Assert.AreEqual(big.State, small.State);
            Assert.AreEqual(big.Brightness, small.Brightness, 1e-3f);
        }
    }
}
