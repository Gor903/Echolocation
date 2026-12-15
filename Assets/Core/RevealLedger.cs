using System.Collections.Generic;

namespace EchoLocation.Core
{
    // Union of revealed sub-intervals per segment, with the newest reveal
    // time per sub-interval. Backs both the residual trail mesh and a
    // StateAt/BrightnessAt point query (Stage 2) - this is the CPU-side
    // "memory" that survives the loss of per-sample indices.
    public sealed class RevealLedger
    {
        private readonly struct Entry
        {
            public readonly float T0, T1, RevealTime;

            public Entry(float t0, float t1, float revealTime)
            {
                T0 = t0;
                T1 = t1;
                RevealTime = revealTime;
            }
        }

        private readonly List<Entry>[] _bySegment;

        public RevealLedger(int segmentCount)
        {
            _bySegment = new List<Entry>[segmentCount];
            for (int i = 0; i < segmentCount; i++) _bySegment[i] = new List<Entry>();
        }

        public void Record(int segmentId, float t0, float t1, float revealTime)
        {
            var list = _bySegment[segmentId];
            float lo = t0, hi = t1, newest = revealTime;

            // Fold in (and remove) every existing entry that overlaps or
            // merely touches (within Visibility.Epsilon) the new interval,
            // widening the merged range and keeping the newer reveal time.
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var e = list[i];
                if (e.T1 + Visibility.Epsilon < lo || e.T0 - Visibility.Epsilon > hi) continue;
                lo = System.MathF.Min(lo, e.T0);
                hi = System.MathF.Max(hi, e.T1);
                newest = System.MathF.Max(newest, e.RevealTime);
                list.RemoveAt(i);
            }

            list.Add(new Entry(lo, hi, newest));
        }

        public int IntervalCount(int segmentId) => _bySegment[segmentId].Count;

        public (float t0, float t1, float revealTime) IntervalAt(int segmentId, int i)
        {
            var e = _bySegment[segmentId][i];
            return (e.T0, e.T1, e.RevealTime);
        }

        public bool TryGetRevealTime(int segmentId, float t, out float revealTime)
        {
            foreach (var e in _bySegment[segmentId])
            {
                if (t >= e.T0 && t <= e.T1)
                {
                    revealTime = e.RevealTime;
                    return true;
                }
            }
            revealTime = 0f;
            return false;
        }

        public void Clear()
        {
            foreach (var list in _bySegment) list.Clear();
        }
    }
}
