using System.Collections.Generic;

namespace EchoLocation.Core
{
    // Phase B of the wave: no raycasts, just walking each ray's already-cast
    // polyline at the distance one ring of the front has reached this frame,
    // and connecting the result in emission order into drawable runs.
    public static class WaveFront
    {
        public readonly struct RunPoint
        {
            public readonly Vec2 Position;
            public readonly float Alpha;

            public RunPoint(Vec2 position, float alpha)
            {
                Position = position;
                Alpha = alpha;
            }
        }

        public static List<RunPoint[]> BuildRuns(RayPath[] paths, int[] order, float frontDistance,
            int ring, float ringSpacingWorld, float lifeDistance, float maxSegment)
        {
            float travelled = frontDistance - ring * ringSpacingWorld;

            var runs = new List<RunPoint[]>();
            var current = new List<RunPoint>();

            void Flush()
            {
                if (current.Count > 1)
                {
                    runs.Add(current.ToArray());
                }
                current = new List<RunPoint>();
            }

            RunPoint? prev = null;
            foreach (int idx in order)
            {
                var path = paths[idx];
                bool ok = path.TryEvaluate(travelled, out var pos, out var bounces);
                bool drawn = ok && WaveMath.IsDrawn(bounces, travelled, lifeDistance);

                if (!drawn)
                {
                    Flush();
                    prev = null;
                    continue;
                }

                if (prev.HasValue && Vec2.Distance(prev.Value.Position, pos) > maxSegment)
                {
                    Flush();
                }

                float alpha = WaveMath.CombinedAlpha(ring, bounces, travelled, lifeDistance) * path.StrengthMultiplier;
                var rp = new RunPoint(pos, alpha);
                current.Add(rp);
                prev = rp;
            }

            Flush();
            return runs;
        }
    }
}
