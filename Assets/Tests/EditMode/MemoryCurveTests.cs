using NUnit.Framework;
using EchoLocation.Core;

namespace EchoLocation.Tests
{
    // Rewrite of MemoryTimerTests.cs (D3): MemoryTimer's hold/fade/forgotten
    // contract, ported from a mutable per-point timer to a pure function of
    // age - every one of the original 10 cases survives, re-expressed as a
    // query instead of a Refresh()/Advance() sequence.
    public class MemoryCurveTests
    {
        private const float Hold = 4f;
        private const float Fade = 3f;

        [Test]
        public void AtAgeZero_IsFullBrightness()
        {
            Assert.AreEqual(1f, MemoryCurve.Brightness(0f, Hold, Fade), 1e-5f);
            Assert.AreEqual(MemoryState.Hold, MemoryCurve.State(0f, Hold, Fade));
        }

        [Test]
        public void AtExactlyHoldEnd_IsStillFull()
        {
            Assert.AreEqual(1f, MemoryCurve.Brightness(4.0f, Hold, Fade), 1e-5f);
        }

        [Test]
        public void JustPastHoldEnd_HasBegunFading()
        {
            Assert.Less(MemoryCurve.Brightness(4.0001f, Hold, Fade), 1f);
            Assert.AreEqual(MemoryState.Fade, MemoryCurve.State(4.0001f, Hold, Fade));
        }

        [Test]
        public void MidFade_IsHalf()
        {
            Assert.AreEqual(0.5f, MemoryCurve.Brightness(5.5f, Hold, Fade), 1e-4f);
        }

        [Test]
        public void AtExactlyHoldPlusFade_IsZeroAndForgotten()
        {
            Assert.AreEqual(0f, MemoryCurve.Brightness(7.0f, Hold, Fade), 1e-5f);
            Assert.AreEqual(MemoryState.Forgotten, MemoryCurve.State(7.0f, Hold, Fade));
        }

        [Test]
        public void BeyondTotal_StaysForgotten()
        {
            Assert.AreEqual(MemoryState.Forgotten, MemoryCurve.State(50f, Hold, Fade));
            Assert.AreEqual(0f, MemoryCurve.Brightness(50f, Hold, Fade), 1e-5f);
        }

        [Test]
        public void AgeResetToZero_AfterQueryingDuringFade_IsFullAgain()
        {
            // Stateless equivalent of "Refresh_DuringFade_ResetsToFullHold":
            // a prior query mid-fade leaves no residue - querying at age 0
            // next reads full brightness regardless of what was asked before.
            Assert.Less(MemoryCurve.Brightness(5.5f, Hold, Fade), 1f);
            Assert.AreEqual(1f, MemoryCurve.Brightness(0f, Hold, Fade), 1e-5f);
        }

        [Test]
        public void AgeResetToZero_AfterQueryingPastForgotten_IsFullAgain()
        {
            // Stateless equivalent of "Refresh_AfterForgotten_RevealsAgain".
            Assert.AreEqual(MemoryState.Forgotten, MemoryCurve.State(10f, Hold, Fade));
            Assert.AreEqual(1f, MemoryCurve.Brightness(0f, Hold, Fade), 1e-5f);
            Assert.AreEqual(MemoryState.Hold, MemoryCurve.State(0f, Hold, Fade));
        }

        [Test]
        public void QueryingTheSameAgeTwice_ReturnsTheSameBrightness()
        {
            // Stateless equivalent of "Advance_ZeroDelta_IsIdentity": a pure
            // function of age, so two queries at the same age never drift.
            float first = MemoryCurve.Brightness(2f, Hold, Fade);
            float second = MemoryCurve.Brightness(2f, Hold, Fade);
            Assert.AreEqual(first, second, 1e-6f);
        }

        [Test]
        public void Age_AccumulatedInSevenThousandSmallDoubleSteps_MatchesOneBigStep()
        {
            // The original MemoryTimer accumulated _elapsed in double
            // precisely so thousands of small per-frame deltas would not
            // drift measurably - that accumulation now happens at the call
            // site (whoever computes "age" from a double clock), not inside
            // the curve itself. Reproduce it here to pin the same guarantee.
            double smallSum = 0;
            for (int i = 0; i < 7000; i++) smallSum += 0.001;

            var small = (MemoryCurve.State((float)smallSum, Hold, Fade), MemoryCurve.Brightness((float)smallSum, Hold, Fade));
            var big = (MemoryCurve.State(7.0f, Hold, Fade), MemoryCurve.Brightness(7.0f, Hold, Fade));

            Assert.AreEqual(big.Item1, small.Item1);
            Assert.AreEqual(big.Item2, small.Item2, 1e-3f);
        }
    }
}
