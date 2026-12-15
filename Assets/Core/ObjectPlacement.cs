using System;
using System.Collections.Generic;

namespace EchoLocation.Core
{
    // Deterministic rejection-sampling placement of random, non-overlapping
    // object positions inside a room polygon, clear of the player spawn.
    public static class ObjectPlacement
    {
        public static Vec2[] Place(Polygon room, int count, float footprintRadius,
            Vec2 avoid, float avoidRadius, int seed, int maxAttempts = 2000)
        {
            var rng = new Random(seed);
            var (minX, minY, maxX, maxY) = Bounds(room);
            var placed = new List<Vec2>(count);

            int attempts = 0;
            while (placed.Count < count && attempts < maxAttempts)
            {
                attempts++;
                float x = minX + (float)rng.NextDouble() * (maxX - minX);
                float y = minY + (float)rng.NextDouble() * (maxY - minY);
                var candidate = new Vec2(x, y);

                if (!room.Contains(candidate)) continue;
                var (_, _, edgeDist) = room.ClosestEdge(candidate);
                if (edgeDist < footprintRadius) continue;
                if (Vec2.Distance(candidate, avoid) < avoidRadius) continue;

                bool overlaps = false;
                foreach (var other in placed)
                {
                    if (Vec2.Distance(candidate, other) < 2f * footprintRadius)
                    {
                        overlaps = true;
                        break;
                    }
                }
                if (overlaps) continue;

                placed.Add(candidate);
            }

            return placed.ToArray();
        }

        private static (float minX, float minY, float maxX, float maxY) Bounds(Polygon p)
        {
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            for (int i = 0; i < p.Count; i++)
            {
                var v = p[i];
                minX = Math.Min(minX, v.X);
                minY = Math.Min(minY, v.Y);
                maxX = Math.Max(maxX, v.X);
                maxY = Math.Max(maxY, v.Y);
            }
            return (minX, minY, maxX, maxY);
        }
    }
}
