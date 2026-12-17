using NUnit.Framework;
using EchoLocation.Core;

namespace EchoLocation.Tests
{
    public class RevealLedgerTests
    {
        [Test]
        public void Record_DisjointIntervals_StaysSeparate()
        {
            var ledger = new RevealLedger(segmentCount: 1);
            ledger.Record(0, 0.1f, 0.2f, revealTime: 1f);
            ledger.Record(0, 0.5f, 0.6f, revealTime: 2f);

            Assert.AreEqual(2, ledger.IntervalCount(0));
        }

        [Test]
        public void Record_OverlappingIntervals_MergesAndKeepsTheNewerRevealTime()
        {
            var ledger = new RevealLedger(segmentCount: 1);
            ledger.Record(0, 0.1f, 0.4f, revealTime: 1f);
            ledger.Record(0, 0.3f, 0.6f, revealTime: 5f);

            Assert.AreEqual(1, ledger.IntervalCount(0));
            var (t0, t1, revealTime) = ledger.IntervalAt(0, 0);
            Assert.AreEqual(0.1f, t0, 1e-5f);
            Assert.AreEqual(0.6f, t1, 1e-5f);
            Assert.AreEqual(5f, revealTime, 1e-5f);
        }

        [Test]
        public void Record_TouchingWithinEpsilon_Merges()
        {
            var ledger = new RevealLedger(segmentCount: 1);
            ledger.Record(0, 0.1f, 0.3f, revealTime: 1f);
            ledger.Record(0, 0.3f + Visibility.Epsilon * 0.5f, 0.5f, revealTime: 2f);

            Assert.AreEqual(1, ledger.IntervalCount(0));
            var (t0, t1, revealTime) = ledger.IntervalAt(0, 0);
            Assert.AreEqual(0.1f, t0, 1e-5f);
            Assert.AreEqual(0.5f, t1, 1e-5f);
            Assert.AreEqual(2f, revealTime, 1e-5f);
        }

        [Test]
        public void TryGetRevealTime_InsideAGap_ReturnsFalse()
        {
            var ledger = new RevealLedger(segmentCount: 1);
            ledger.Record(0, 0.1f, 0.2f, revealTime: 1f);
            ledger.Record(0, 0.5f, 0.6f, revealTime: 2f);

            Assert.IsFalse(ledger.TryGetRevealTime(0, 0.35f, out _));
            Assert.IsTrue(ledger.TryGetRevealTime(0, 0.15f, out float revealTime));
            Assert.AreEqual(1f, revealTime, 1e-5f);
        }

        [Test]
        public void Clear_RemovesEveryRecordedInterval()
        {
            var ledger = new RevealLedger(segmentCount: 1);
            ledger.Record(0, 0.1f, 0.2f, revealTime: 1f);
            ledger.Clear();

            Assert.AreEqual(0, ledger.IntervalCount(0));
        }
            [Test]
        public void Retract_WithNoEarlierReveal_DropsTheRange_AndKeepsBothSides()
        {
            var ledger = new RevealLedger(segmentCount: 1);
            ledger.Record(0, 0.1f, 0.9f, revealTime: 2f, now: 1f); // pressed at 1, echo due at 2

            Assert.IsTrue(ledger.Retract(0, 0.4f, 0.6f));

            Assert.IsFalse(ledger.TryGetRevealTime(0, 0.5f, out _), "the retracted middle must be gone");
            Assert.IsTrue(ledger.TryGetRevealTime(0, 0.2f, out float left));
            Assert.IsTrue(ledger.TryGetRevealTime(0, 0.8f, out float right));
            Assert.AreEqual(2f, left, 1e-5f);
            Assert.AreEqual(2f, right, 1e-5f);
            Assert.AreEqual(2, ledger.IntervalCount(0));
        }

        [Test]
        public void Retract_FallsBackToTheRevealThatHadAlreadyArrived()
        {
            var ledger = new RevealLedger(segmentCount: 1);
            ledger.Record(0, 0.0f, 1.0f, revealTime: 1f);           // an earlier press, arrived at t=1
            ledger.Record(0, 0.0f, 1.0f, revealTime: 12f, now: 10f); // this press, not arrived yet

            Assert.IsTrue(ledger.Retract(0, 0.0f, 1.0f));

            Assert.IsTrue(ledger.TryGetRevealTimes(0, 0.5f, out float revealTime, out float prev));
            Assert.AreEqual(1f, revealTime, 1e-5f, "the earlier, genuine reveal must survive the retraction");
            Assert.AreEqual(float.NegativeInfinity, prev);
        }

        [Test]
        public void Retract_OutsideEveryInterval_ChangesNothing()
        {
            var ledger = new RevealLedger(segmentCount: 1);
            ledger.Record(0, 0.1f, 0.3f, revealTime: 1f);

            Assert.IsFalse(ledger.Retract(0, 0.5f, 0.7f));
            Assert.AreEqual(1, ledger.IntervalCount(0));
        }
    }
}
