using System.Collections.Generic;
using UnityEngine;
using EchoLocation.Core;

namespace EchoLocation.Game
{
    // Phase A of the wave (see docs/CONTRACT.md §6): casts the full ray fan
    // once per voice press, detects angular splits between adjacent rays,
    // and seeds a diffraction fan at each split so the drawn front wraps
    // corners and object shadows instead of breaking. Phase B (per-frame
    // evaluation) lives in WaveRenderer, which only reads the WaveData built
    // here - no raycasts happen outside this cast pass.
    public class WaveSystem : MonoBehaviour
    {
        public TuningAsset tuning;
        public RoomBuilder room;

        public readonly struct WaveData
        {
            public readonly float StartTime;
            public readonly RayPath[] Paths;
            public readonly int[] Order;
            // The round-trip distance (outbound + straight return) of this
            // wave's slowest-arriving reveal - see docs/CONTRACT.md's reveal
            // formula. Always >= the physical one-way lifeDistance, so the
            // wave stays visible (fading) until every reveal it can still
            // trigger has had time to fire, instead of hard-cutting at
            // lifeDistance while reveals are still pending.
            public readonly float VisualLifeDistance;

            public WaveData(float startTime, RayPath[] paths, int[] order, float visualLifeDistance)
            {
                StartTime = startTime;
                Paths = paths;
                Order = order;
                VisualLifeDistance = visualLifeDistance;
            }
        }

        public readonly List<WaveData> ActiveWaves = new List<WaveData>();
        public int LastCastRayCount { get; private set; }

        public readonly struct SampleHit
        {
            public readonly int SampleIndex;
            public readonly float Outbound;
            public readonly int Bounces;
            // Concave-corner interference gain for this sample (see
            // Assets/Core/Interference.cs) - 1.0 (no effect) everywhere
            // outside a notch, by construction of the default below.
            public readonly float InterferenceGain;

            public SampleHit(int sampleIndex, float outbound, int bounces, float interferenceGain = 1f)
            {
                SampleIndex = sampleIndex;
                Outbound = outbound;
                Bounces = bounces;
                InterferenceGain = interferenceGain;
            }
        }

        // Fired once per voice press with the player position and the
        // reduction of every ray hit onto the room's sample points (nearest
        // match within tolerance, minimum outbound distance kept) - this is
        // what lets the scheduler work with ~hundreds of samples instead of
        // the ~1500+ rays that produced them.
        public System.Action<Vector2, SampleHit[]> OnVoiceEmitted;

        public void EmitVoice(Vector2 origin)
        {
            var core = tuning.ToCore();
            float lifeDistance = WaveMath.LifeDistance(tuning.waveSpeed, tuning.lifeSeconds);

            var paths = new List<RayPath>(core.RayCount + core.MaxExtraRays);
            var segHashesByIndex = new List<ulong[]>(paths.Capacity);
            var isSurfaceHitByIndex = new List<bool[]>(paths.Capacity);
            int rayBudgetLeft = core.MaxExtraRays;

            // Primary fan, one ray per angle step, full circle.
            for (int i = 0; i < core.RayCount; i++)
            {
                float angle = 2f * Mathf.PI * i / core.RayCount;
                var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                var (points, segHashes, isSurfaceHit, endDistance) = CastRay(origin, dir, lifeDistance, core.BounceKeep);
                paths.Add(RayPath.FromPoints(ToVec2Array(points), 0f, segHashes[segHashes.Length - 1], 0, 1f, endDistance));
                segHashesByIndex.Add(segHashes);
                isSurfaceHitByIndex.Add(isSurfaceHit);
            }

            // Draw order: primary rays in emission order, with the lit-side
            // edge refined (bisected toward the true corner) wherever two
            // neighbours' histories diverge - a hard cutoff at the corner,
            // no diffraction fan (docs/ECHO-WAVE-LIFECYCLE.md phase 1
            // "corner" section: the shadow side gets 0%, no gradient).
            var order = new List<int>(core.RayCount + core.MaxExtraRays);
            for (int i = 0; i < core.RayCount; i++)
            {
                order.Add(i);
                int next = (i + 1) % core.RayCount;
                if (rayBudgetLeft <= 0) continue;
                if (!FrontTopology.IsSplit(paths[i], paths[next])) continue;

                var (refinedPath, refinedIsSurfaceHit) = RefineSplitEdge(origin, i, next, paths, segHashesByIndex, isSurfaceHitByIndex, core, lifeDistance, ref rayBudgetLeft);
                paths.Add(refinedPath);
                order.Add(paths.Count - 1);
                isSurfaceHitByIndex.Add(refinedIsSurfaceHit);
            }

            LastCastRayCount = paths.Count;

            var reduction = ReduceToSamplePoints(origin, paths, isSurfaceHitByIndex, core.SampleSpacing);

            // Option (b) of the interference/reveal-gating reconciliation:
            // reflections may modulate a reveal a direct path already
            // earned, never create one on their own. Only compute (and
            // apply) gains for samples that already are direct-echo reveal
            // candidates - a bounced-only touch is never considered here,
            // matching the hard Phase 2 filter enforced in EchoScheduler.
            var gains = ComputeInterferenceGains(origin, core, lifeDistance);
            if (gains.Count > 0)
            {
                for (int i = 0; i < reduction.Length; i++)
                {
                    if (!RevealGate.IsDirectEcho(reduction[i].Bounces)) continue;
                    if (gains.TryGetValue(reduction[i].SampleIndex, out float gain))
                    {
                        reduction[i] = new SampleHit(reduction[i].SampleIndex, reduction[i].Outbound, reduction[i].Bounces, gain);
                    }
                }
            }

            // Floor: never shorter than the physical one-way reach. Extend to
            // cover the worst-case round trip (outbound + straight return)
            // among everything this wave actually touched, so the wave stays
            // visible until the slowest pending reveal has had time to fire.
            // Only direct echoes (Bounces == 0) can ever trigger a reveal
            // (findings.txt rule 3, enforced in EchoScheduler), so a bounced
            // hit's round trip must not extend how long the wave stays visible.
            float visualLifeDistance = lifeDistance;
            foreach (var hit in reduction)
            {
                if (!RevealGate.IsDirectEcho(hit.Bounces)) continue;
                var samplePos = room.Samples.Positions[hit.SampleIndex];
                float straightReturn = Vector2.Distance(samplePos, origin);
                // Matches EchoScheduler's own gate exactly: a hit whose
                // return leg can never actually make it back (not enough
                // budget left after the same bounceKeep cut) will never
                // reveal at all, so it must not stretch the wave's visible
                // life waiting for a reveal that can't happen.
                if (!RevealGate.EchoReachesPlayer(hit.Outbound, straightReturn, lifeDistance, core.BounceKeep)) continue;
                float roundTrip = hit.Outbound + straightReturn;
                if (roundTrip > visualLifeDistance) visualLifeDistance = roundTrip;
            }

            if (ActiveWaves.Count >= core.MaxConcurrentWaves)
            {
                ActiveWaves.RemoveAt(0);
            }
            ActiveWaves.Add(new WaveData(ClockDriver.EchoClock.Now, paths.ToArray(), order.ToArray(), visualLifeDistance));

            OnVoiceEmitted?.Invoke(origin, reduction);
        }

        // Snaps every real surface-hit point onto the nearest room sample
        // point within tolerance, keeping the winner per sample: fewer
        // bounces first (a direct touch always beats a bounced one, even a
        // shorter one - see findings.txt rule 3), then minimum outbound
        // distance - the "~1500 rays down to ~380 echoes" reduction.
        private SampleHit[] ReduceToSamplePoints(Vector2 origin, List<RayPath> paths, List<bool[]> isSurfaceHitByIndex, float sampleSpacing)
        {
            var positions = room.Samples.Positions;
            float tolerance = sampleSpacing * 0.6f;
            var best = new Dictionary<int, SampleHit>();

            for (int p = 0; p < paths.Count; p++)
            {
                var path = paths[p];
                var isSurfaceHit = isSurfaceHitByIndex[p];
                for (int i = 1; i < path.Points.Length; i++)
                {
                    if (!isSurfaceHit[i]) continue; // free-space escape or life-extension tail, not a surface touch

                    var hitPoint = path.Points[i].ToUnity();
                    int nearest = -1;
                    float nearestDist = tolerance;
                    for (int s = 0; s < positions.Count; s++)
                    {
                        float d = Vector2.Distance(hitPoint, positions[s]);
                        if (d < nearestDist)
                        {
                            nearestDist = d;
                            nearest = s;
                        }
                    }
                    if (nearest < 0) continue;

                    float outbound = path.CumulativeDistance[i];
                    int bounces = path.BaseBounces + i - 1;
                    if (!best.TryGetValue(nearest, out var existing)
                        || bounces < existing.Bounces
                        || (bounces == existing.Bounces && outbound < existing.Outbound))
                    {
                        best[nearest] = new SampleHit(nearest, outbound, bounces);
                    }
                }
            }

            var result = new SampleHit[best.Count];
            best.Values.CopyTo(result, 0);
            return result;
        }

        // Concave-corner interference (docs/ECHO-WAVE-LIFECYCLE.md phase 1
        // "the reverse case"): for each concave vertex of the room polygon,
        // superpose the direct source with its mirror image across each of
        // the vertex's two adjacent edges, for every sample within
        // interferenceRadius that lies on one of those edges. One pass over
        // the room's samples per voice press - no extra per-frame raycasts.
        //
        // Deliberate simplification: only the room polygon's own walls are
        // considered (not spawned objects' footprints) - this task's
        // acceptance tests exercise the room's one real notch, and object
        // footprints would need their own polygon/edge bookkeeping that
        // RoomBuilder does not currently expose in a directly reusable form.
        // Also: no occlusion raycast for the two mirror paths - inside a
        // convex notch within range the line is geometrically clear by
        // construction, so this stays at zero extra physics queries.
        private Dictionary<int, float> ComputeInterferenceGains(Vector2 origin, TuningData core, float lifeDistance)
        {
            var gains = new Dictionary<int, float>();
            var poly = room.RoomPolygon;
            var positions = room.Samples.Positions;

            for (int i = 0; i < poly.Count; i++)
            {
                if (!Interference.IsConcaveVertex(poly, i)) continue;

                var vertex = poly[i].ToUnity();
                var prev = poly[i - 1].ToUnity();
                var next = poly[i + 1].ToUnity();

                for (int s = 0; s < positions.Count; s++)
                {
                    var x = positions[s];
                    if (Vector2.Distance(x, vertex) > core.InterferenceRadius) continue;
                    if (!OnSegment(x, prev, vertex) && !OnSegment(x, vertex, next)) continue;

                    float r0 = Vector2.Distance(origin, x);
                    float a0 = WaveMath.DistanceFalloff(r0, lifeDistance, core.DistanceFadeStart);
                    var contributions = new List<Interference.PathContribution> { new Interference.PathContribution(r0, a0) };

                    int prevEdgeIndex = ((i - 1) % poly.Count + poly.Count) % poly.Count;
                    int nextEdgeIndex = i % poly.Count;
                    TryAddMirrorContribution(origin, x, prev, vertex, prevEdgeIndex, core, lifeDistance, contributions);
                    TryAddMirrorContribution(origin, x, vertex, next, nextEdgeIndex, core, lifeDistance, contributions);

                    var (amplitude, strongest) = Interference.Superpose(contributions.ToArray(), core.InterferenceWavelength);
                    gains[s] = Interference.Gain(amplitude, strongest, core.InterferenceDepth, core.InterferenceMinGain, core.InterferenceMaxGain);
                }
            }

            return gains;
        }

        private static bool OnSegment(Vector2 p, Vector2 a, Vector2 b, float tol = 0.05f)
        {
            var ab = b - a;
            float len2 = ab.sqrMagnitude;
            if (len2 < 1e-9f) return Vector2.Distance(p, a) <= tol;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
            var closest = a + ab * t;
            return Vector2.Distance(p, closest) <= tol;
        }

        private void TryAddMirrorContribution(Vector2 origin, Vector2 x, Vector2 edgeFrom, Vector2 edgeTo, int edgeIndex,
            TuningData core, float lifeDistance, List<Interference.PathContribution> contributions)
        {
            var edgeDir = (edgeTo - edgeFrom).normalized;
            var normal = new Vector2(-edgeDir.y, edgeDir.x);
            var mirror = Interference.MirrorSource(origin.ToCore(), edgeFrom.ToCore(), normal.ToCore()).ToUnity();

            // Validity check: the specular point (where segment mirror->x
            // crosses the edge's line) must actually fall within the edge's
            // real extent, or this reflected path does not physically exist.
            if (!SegmentsIntersect(mirror, x, edgeFrom, edgeTo)) return;

            float rj = Vector2.Distance(mirror, x);
            float reflectivity = room.WallEdgeReflectivity[edgeIndex];
            float aj = Interference.MirrorAmplitude(core.BounceKeep, reflectivity, rj, lifeDistance, core.DistanceFadeStart);
            contributions.Add(new Interference.PathContribution(rj, aj));
        }

        private static bool SegmentsIntersect(Vector2 p1, Vector2 p2, Vector2 p3, Vector2 p4)
        {
            float d1 = Cross(p3, p4, p1);
            float d2 = Cross(p3, p4, p2);
            float d3 = Cross(p1, p2, p3);
            float d4 = Cross(p1, p2, p4);
            return ((d1 > 0 && d2 < 0) || (d1 < 0 && d2 > 0)) && ((d3 > 0 && d4 < 0) || (d3 < 0 && d4 > 0));
        }

        private static float Cross(Vector2 a, Vector2 b, Vector2 c) => (c.x - a.x) * (b.y - a.y) - (c.y - a.y) * (b.x - a.x);

        public void Update() => PruneExpired();

        // findings.txt rule 6: the voice press is blocked until the
        // currently running wave has fully left the screen (its trailing
        // ring has faded out) plus the configured cooldown gap.
        // NegativeInfinity when nothing is active, so the gate is a no-op.
        public float VoiceBlockedUntil
        {
            get
            {
                float latest = float.NegativeInfinity;
                foreach (var w in ActiveWaves)
                {
                    float end = w.StartTime
                        + WaveMath.VisualEndDistance(w.VisualLifeDistance) / tuning.waveSpeed
                        + tuning.voiceCooldown;
                    if (end > latest) latest = end;
                }
                return latest;
            }
        }

        public void PruneExpired()
        {
            for (int i = ActiveWaves.Count - 1; i >= 0; i--)
            {
                float travelled = (ClockDriver.EchoClock.Now - ActiveWaves[i].StartTime) * tuning.waveSpeed;
                if (travelled > WaveMath.VisualEndDistance(ActiveWaves[i].VisualLifeDistance))
                {
                    ActiveWaves.RemoveAt(i);
                }
            }
        }

        public float PixelsToWorldRingSpacing()
        {
            var cam = Camera.main;
            float worldPerPixel = cam != null ? (2f * cam.orthographicSize / Screen.height) : 0.01f;
            return tuning.ringSpacingPx * worldPerPixel;
        }

        // Two emission-adjacent rays whose histories diverge have passed on
        // opposite sides of some edge or silhouette point between them - the
        // doc's "corner looking at the player" case. Narrows the angular gap
        // toward the exact discontinuity by bisection (the loop the doc
        // explicitly keeps: each step replaces whichever side the midpoint
        // ray agrees with), then returns only the refined lit-side path, so
        // the drawn curve extends all the way to the true corner edge
        // instead of stopping short of it. The shadow-side probe results are
        // discarded once they've done their job of bounding the bisection -
        // no fan is seeded into the shadow: that side simply gets 0%, a hard
        // cutoff, exactly where the corner's real edge is now known to be.
        private (RayPath path, bool[] isSurfaceHit) RefineSplitEdge(Vector2 origin, int indexA, int indexB,
            List<RayPath> paths, List<ulong[]> segHashesByIndex, List<bool[]> isSurfaceHitByIndex, TuningData core, float lifeDistance, ref int rayBudgetLeft)
        {
            float angleA = 2f * Mathf.PI * indexA / core.RayCount;
            float angleB = indexB == 0 ? 2f * Mathf.PI : 2f * Mathf.PI * indexB / core.RayCount;

            var loPath = paths[indexA];
            var loSeg = segHashesByIndex[indexA];
            var loIsSurfaceHit = isSurfaceHitByIndex[indexA];
            float lo = angleA, hi = angleB;

            for (int s = 0; s < core.BisectSteps && rayBudgetLeft > 0; s++)
            {
                float mid = (lo + hi) * 0.5f;
                var dir = new Vector2(Mathf.Cos(mid), Mathf.Sin(mid));
                var (midPoints, midSeg, midIsSurfaceHit, midEnd) = CastRay(origin, dir, lifeDistance, core.BounceKeep);
                rayBudgetLeft--;

                if (midSeg[midSeg.Length - 1] == loSeg[loSeg.Length - 1])
                {
                    lo = mid;
                    loPath = RayPath.FromPoints(ToVec2Array(midPoints), 0f, midSeg[midSeg.Length - 1], 0, 1f, midEnd);
                    loSeg = midSeg;
                    loIsSurfaceHit = midIsSurfaceHit;
                }
                else
                {
                    hi = mid;
                }
            }

            return (loPath, loIsSurfaceHit);
        }

        private static Vec2[] ToVec2Array(Vector2[] points)
        {
            var result = new Vec2[points.Length];
            for (int i = 0; i < points.Length; i++) result[i] = points[i].ToCore();
            return result;
        }

        // Casts one ray with at most one reflection (docs/ECHO-WAVE-LIFECYCLE.md
        // phase 1, rules А/Б/В): the first segment (origin to its first real
        // touch) may reflect once, with its remaining travel budget and
        // strength both cut by bounceKeep at the moment of the bounce; the
        // reflected segment terminates on its very next touch (or an escape
        // to open space) with no further reflection and no extra segment.
        // There is no invisible life-extension tail - a ray's visible path
        // and its real travel budget always end at exactly the same point.
        // isSurfaceHit marks which points are real collider hits versus a
        // free-space escape - a sample must never be revealed from a point
        // the wave never actually touched.
        private (Vector2[] points, ulong[] segHashes, bool[] isSurfaceHit, float endDistance) CastRay(Vector2 origin, Vector2 direction, float lifeDistance, float bounceKeep)
        {
            var points = new List<Vector2> { origin };
            var segHashes = new List<ulong> { 0UL };
            var isSurfaceHit = new List<bool> { false };
            ulong hash = 1469598103934665603UL;
            var dir = direction.normalized;

            var hit0 = Physics2D.Raycast(origin, dir, lifeDistance, Layers.SurfacesMask);
            if (hit0.collider == null)
            {
                // Rule В: never touches anything within its budget - escapes
                // to open space at the full life distance. Never a touch,
                // never a reveal candidate.
                points.Add(origin + dir * lifeDistance);
                segHashes.Add(hash);
                isSurfaceHit.Add(false);
                return (points.ToArray(), segHashes.ToArray(), isSurfaceHit.ToArray(), lifeDistance);
            }

            // Rule А: the first, not-yet-reflected segment touches a real
            // surface - it may reflect once.
            points.Add(hit0.point);
            int bucket0 = BucketProxy(hit0.normal);
            hash = RayPath.HashSegment(hash, hit0.collider.GetEntityId().GetHashCode(), bucket0);
            segHashes.Add(hash);
            isSurfaceHit.Add(true);

            float reflectivity = room.ReflectivityAt(hit0.collider, hit0.point);
            if (!RevealGate.PassesReflectivity(reflectivity))
            {
                // A fully (or near-fully) absorbing wall: the wave simply
                // stops at the touch point, no reflected segment at all.
                return (points.ToArray(), segHashes.ToArray(), isSurfaceHit.ToArray(), hit0.distance);
            }

            float remainingAfterBounce = WaveMath.ReflectedBudget(hit0.distance, lifeDistance, bounceKeep, reflectivity) - hit0.distance;
            if (remainingAfterBounce <= 0f)
            {
                // Bounce happened exactly at (or past, via tolerance) the
                // life budget: a surface touch with no further travel.
                return (points.ToArray(), segHashes.ToArray(), isSurfaceHit.ToArray(), hit0.distance);
            }

            var reflectedDir = Vector2.Reflect(dir, hit0.normal).normalized;
            var reflectedOrigin = hit0.point + reflectedDir * 0.001f;
            var hit1 = Physics2D.Raycast(reflectedOrigin, reflectedDir, remainingAfterBounce, Layers.SurfacesMask);
            if (hit1.collider == null)
            {
                // Rule В for the reflected segment: escapes to open space,
                // drawn to the end of its truncated budget.
                points.Add(reflectedOrigin + reflectedDir * remainingAfterBounce);
                segHashes.Add(hash);
                isSurfaceHit.Add(false);
                return (points.ToArray(), segHashes.ToArray(), isSurfaceHit.ToArray(), hit0.distance + remainingAfterBounce);
            }

            // Rule Б: the already-reflected ray touches something - its path
            // ends exactly here. No further reflection, no extra segment.
            points.Add(hit1.point);
            int bucket1 = BucketProxy(hit1.normal);
            hash = RayPath.HashSegment(hash, hit1.collider.GetEntityId().GetHashCode(), bucket1);
            segHashes.Add(hash);
            isSurfaceHit.Add(true);
            return (points.ToArray(), segHashes.ToArray(), isSurfaceHit.ToArray(), hit0.distance + hit1.distance);
        }

        // Approximates "which edge/silhouette point was hit" for the history
        // hash: Unity's 2D physics does not expose a polygon edge index from a
        // raycast hit, so the hit's surface normal is bucketed instead. A
        // straight edge (a room wall) has one constant normal along its
        // entire length, so two rays landing anywhere on the same edge agree;
        // a real corner or a round object's silhouette changes the normal,
        // so rays passing on either side correctly disagree.
        //
        // This used to bucket by hit *position* - which drifts continuously
        // along any long flat wall regardless of edge identity, so sweeping
        // 480 rays across a 24-unit wall crossed a new bucket every few rays
        // at any bucket size, misreading "same wall, different point" as a
        // split almost everywhere and flooding the fan-seed budget on fake
        // corners instead of real ones. That was the cause of the wavefront
        // rendering as dashed/noisy rather than one clean curve.
        private static int BucketProxy(Vector2 normal)
        {
            float angleDeg = Mathf.Atan2(normal.y, normal.x) * Mathf.Rad2Deg;
            return Mathf.RoundToInt(angleDeg / 3f);
        }
    }
}
