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
            public readonly float T0, T1, RevealTime, PrevRevealTime;

            public Entry(float t0, float t1, float revealTime, float prevRevealTime)
            {
                T0 = t0;
                T1 = t1;
                RevealTime = revealTime;
                PrevRevealTime = prevRevealTime;
            }
        }

        private readonly List<Entry>[] _bySegment;

        public RevealLedger(int segmentCount)
        {
            _bySegment = new List<Entry>[segmentCount];
            for (int i = 0; i < segmentCount; i++) _bySegment[i] = new List<Entry>();
        }

        // now defaults to +infinity so a caller that never passes it (the
        // Record_* tests) gets the plain "newest always wins" merge - every
        // candidate trivially qualifies as already-arrived against +inf.
        public void Record(int segmentId, float t0, float t1, float revealTime, float now = float.PositiveInfinity)
        {
            var list = _bySegment[segmentId];
            float lo = t0, hi = t1;
            // newest is the latest scheduled reveal regardless of whether
            // it has arrived - revealTime is always in the future relative
            // to the press that recorded it, so "newest" alone would blink
            // an already-lit stretch dark the instant a new press lands,
            // before its own echo has actually arrived. prevNewest is the
            // *Now(now) query methods' fallback: only candidates that have
            // already arrived (<= now) are eligible for it, so one wall
            // segment chunked into many Record() calls within the *same*
            // press (all of them still in the future) can never bump out an
            // earlier press's already-arrived value while merging.
            float newest = float.NegativeInfinity, prevNewest = float.NegativeInfinity;
            void Fold(float candidate)
            {
                if (candidate > newest) newest = candidate;
                if (candidate <= now && candidate > prevNewest) prevNewest = candidate;
            }

            Fold(revealTime);

            // Fold in (and remove) every existing entry that overlaps or
            // merely touches (within Visibility.Epsilon) the new interval,
            // widening the merged range.
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var e = list[i];
                if (e.T1 + Visibility.Epsilon < lo || e.T0 - Visibility.Epsilon > hi) continue;
                lo = System.MathF.Min(lo, e.T0);
                hi = System.MathF.Max(hi, e.T1);
                Fold(e.RevealTime);
                Fold(e.PrevRevealTime);
                list.RemoveAt(i);
            }

            list.Add(new Entry(lo, hi, newest, prevNewest));
        }

        public int IntervalCount(int segmentId) => _bySegment[segmentId].Count;

        // Raw newest reveal time, regardless of whether it has "arrived"
        // yet - what the Record_* tests exercise directly. Deliberately NOT
        // clamped to "now": the trail mesh is only rebuilt at press time,
        // never per frame, so a future value here is what lets the shader's
        // own per-frame age = EchoTime - tPress fade this stretch in right
        // when its echo actually arrives, with no further rebuild needed.
        // Snapping it to a "now"-resolved value instead would freeze a
        // never-yet-revealed stretch at -infinity until the *next* press
        // forced a rebuild, then have it jump straight to whatever
        // brightness its true (stale) age implied - a visible pop instead
        // of the intended fade.
        public (float t0, float t1, float revealTime) IntervalAt(int segmentId, int i)
        {
            var e = _bySegment[segmentId][i];
            return (e.T0, e.T1, e.RevealTime);
        }

        // The reveal this stretch carried before the latest Record() call,
        // or NegativeInfinity if there wasn't one yet. Render (or query)
        // this alongside IntervalAt's own RevealTime and take the brighter
        // of the two - same BlendOp Max trick the live ring's slots already
        // use - so a stretch that was already lit keeps aging on its own
        // schedule instead of blinking dark the instant a new, not-yet-
        // arrived reveal is recorded over it.
        public float PrevRevealTimeAt(int segmentId, int i) => _bySegment[segmentId][i].PrevRevealTime;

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

        public bool TryGetRevealTimes(int segmentId, float t, out float revealTime, out float prevRevealTime)
        {
            foreach (var e in _bySegment[segmentId])
            {
                if (t >= e.T0 && t <= e.T1)
                {
                    revealTime = e.RevealTime;
                    prevRevealTime = e.PrevRevealTime;
                    return true;
                }
            }
            revealTime = 0f;
            prevRevealTime = 0f;
            return false;
        }

        // Undo the latest reveal over [t0,t1] only: every entry overlapping
        // that range is split at t0/t1, the parts outside it keep their
        // values, and the part inside falls back to PrevRevealTime (the
        // reveal that had already arrived before the latest Record), or is
        // dropped when there was none. EchoScheduler calls this (through
        // SurfaceMemoryGpu.SuppressChunk) when a press's echo turns out not
        // to reach the player after all - findings.txt rule 1: a surface
        // the echo never came back from must not show, not even in the
        // trail. Safe to treat "latest" as "this press": a suppression
        // fires at the chunk's own RevealAt, before its wave has ended, and
        // no second wave can start while one is running (VoiceBlockedUntil).
        // Returns whether anything changed.
        public bool Retract(int segmentId, float t0, float t1)
        {
            var list = _bySegment[segmentId];
            bool changed = false;
            int count = list.Count;
            for (int i = count - 1; i >= 0; i--)
            {
                var e = list[i];
                if (e.T1 <= t0 || e.T0 >= t1) continue;
                list.RemoveAt(i);
                changed = true;
                if (e.T0 < t0) list.Add(new Entry(e.T0, t0, e.RevealTime, e.PrevRevealTime));
                if (e.T1 > t1) list.Add(new Entry(t1, e.T1, e.RevealTime, e.PrevRevealTime));
                if (e.PrevRevealTime > float.NegativeInfinity)
                    list.Add(new Entry(System.MathF.Max(e.T0, t0), System.MathF.Min(e.T1, t1),
                        e.PrevRevealTime, float.NegativeInfinity));
            }
            return changed;
        }

        public void Clear()
        {
            foreach (var list in _bySegment) list.Clear();
        }
    }
}
