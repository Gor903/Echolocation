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

            public WaveData(float startTime, RayPath[] paths, int[] order)
            {
                StartTime = startTime;
                Paths = paths;
                Order = order;
            }
        }

        public readonly List<WaveData> ActiveWaves = new List<WaveData>();
        public int LastCastRayCount { get; private set; }

        public readonly struct SampleHit
        {
            public readonly int SampleIndex;
            public readonly float Outbound;
            public readonly int Bounces;

            public SampleHit(int sampleIndex, float outbound, int bounces)
            {
                SampleIndex = sampleIndex;
                Outbound = outbound;
                Bounces = bounces;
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
            float lifeDistance = WaveMath.LifeDistance(room.Width);

            var paths = new List<RayPath>(core.RayCount + core.MaxExtraRays);
            var segHashesByIndex = new List<ulong[]>(paths.Capacity);
            int rayBudgetLeft = core.MaxExtraRays;

            // Primary fan, one ray per angle step, full circle.
            for (int i = 0; i < core.RayCount; i++)
            {
                float angle = 2f * Mathf.PI * i / core.RayCount;
                var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                var (points, segHashes) = CastRay(origin, dir, lifeDistance, core.MaxDrawnBounces + 1);
                paths.Add(RayPath.FromPoints(ToVec2Array(points), 0f, segHashes[segHashes.Length - 1], 0, 1f));
                segHashesByIndex.Add(segHashes);
            }

            // Draw order: primary rays in emission order, with a diffraction
            // fan spliced in wherever two neighbours' histories diverge.
            var order = new List<int>(core.RayCount * 2);
            for (int i = 0; i < core.RayCount; i++)
            {
                order.Add(i);
                int next = (i + 1) % core.RayCount;
                if (rayBudgetLeft <= 0) continue;
                if (!FrontTopology.IsSplit(paths[i], paths[next])) continue;

                var fan = SeedDiffractionFan(origin, i, next, paths, segHashesByIndex, core, lifeDistance, ref rayBudgetLeft);
                foreach (var fanPath in fan)
                {
                    paths.Add(fanPath);
                    order.Add(paths.Count - 1);
                }
            }

            LastCastRayCount = paths.Count;

            if (ActiveWaves.Count >= core.MaxConcurrentWaves)
            {
                ActiveWaves.RemoveAt(0);
            }
            ActiveWaves.Add(new WaveData(ClockDriver.EchoClock.Now, paths.ToArray(), order.ToArray()));

            var reduction = ReduceToSamplePoints(origin, paths, core.SampleSpacing);
            OnVoiceEmitted?.Invoke(origin, reduction);
        }

        // Snaps every non-origin ray point onto the nearest room sample
        // point within tolerance, keeping the minimum outbound distance per
        // sample - the "~1500 rays down to ~380 echoes" reduction.
        private SampleHit[] ReduceToSamplePoints(Vector2 origin, List<RayPath> paths, float sampleSpacing)
        {
            var positions = room.Samples.Positions;
            float tolerance = sampleSpacing * 0.6f;
            var best = new Dictionary<int, SampleHit>();

            foreach (var path in paths)
            {
                for (int i = 1; i < path.Points.Length; i++)
                {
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
                    if (!best.TryGetValue(nearest, out var existing) || outbound < existing.Outbound)
                    {
                        best[nearest] = new SampleHit(nearest, outbound, bounces);
                    }
                }
            }

            var result = new SampleHit[best.Count];
            best.Values.CopyTo(result, 0);
            return result;
        }

        public void PruneExpired(float lifeDistance)
        {
            for (int i = ActiveWaves.Count - 1; i >= 0; i--)
            {
                float travelled = (ClockDriver.EchoClock.Now - ActiveWaves[i].StartTime) * tuning.waveSpeed;
                if (travelled - tuning.ringCount * PixelsToWorldRingSpacing() > lifeDistance)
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

        private List<RayPath> SeedDiffractionFan(Vector2 origin, int indexA, int indexB,
            List<RayPath> paths, List<ulong[]> segHashesByIndex, TuningData core, float lifeDistance, ref int rayBudgetLeft)
        {
            var result = new List<RayPath>();

            float angleA = 2f * Mathf.PI * indexA / core.RayCount;
            float angleB = indexB == 0 ? 2f * Mathf.PI : 2f * Mathf.PI * indexB / core.RayCount;

            var loPath = paths[indexA];
            var loSeg = segHashesByIndex[indexA];
            var hiPath = paths[indexB];
            var hiSeg = segHashesByIndex[indexB];
            float lo = angleA, hi = angleB;

            // Bisection: narrow the angular gap toward the discontinuity. Each
            // step replaces whichever side the midpoint ray agrees with.
            for (int s = 0; s < core.BisectSteps && rayBudgetLeft > 0; s++)
            {
                float mid = (lo + hi) * 0.5f;
                var dir = new Vector2(Mathf.Cos(mid), Mathf.Sin(mid));
                var (midPoints, midSeg) = CastRay(origin, dir, lifeDistance, core.MaxDrawnBounces + 1);
                rayBudgetLeft--;

                if (midSeg[midSeg.Length - 1] == loSeg[loSeg.Length - 1])
                {
                    lo = mid;
                    loPath = RayPath.FromPoints(ToVec2Array(midPoints), 0f, midSeg[midSeg.Length - 1], 0, 1f);
                    loSeg = midSeg;
                }
                else
                {
                    hi = mid;
                    hiPath = RayPath.FromPoints(ToVec2Array(midPoints), 0f, midSeg[midSeg.Length - 1], 0, 1f);
                    hiSeg = midSeg;
                }
            }

            int k = FirstDivergentIndex(loSeg, hiSeg);
            if (k < 0 || k >= loPath.Points.Length - 1 || k >= hiPath.Points.Length - 1)
            {
                return result; // converged with nothing useful to seed - leave the run to break cleanly instead
            }

            var vertex = loPath.Points[k];
            float sV = loPath.CumulativeDistance[k];
            int bouncesAtV = k;
            float remainingLife = lifeDistance - sV;
            if (remainingLife <= 0f) return result;

            var litDir = (loPath.Points[k + 1] - loPath.Points[k]).Normalized();
            var shadowDir = (hiPath.Points[k + 1] - hiPath.Points[k]).Normalized();

            var fanDirs = FrontTopology.ProposeFanDirections(litDir, shadowDir, core.FanCount);
            foreach (var fd in fanDirs)
            {
                if (rayBudgetLeft <= 0) break;
                rayBudgetLeft--;
                var dirUnity = fd.direction.ToUnity();
                var (points, segHashes) = CastRay(vertex.ToUnity(), dirUnity, remainingLife, core.MaxDrawnBounces + 1 - bouncesAtV);
                float strength = WaveMath.DiffractionAttenuation(fd.u);
                result.Add(RayPath.FromPoints(ToVec2Array(points), sV, segHashes[segHashes.Length - 1], bouncesAtV, strength));
            }

            return result;
        }

        private static int FirstDivergentIndex(ulong[] a, ulong[] b)
        {
            int n = Mathf.Min(a.Length, b.Length);
            for (int i = 0; i < n; i++)
            {
                if (a[i] != b[i]) return Mathf.Max(0, i - 1);
            }
            return n - 1;
        }

        private static Vec2[] ToVec2Array(Vector2[] points)
        {
            var result = new Vec2[points.Length];
            for (int i = 0; i < points.Length; i++) result[i] = points[i].ToCore();
            return result;
        }

        // Casts one ray, reflecting off Walls|Objects colliders up to maxSegments times
        // (including the initial segment), accumulating a per-segment history hash.
        private (Vector2[] points, ulong[] segHashes) CastRay(Vector2 origin, Vector2 direction, float remainingLife, int maxSegments)
        {
            var points = new List<Vector2> { origin };
            var segHashes = new List<ulong> { 0UL };

            var pos = origin;
            var dir = direction.normalized;
            ulong hash = 1469598103934665603UL;

            for (int seg = 0; seg < maxSegments && remainingLife > 0f; seg++)
            {
                var hit = Physics2D.Raycast(pos, dir, remainingLife, Layers.SurfacesMask);
                if (hit.collider == null)
                {
                    points.Add(pos + dir * remainingLife);
                    segHashes.Add(hash);
                    remainingLife = 0f;
                    break;
                }

                points.Add(hit.point);
                int bucket = BucketProxy(hit.point);
                hash = RayPath.HashSegment(hash, hit.collider.GetEntityId().GetHashCode(), bucket);
                segHashes.Add(hash);

                remainingLife -= hit.distance;
                dir = Vector2.Reflect(dir, hit.normal).normalized;
                pos = hit.point + dir * 0.001f;
            }

            return (points.ToArray(), segHashes.ToArray());
        }

        // Approximates "which edge/silhouette point was hit" for the history
        // hash: Unity's 2D physics does not expose a polygon edge index from a
        // raycast hit, so adjacent hits are bucketed by position instead. Two
        // rays landing in the same ~0.05-unit cell on the same collider are
        // treated as the same surface point; landing in different cells (a
        // real corner or silhouette edge between them) is treated as a split.
        private static int BucketProxy(Vector2 point)
        {
            int bx = Mathf.RoundToInt(point.x * 20f);
            int by = Mathf.RoundToInt(point.y * 20f);
            return bx * 100003 + by;
        }
    }
}
