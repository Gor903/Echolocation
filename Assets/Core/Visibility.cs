using System;
using System.Collections.Generic;

namespace EchoLocation.Core
{
    // One continuous visible stretch of one segment, seen from Visibility's
    // origin - T0/T1 walk Segment.A -> Segment.B, so a pillar in front of a
    // wall yields two disjoint intervals on that one wall segment.
    public readonly struct VisibleInterval
    {
        public readonly int SegmentId;
        public readonly float T0, T1;
        public readonly float D0, D1;

        public VisibleInterval(int segmentId, float t0, float t1, float d0, float d1)
        {
            SegmentId = segmentId;
            T0 = t0;
            T1 = t1;
            D0 = d0;
            D1 = d1;
        }
    }

    // A triangle fan rooted at Origin, one vertex per angular sweep event -
    // the simple (non-self-intersecting) polygon of everything the origin
    // can see in a straight line.
    public readonly struct VisibilityPolygon
    {
        public readonly Vec2 Origin;
        public readonly Vec2[] Vertices;
        public readonly float[] Angles;

        public VisibilityPolygon(Vec2 origin, Vec2[] vertices, float[] angles)
        {
            Origin = origin;
            Vertices = vertices;
            Angles = angles;
        }
    }

    // Angular-sweep visibility polygon (Red Blob Games' "2D visibility"
    // algorithm): for every segment endpoint direction, cast a ray and keep
    // the closest intersection. Each segment's own angular span is
    // precomputed once so a sweep event only pays for a ray/segment test
    // against segments that could possibly be hit from that direction,
    // instead of every segment in the room.
    public static class Visibility
    {
        public const float Epsilon = 1e-4f;
        private const float AngleEpsilon = 1e-3f;
        private const float AngleSlack = 1e-6f; // must stay well below AngleEpsilon or a perturbed "just past the corner" event ties back into the span it was meant to leave

        private const int ExtraChecks = 2;
        public static int LastSegmentTestCount { get; private set; }

        public static VisibilityPolygon Compute(Vec2 origin, RoomSegments segments, float maxRadius, List<VisibleInterval> intervals)
        {
            intervals.Clear();
            LastSegmentTestCount = 0;

            var o = Unstick(origin, segments);
            var all = segments.All;
            int n = all.Count;

            if (n == 0)
            {
                return new VisibilityPolygon(o, Array.Empty<Vec2>(), Array.Empty<float>());
            }

            // Sorting the sweep by raw atan2 angle puts its seam at a fixed
            // world direction (+/-pi) - if some segment's own short arc
            // straddles that exact direction, its mid-span never gets an
            // event and the sweep silently drops it (verified: a room's
            // wall directly "west" of the origin). Unwrapping forward-only
            // (never the nearest branch) from a seam planted in the middle
            // of segment 0's own span fixes that for every OTHER segment;
            // segment 0 itself can still end up split across the array's
            // two ends, so that one case is re-merged below, after the
            // sweep, instead of chased away by a cleverer seam (verified:
            // seeding the seam at a shared vertex instead just moves the
            // same ambiguity onto whichever segment starts or ends there).
            float seam = Angle(all[0].PointAt(0.5f) - o);
            float Unwrap(float raw) => seam + NormalizeUpward(raw - seam);

            var spanLo = new float[n];
            var spanWidth = new float[n];
            var lowEndT = new float[n];   // T (0 or 1) at the spanLo end of each segment's own span
            var highEndT = new float[n];  // T (0 or 1) at the spanLo+spanWidth end
            var angleA = new float[n];
            var angleB = new float[n];
            for (int i = 0; i < n; i++)
            {
                var seg = all[i];
                angleA[i] = Unwrap(Angle(seg.A - o));
                angleB[i] = Unwrap(Angle(seg.B - o));
                float diff = NormalizeAngle(angleB[i] - angleA[i]);
                if (diff >= 0f)
                {
                    spanLo[i] = angleA[i];
                    spanWidth[i] = diff;
                    lowEndT[i] = 0f;
                    highEndT[i] = 1f;
                }
                else
                {
                    spanLo[i] = angleB[i];
                    spanWidth[i] = -diff;
                    lowEndT[i] = 1f;
                    highEndT[i] = 0f;
                }
            }

            // Each sweep event carries both its (possibly +/-AngleEpsilon
            // perturbed) sort key and the exact, unperturbed angle it was
            // generated from - the perturbed key disambiguates which
            // segment wins a shared vertex, but a run boundary is only ever
            // resolved against the exact angle (see ResolveBoundary below),
            // never against the perturbed one.
            var eventTheta = new List<float>(n * 6);
            var eventExact = new List<float>(n * 6);
            for (int i = 0; i < n; i++)
            {
                if (all[i].Length < Epsilon) continue; // a coincident-vertex (zero-length) segment contributes no events
                AddEvent(eventTheta, eventExact, angleA[i]);
                AddEvent(eventTheta, eventExact, angleB[i]);
            }
            SortEventsByTheta(eventTheta, eventExact);

            int eventCount = eventTheta.Count;
            if (eventCount == 0)
            {
                // n > 0 but every segment was shorter than Epsilon (all
                // skipped above) - nothing to sweep.
                return new VisibilityPolygon(o, Array.Empty<Vec2>(), Array.Empty<float>());
            }
            var hitPoints = new Vec2[eventCount];
            var hitSegment = new int[eventCount];

            // Red Blob Games sweep: instead of re-testing every segment at
            // every event (O(n) per event, O(n^2) total), keep an "active
            // set" of only the segments currently crossing the sweep ray,
            // ordered by distance from Origin. Segments in this sweep never
            // cross each other (walls of a simple polygon plus disjoint
            // object silhouettes), so once two active segments' relative
            // order is established it holds for as long as both stay
            // active - the nearest one can be read off the front of the set
            // in O(1), and the set kept ordered with O(log n) insert/remove
            // instead of an O(n) rescan at every event.
            var comparer = new ActiveSetComparer(all, o, spanLo, spanWidth);
            var active = new List<int>(); // sorted nearest-first; stays small (only the segments currently crossing the ray), so array insert/remove is cheap despite being O(k)

            // The seam sits inside segment 0's own span on purpose (see the
            // comment on Unwrap above), so spanLo[i]+spanWidth[i] can run
            // past the raw range's own upper edge (seam + 2*pi) for
            // whichever segment that turns out to be - its one true span is
            // then really two raw pieces: one reaching the range's end, one
            // resuming at the range's start. A plain single insert/remove
            // pair would only ever cover the first piece and silently drop
            // the segment for the rest of the sweep.
            // Two segments that share a vertex (two edges of the same
            // object, or two walls meeting at a room corner) are tied in
            // distance exactly at that shared point - comparing them right
            // at a span boundary can bake in an arbitrary winner that then
            // stays wrong for the rest of their overlap. Each transition
            // therefore also carries a QueryTheta nudged into its own
            // piece's interior (by AngleEpsilon, or half the piece's width
            // if it is narrower), so Add/Remove's internal comparisons
            // happen safely past any such tie, not at it.
            float wrapBound = seam + 2f * MathF.PI;
            var transitions = new List<Transition>(n * 2);
            for (int i = 0; i < n; i++)
            {
                if (all[i].Length < Epsilon) continue; // never got an event, never enters the active set either
                float lo = spanLo[i];
                float hi = spanLo[i] + spanWidth[i];
                if (hi <= wrapBound)
                {
                    float nudge = MathF.Min(AngleEpsilon, spanWidth[i] * 0.5f);
                    transitions.Add(new Transition(lo - AngleSlack, +1, i, lo + nudge));
                    transitions.Add(new Transition(hi + AngleSlack, -1, i, hi - nudge));
                }
                else
                {
                    // Split across the seam (see Unwrap above): one piece
                    // reaching the sweep's own raw upper edge (never
                    // removed - no probe ever reaches past it), one
                    // resuming at the sweep's own raw lower edge.
                    float width1 = wrapBound - lo;
                    float width2 = hi - wrapBound;
                    float nudge1 = MathF.Min(AngleEpsilon, width1 * 0.5f);
                    float nudge2 = MathF.Min(AngleEpsilon, width2 * 0.5f);
                    float wrappedHi = hi - 2f * MathF.PI;
                    transitions.Add(new Transition(lo - AngleSlack, +1, i, lo + nudge1));
                    // The second piece resumes right at the sweep's own raw
                    // start - but a probe can legitimately land just BEFORE
                    // that nominal start too (a vertex within AngleEpsilon of
                    // the seam itself produces a probe at vertex-AngleEpsilon,
                    // which undershoots seam - AngleSlack). This piece is
                    // genuinely active for the sweep's entire opening
                    // stretch regardless, so schedule its insert
                    // unconditionally rather than at a threshold that a
                    // probe could land just outside of.
                    transitions.Add(new Transition(float.NegativeInfinity, +1, i, seam + nudge2));
                    transitions.Add(new Transition(wrappedHi + AngleSlack, -1, i, wrappedHi - nudge2));
                }
            }
            transitions.Sort((x, y) => x.Angle.CompareTo(y.Angle));

            int ti = 0;
            for (int e = 0; e < eventCount; e++)
            {
                float theta = eventTheta[e];

                // Apply every span boundary crossed since the last event,
                // each at its own QueryTheta (see above) - that is the
                // angle at which this transition's own segment, and every
                // other still-active segment, is guaranteed to still
                // genuinely intersect the sweep ray with a well-separated
                // (non-tied) distance, keeping the active set's order
                // well-defined for the comparisons Add/Remove perform
                // internally.
                while (ti < transitions.Count && transitions[ti].Angle <= theta)
                {
                    var transition = transitions[ti];
                    comparer.Theta = transition.QueryTheta;
                    if (transition.Delta > 0)
                    {
                        int lo2 = 0, hi2 = active.Count;
                        while (lo2 < hi2)
                        {
                            int mid = (lo2 + hi2) / 2;
                            if (comparer.Compare(active[mid], transition.Seg) <= 0) lo2 = mid + 1; else hi2 = mid;
                        }
                        active.Insert(lo2, transition.Seg);
                    }
                    else
                    {
                        active.Remove(transition.Seg);
                    }
                    ti++;
                }

                var dir = Vec2.FromAngle(theta);
                int bestSeg = -1;
                float bestDist = maxRadius;
                Vec2 bestPoint = o + dir * maxRadius;

                int extra = -1;
                foreach (int segId in active)
                {
                    if (RayHit(o, dir, all[segId], out float dist, out _))
                    {
                        if (dist < bestDist)
                        {
                            bestDist = dist;
                            bestSeg = segId;
                            bestPoint = o + dir * dist;
                        }
                        if (extra < 0) extra = ExtraChecks;
                    }
                    if (extra >= 0 && extra-- == 0) break;
                    // else: this segment's own span just barely excludes this exact probe - try the next nearest
                }

                hitPoints[e] = bestPoint;
                hitSegment[e] = bestSeg;
            }

            // Walk the hits in sweep order, collecting one RAW (segmentId,
            // startEventIdx, endEventIdx) run per contiguous stretch of the
            // same closest segment - a pillar (or any other occluder) in
            // front of a wall naturally produces two separate runs for that
            // one wall segment, not one. Boundaries are resolved into T
            // values only after the wraparound stitch below: the seam sits
            // inside segment 0's own span on purpose, so its one real run
            // can land split into two pieces at the array's two ends, and
            // the stitch needs the raw event indices, not pre-resolved Ts,
            // to know which outside events border the combined run.
            var rawRuns = new List<(int seg, int startIdx, int endIdx)>();
            int runStart = hitSegment[0] >= 0 ? 0 : -1;
            for (int e = 1; e <= eventCount; e++)
            {
                int cur = e < eventCount ? hitSegment[e] : int.MinValue;
                int runningSeg = runStart >= 0 ? hitSegment[runStart] : int.MinValue;
                if (cur == runningSeg) continue;

                if (runStart >= 0)
                {
                    rawRuns.Add((hitSegment[runStart], runStart, e - 1));
                }
                runStart = cur >= 0 ? e : -1;
            }

            if (rawRuns.Count >= 2 && rawRuns[0].seg == rawRuns[rawRuns.Count - 1].seg)
            {
                var first = rawRuns[0];
                var last = rawRuns[rawRuns.Count - 1];
                rawRuns.RemoveAt(rawRuns.Count - 1);
                rawRuns[0] = (first.seg, last.startIdx, first.endIdx);
            }

            // A run boundary at the probed (perturbed) angle is only ever a
            // stand-in for the true transition angle - re-resolving against
            // the exact angle avoids both grazing-incidence truncation
            // (D5/F1) and the T precision loss a +/-AngleEpsilon offset
            // would otherwise bake into a short segment's reported range.
            float ResolveBoundary(int segId, int boundaryIdx, int outsideIdx, bool lowSide)
            {
                float outsideAngle = eventExact[outsideIdx];
                if (!AngleInSpan(outsideAngle, spanLo[segId], spanWidth[segId]))
                {
                    // The run ends because segId's own angular span ends here,
                    // not because something else occludes it here.
                    return lowSide ? lowEndT[segId] : highEndT[segId];
                }

                // A genuine occluder transition - re-cast at the exact,
                // unperturbed boundary angle rather than trusting whatever
                // the perturbed probe ray happened to hit. Cast at
                // outsideAngle (the occluder's own transition, just
                // confirmed above to genuinely fall within segId's span),
                // not eventExact[boundaryIdx] - when another segment's own
                // perturbed sub-event happens to land within AngleEpsilon of
                // this one (ordinary scene coincidence, not a shared
                // vertex), boundaryIdx's slot in eventExact can silently
                // belong to that OTHER segment instead, aiming the recast at
                // an angle outside segId's own geometry entirely, which then
                // misses and falls through to the wrong lowEndT/highEndT
                // (verified: a corridor wall two doors down from the one
                // that actually occludes it, 0.0007 rad away, reported as a
                // bogus full-length interval).
                var seg = all[segId];
                var dir = Vec2.FromAngle(outsideAngle);
                if (RayHit(o, dir, seg, out _, out float t))
                {
                    return t;
                }
                return lowSide ? lowEndT[segId] : highEndT[segId];
            }

            var claimed = new bool[n];
            foreach (var run in rawRuns)
            {
                // A run that never advances past its own starting probe
                // angle (startIdx and endIdx land at the exact same theta,
                // and the run does not wrap around the seam) is an artifact
                // of an exact tie at a shared vertex - two segments'
                // boundaries coincide there, and scanning the active set in
                // whatever order it happens to hold arbitrarily handed this
                // one segment that single coincident event, not a genuine
                // angular stretch where it was ever truly the nearest thing.
                // Resolving its boundaries would read BOTH neighbours as "my
                // own span ending here" (true on both sides for a run this
                // degenerate) and manufacture a bogus full-length interval
                // out of a single tied point (verified: a corridor wall and
                // its own adjoining door jamb tied at the corner they
                // share) - so it is skipped before ever reaching
                // ResolveBoundary. A wraparound-stitched run (startIdx >
                // endIdx after the merge above) is exempt: segment 0's own
                // span is deliberately split across the array's two ends
                // (see the comment on Unwrap), and its closing piece can
                // legitimately be just as narrow without being a tie
                // artifact.
                if (run.startIdx <= run.endIdx && eventTheta[run.endIdx] - eventTheta[run.startIdx] <= AngleSlack)
                {
                    continue;
                }

                claimed[run.seg] = true;
                int outsideBefore = (run.startIdx - 1 + eventCount) % eventCount;
                int outsideAfter = (run.endIdx + 1) % eventCount;
                float t0 = ResolveBoundary(run.seg, run.startIdx, outsideBefore, lowSide: true);
                float t1 = ResolveBoundary(run.seg, run.endIdx, outsideAfter, lowSide: false);
                EmitInterval(intervals, o, all[run.seg], t0, t1);
            }

            // A segment whose entire angular span is narrower than the
            // sweep's own probe offset can lose every one of its own
            // boundary events to a neighbour sharing its exact vertex (a
            // floating-point tie at that shared point, not a real
            // occlusion) and never win a single event - the run loop above
            // then has nothing to report for it at all. Catch those here by
            // testing the segment directly instead of via the angular sweep.
            // Restricted to that actual narrow-span case (spanWidth[i] <
            // AngleEpsilon): a correctly-ordered active-set sweep already
            // resolves every WIDE-span unclaimed segment correctly on its
            // own (it is genuinely occluded, not mis-tied), so testing it
            // again here would just be an O(n) re-check with no payoff -
            // and most unclaimed segments in a normal scene are exactly
            // that, not narrow slivers, so skipping them is what keeps this
            // pass from becoming its own O(n^2) term.
            for (int i = 0; i < n; i++)
            {
                if (claimed[i] || all[i].Length < Epsilon || spanWidth[i] >= AngleEpsilon) continue;
                if (IsGenuinelyVisible(o, all, i))
                {
                    EmitInterval(intervals, o, all[i], 0f, 1f);
                }
            }

            var angles = new float[eventCount];
            for (int e = 0; e < eventCount; e++) angles[e] = eventTheta[e];
            return new VisibilityPolygon(o, hitPoints, angles);
        }

        // O(log n): binary-search Angles for the wedge containing point, then
        // test the point is on the Origin side of that wedge's chord.
        public static bool IsVisible(in VisibilityPolygon poly, Vec2 point)
        {
            int n = poly.Vertices.Length;
            if (n < 3) return false;
            if (Vec2.Distance(point, poly.Origin) < Epsilon) return true;

            // poly.Angles is a sorted window of width ~2*pi starting at
            // Angles[0], not necessarily aligned to atan2's own (-pi,pi] -
            // re-express the query point's angle in that same window before
            // searching it.
            float raw = Angle(point - poly.Origin);
            float theta = poly.Angles[0] + NormalizeUpward(raw - poly.Angles[0]);
            int i = FindWedge(poly.Angles, theta);
            int j = (i + 1) % n;
            return PointInTriangle(point, poly.Origin, poly.Vertices[i], poly.Vertices[j]);
        }

        // Nudge an origin that sits within Epsilon of one or more segments
        // off them, along the sum of their interior normals - exactly on an
        // edge nudges straight inward, exactly on a vertex nudges along the
        // bisector of its two edges.
        public static Vec2 Unstick(Vec2 origin, RoomSegments segments)
        {
            Vec2 sum = Vec2.Zero;
            int count = 0;
            foreach (var seg in segments.All)
            {
                if (DistanceToSegment(origin, seg.A, seg.B) < Epsilon)
                {
                    sum += seg.Normal;
                    count++;
                }
            }
            if (count == 0) return origin;

            if (sum.SqrLength < 1e-9f)
            {
                // Opposing normals cancelled out (e.g. a degenerate slit) -
                // fall back to the first matching segment's own normal.
                foreach (var seg in segments.All)
                {
                    if (DistanceToSegment(origin, seg.A, seg.B) < Epsilon)
                    {
                        sum = seg.Normal;
                        break;
                    }
                }
            }

            return origin + sum.Normalized() * (Epsilon * 4f);
        }

        private static void EmitInterval(List<VisibleInterval> intervals, Vec2 origin, Segment segment, float tA, float tB)
        {
            float t0 = MathF.Min(tA, tB);
            float t1 = MathF.Max(tA, tB);
            if (t1 - t0 <= Epsilon) return; // a grazed corner, not a real visible stretch

            float d0 = Vec2.Distance(origin, segment.PointAt(t0));
            float d1 = Vec2.Distance(origin, segment.PointAt(t1));
            intervals.Add(new VisibleInterval(segment.Id, t0, t1, d0, d1));
        }

        private static float Angle(Vec2 v) => v.Angle();

        private static float NormalizeAngle(float a)
        {
            while (a > MathF.PI) a -= 2f * MathF.PI;
            while (a <= -MathF.PI) a += 2f * MathF.PI;
            return a;
        }

        // Into [0, 2*pi) - used to re-window a raw atan2 angle against an
        // arbitrary lower bound instead of the fixed (-pi,pi] branch cut.
        private static float NormalizeUpward(float a)
        {
            a %= 2f * MathF.PI;
            if (a < 0f) a += 2f * MathF.PI;
            return a;
        }

        // angle is already Unwrap()-ed (continuous around Compute's chosen
        // seam, not re-clamped to atan2's own (-pi,pi] range) - renormalizing
        // it here would reintroduce the exact seam bug Unwrap exists to avoid.
        // All three entries share the same exact angle: the perturbed theta
        // is only ever used to pick a winner at a shared vertex, never to
        // compute a T value (see ResolveBoundary in Compute).
        private static void AddEvent(List<float> theta, List<float> exact, float angle)
        {
            theta.Add(angle - AngleEpsilon);
            exact.Add(angle);
            theta.Add(angle);
            exact.Add(angle);
            theta.Add(angle + AngleEpsilon);
            exact.Add(angle);
        }

        // Sorts the perturbed thetas while keeping each one's exact angle
        // alongside it. n*6 events - Array.Sort's two-array overload keeps
        // this O(n log n); an insertion sort here was the sweep's actual
        // dominant cost (O(n^2) on the event count), swamping the O(n log n)
        // active-set sweep it fed.
        private static void SortEventsByTheta(List<float> theta, List<float> exact)
        {
            var thetaArray = theta.ToArray();
            var exactArray = exact.ToArray();
            Array.Sort(thetaArray, exactArray);
            for (int i = 0; i < thetaArray.Length; i++)
            {
                theta[i] = thetaArray[i];
                exact[i] = exactArray[i];
            }
        }

        // Direct line-of-sight check, bypassing the angular sweep entirely -
        // the fallback for a segment whose own angular span is too narrow
        // for the sweep's +/-AngleEpsilon probes to ever land a winning hit
        // on it (both its own endpoint events tie with a neighbour sharing
        // that exact vertex). Tests the segment's own midpoint, which is
        // never itself a shared vertex, so no tie-break ambiguity applies.
        private static bool IsGenuinelyVisible(Vec2 origin, IReadOnlyList<Segment> all, int segId)
        {
            var seg = all[segId];
            var mid = seg.PointAt(0.5f);
            var toMid = mid - origin;
            float distToMid = toMid.Length;
            if (distToMid < Epsilon) return true;
            var dir = toMid.Normalized();

            for (int j = 0; j < all.Count; j++)
            {
                if (j == segId) continue;
                if (RayHit(origin, dir, all[j], out float dist, out _)
                    && dist < distToMid - Epsilon)
                {
                    return false;
                }
            }
            return true;
        }

        // Every ray/segment intersection test the sweep performs funnels
        // through here, so LastSegmentTestCount reflects the algorithm's one
        // real dominant cost, wherever it is spent (active-set maintenance,
        // the nearest-query, boundary resolution or the narrow-span fallback).
        private static bool RayHit(Vec2 origin, Vec2 dir, Segment seg, out float dist, out float t)
        {
            LastSegmentTestCount++;
            return TryRayIntersectSegment(origin, dir, seg.A, seg.B, out dist, out t);
        }

        // One segment's own span boundary becoming active (+1) or inactive
        // (-1) as the sweep angle increases past it. QueryTheta is where the
        // active-set comparator should evaluate this segment while applying
        // this one transition - nudged into the piece's own interior, away
        // from the boundary Angle itself, where a shared-vertex neighbour
        // would otherwise tie it.
        private readonly struct Transition
        {
            public readonly float Angle;
            public readonly int Delta;
            public readonly int Seg;
            public readonly float QueryTheta;

            public Transition(float angle, int delta, int seg, float queryTheta)
            {
                Angle = angle;
                Delta = delta;
                Seg = seg;
                QueryTheta = queryTheta;
            }
        }

        // Orders the active set by each segment's distance from Origin at
        // Theta (set by the caller before every Add/Remove/enumeration) -
        // valid because two segments that are simultaneously active never
        // cross, so whichever is nearer stays nearer for as long as both
        // remain in the set, regardless of which Theta the comparison
        // happens to run at.
        private sealed class ActiveSetComparer : IComparer<int>
        {
            private readonly IReadOnlyList<Segment> _all;
            private readonly Vec2 _origin;
            private float _theta;
            private Vec2 _dir; // cached FromAngle(_theta) - a single binary-search insert makes O(log k) Compare calls all at the same Theta, so caching this avoids recomputing the same cos/sin on every one of them

            public float Theta
            {
                get => _theta;
                set
                {
                    _theta = value;
                    _dir = Vec2.FromAngle(value);
                }
            }

            private readonly float[] _spanLo;
            private readonly float[] _spanWidth;

            public ActiveSetComparer(IReadOnlyList<Segment> all, Vec2 origin, float[] spanLo, float[] spanWidth)
            {
                _all = all;
                _origin = origin;
                _spanLo = spanLo;
                _spanWidth = spanWidth;
            }

            public int Compare(int a, int b)
            {
                if (a == b) return 0;
                bool hitA = RayHit(_origin, _dir, _all[a], out float da, out _);
                bool hitB = RayHit(_origin, _dir, _all[b], out float db, out _);
                if (!hitA || !hitB)
                {
                    // The shared probe angle sits outside (or right at the
                    // edge of) one of the two spans - an unrelated
                    // transition's nudge landed past the other segment's own
                    // end, or the two meet at a shared vertex. Segments never
                    // cross, so their relative order is the same everywhere
                    // their spans overlap: re-compare at the middle of that
                    // overlap instead of reading a miss as "infinitely far".
                    if (TryOverlapMid(a, b, out float mid))
                    {
                        var dir = Vec2.FromAngle(mid);
                        hitA = RayHit(_origin, dir, _all[a], out da, out _);
                        hitB = RayHit(_origin, dir, _all[b], out db, out _);
                    }
                }
                if (!hitA) da = float.PositiveInfinity;
                if (!hitB) db = float.PositiveInfinity;
                int cmp = da.CompareTo(db);
                return cmp != 0 ? cmp : a.CompareTo(b);
            }

            private const float MinOverlap = 2f * AngleSlack;

            private bool TryOverlapMid(int a, int b, out float mid)
            {
                float rel = NormalizeUpward(_spanLo[b] - _spanLo[a]);
                if (rel <= _spanWidth[a])
                {
                    if (MathF.Min(_spanWidth[a], rel + _spanWidth[b]) - rel < MinOverlap) { mid = 0f; return false; }
                    mid = _spanLo[a] + 0.5f * (rel + MathF.Min(_spanWidth[a], rel + _spanWidth[b]));
                    return true;
                }
                rel = NormalizeUpward(_spanLo[a] - _spanLo[b]);
                if (rel <= _spanWidth[b])
                {
                    if (MathF.Min(_spanWidth[b], rel + _spanWidth[a]) - rel < MinOverlap) { mid = 0f; return false; }
                    mid = _spanLo[b] + 0.5f * (rel + MathF.Min(_spanWidth[b], rel + _spanWidth[a]));
                    return true;
                }
                mid = 0f;
                return false;
            }
        }

        private static bool AngleInSpan(float theta, float spanLo, float spanWidth)
        {
            float rel = NormalizeAngle(theta - spanLo);
            return rel >= -AngleSlack && rel <= spanWidth + AngleSlack;
        }

        private static bool TryRayIntersectSegment(Vec2 origin, Vec2 dir, Vec2 a, Vec2 b, out float dist, out float t)
        {
            var e = b - a;
            var w = a - origin;
            float denom = Vec2.Cross(dir, e);
            if (MathF.Abs(denom) < 1e-9f)
            {
                dist = 0f;
                t = 0f;
                return false;
            }

            float s = Vec2.Cross(w, e) / denom;
            float tSeg = Vec2.Cross(w, dir) / denom;
            if (s < 0f || tSeg < -1e-4f || tSeg > 1f + 1e-4f)
            {
                dist = 0f;
                t = 0f;
                return false;
            }

            dist = s;
            t = Math.Clamp(tSeg, 0f, 1f);
            return true;
        }

        private static int FindWedge(float[] angles, float theta)
        {
            int n = angles.Length;
            if (theta < angles[0] || theta >= angles[n - 1]) return n - 1;
            int lo = 0, hi = n - 1;
            while (lo + 1 < hi)
            {
                int mid = (lo + hi) / 2;
                if (angles[mid] <= theta) lo = mid; else hi = mid;
            }
            return lo;
        }

        // Same-side test for a CCW-wound triangle (origin, a, b); boundary
        // counts as inside, matching a point exactly on the near wall. The
        // slack is a distance in metres from each edge's line, not a raw
        // cross product: a raw slack let a sliver wedge (two sweep hits a
        // micrometre apart, e.g. straight at a pillar's front vertex) swallow
        // every point along its ray, right through the pillar to the far
        // wall. A wedge whose far edge is that short is treated as the ray
        // itself, up to its far end.
        private static bool PointInTriangle(Vec2 p, Vec2 origin, Vec2 a, Vec2 b)
        {
            const float slack = 1e-5f;
            float la = (a - origin).Length;
            float lb = (b - origin).Length;
            float lab = (b - a).Length;
            if (lab < 1e-4f || la < 1e-6f || lb < 1e-6f)
            {
                return DistanceToSegment(p, origin, la >= lb ? a : b) <= slack;
            }
            float c1 = Vec2.Cross(a - origin, p - origin) / la;
            float c2 = Vec2.Cross(b - a, p - a) / lab;
            float c3 = Vec2.Cross(origin - b, p - b) / lb;
            bool allNonNeg = c1 >= -slack && c2 >= -slack && c3 >= -slack;
            bool allNonPos = c1 <= slack && c2 <= slack && c3 <= slack;
            return allNonNeg || allNonPos;
        }

        private static float DistanceToSegment(Vec2 p, Vec2 a, Vec2 b)
        {
            var ab = b - a;
            float len2 = ab.SqrLength;
            if (len2 < 1e-9f) return Vec2.Distance(p, a);
            float t = Math.Clamp(Vec2.Dot(p - a, ab) / len2, 0f, 1f);
            return Vec2.Distance(p, a + ab * t);
        }
    }
}
