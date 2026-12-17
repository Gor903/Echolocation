using System;
using System.Collections.Generic;

namespace EchoLocation.Core
{
    // Sanity checks for a level: everything sits inside the room, and the
    // player (a circle of playerRadius) can walk from the spawn onto the
    // exit. Used by the level tests so a broken world file fails in CI
    // instead of in a playtest.
    public static class LevelCheck
    {
        public static List<string> Problems(LevelData level, float playerRadius)
        {
            var problems = new List<string>();
            var room = new Polygon(level.Room);
            if (!room.IsSimple()) problems.Add("room walls cross each other");

            if (!room.Contains(level.Spawn)) problems.Add("spawn is outside the room");
            if (!room.Contains(level.Exit.Center)) problems.Add("exit is outside the room");
            if (level.Exit.Contains(level.Spawn)) problems.Add("spawn is on the exit (the level would end at once)");

            for (int i = 0; i < level.Objects.Count; i++)
            {
                var o = level.Objects[i];
                foreach (var p in o.Points)
                {
                    if (!room.Contains(p))
                    {
                        problems.Add($"object {i + 1} ({o.Kind}) pokes outside the room");
                        break;
                    }
                }
                var poly = new Polygon(o.Points);
                if (poly.Contains(level.Spawn)) problems.Add($"spawn is inside object {i + 1}");
                if (poly.Contains(level.Exit.Center)) problems.Add($"exit is inside object {i + 1}");
            }

            if (ClearanceAt(level, level.Spawn) < playerRadius)
                problems.Add($"spawn is closer than {playerRadius} m to a wall or object");

            if (problems.Count == 0 && !ExitReachable(level, playerRadius))
                problems.Add("the player can't walk from the spawn to the exit");

            return problems;
        }

        // Distance from p to the nearest wall or object edge.
        public static float ClearanceAt(LevelData level, Vec2 p)
        {
            float best = float.MaxValue;
            best = Math.Min(best, ClearanceTo(level.Room, p));
            foreach (var o in level.Objects) best = Math.Min(best, ClearanceTo(o.Points, p));
            return best;
        }

        private static float ClearanceTo(Vec2[] loop, Vec2 p)
        {
            float best = float.MaxValue;
            for (int i = 0; i < loop.Length; i++)
            {
                best = Math.Min(best, DistanceToSegment(p, loop[i], loop[(i + 1) % loop.Length]));
            }
            return best;
        }

        public static float DistanceToSegment(Vec2 p, Vec2 a, Vec2 b)
        {
            var ab = b - a;
            float len2 = Vec2.Dot(ab, ab);
            float t = len2 < 1e-12f ? 0f : Math.Clamp(Vec2.Dot(p - a, ab) / len2, 0f, 1f);
            return Vec2.Distance(p, a + ab * t);
        }

        // Flood fill on a grid of player-centre positions. A cell is open
        // when it is inside the room, outside every object and at least
        // playerRadius from every edge.
        public static bool ExitReachable(LevelData level, float playerRadius, float step = 0.1f)
        {
            var room = new Polygon(level.Room);
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            foreach (var p in level.Room)
            {
                minX = Math.Min(minX, p.X); minY = Math.Min(minY, p.Y);
                maxX = Math.Max(maxX, p.X); maxY = Math.Max(maxY, p.Y);
            }
            int nx = (int)Math.Ceiling((maxX - minX) / step) + 1;
            int ny = (int)Math.Ceiling((maxY - minY) / step) + 1;
            var objectPolys = new List<Polygon>();
            foreach (var o in level.Objects) objectPolys.Add(new Polygon(o.Points));

            Vec2 CellCentre(int ix, int iy) => new Vec2(minX + ix * step, minY + iy * step);

            bool Open(int ix, int iy)
            {
                var c = CellCentre(ix, iy);
                if (!room.Contains(c)) return false;
                foreach (var poly in objectPolys) if (poly.Contains(c)) return false;
                return ClearanceAt(level, c) >= playerRadius;
            }

            int sx = (int)Math.Round((level.Spawn.X - minX) / step);
            int sy = (int)Math.Round((level.Spawn.Y - minY) / step);
            var state = new sbyte[nx * ny]; // 0 unknown, 1 open+seen, -1 blocked
            var queue = new Queue<(int, int)>();
            if (sx < 0 || sy < 0 || sx >= nx || sy >= ny || !Open(sx, sy)) return false;
            state[sy * nx + sx] = 1;
            queue.Enqueue((sx, sy));

            while (queue.Count > 0)
            {
                var (x, y) = queue.Dequeue();
                if (level.Exit.Contains(CellCentre(x, y))) return true;
                for (int d = 0; d < 4; d++)
                {
                    int ax = x + (d == 0 ? 1 : d == 1 ? -1 : 0);
                    int ay = y + (d == 2 ? 1 : d == 3 ? -1 : 0);
                    if (ax < 0 || ay < 0 || ax >= nx || ay >= ny) continue;
                    int idx = ay * nx + ax;
                    if (state[idx] != 0) continue;
                    if (Open(ax, ay))
                    {
                        state[idx] = 1;
                        queue.Enqueue((ax, ay));
                    }
                    else
                    {
                        state[idx] = -1;
                    }
                }
            }
            return false;
        }
    }
}
