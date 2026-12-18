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

            for (int i = 0; i < level.Keys.Count; i++)
                if (!room.Contains(level.Keys[i].Position)) problems.Add($"key {i + 1} is outside the room");
            for (int i = 0; i < level.Plates.Count; i++)
                if (!room.Contains(level.Plates[i].Center)) problems.Add($"plate {i + 1} is outside the room");
            for (int i = 0; i < level.Sources.Count; i++)
            {
                if (!room.Contains(level.Sources[i].Position)) problems.Add($"sound source {i + 1} is outside the room");
                foreach (var o in level.Objects)
                    if (new Polygon(o.Points).Contains(level.Sources[i].Position)) problems.Add($"sound source {i + 1} is inside an object");
            }
            for (int i = 0; i < level.Doors.Count; i++)
            {
                if (new Polygon(level.Doors[i].Points).Contains(level.Spawn)) problems.Add($"spawn is inside door {i + 1}");
                // A door may sink into the walls it closes off, so only its
                // middle has to be inside the room.
                if (!room.Contains(Centroid(level.Doors[i].Points))) problems.Add($"door {i + 1} is outside the room");
            }

            if (ClearanceAt(level, level.Spawn) < playerRadius)
                problems.Add($"spawn is closer than {playerRadius} m to a wall or object");

            if (problems.Count == 0 && !ExitReachable(level, playerRadius))
                problems.Add("the player can't walk from the spawn to the exit");

            return problems;
        }

        private static Vec2 Centroid(Vec2[] pts)
        {
            var sum = Vec2.Zero;
            foreach (var p in pts) sum = sum + p;
            return sum * (1f / pts.Length);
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

        // Can the player walk from the spawn onto the exit, picking up keys
        // and stepping on plates on the way (each opens its doors)?
        // openDoors false: with every door shut, as if keys/plates did nothing.
        public static bool ExitReachable(LevelData level, float playerRadius, bool openDoors = true, float step = 0.1f)
        {
            var open = new bool[level.Doors.Count];
            while (true)
            {
                var grid = Flood(level, playerRadius, open, step);
                if (grid.Reached(level.Exit.Contains)) return true;
                if (!openDoors) return false;

                bool changed = false;
                for (int d = 0; d < level.Doors.Count; d++)
                {
                    if (open[d]) continue;
                    var door = level.Doors[d];
                    bool opens = door.Timed
                        ? grid.Reached(p => DistanceToLoop(door.Points, p) <= playerRadius + 0.2f)
                        : door.Key != null
                        ? level.Keys.Exists(k => k.Id == door.Key && grid.Reached(p => Vec2.Distance(p, k.Position) <= KeyPickupRadius))
                        : level.Plates.Exists(pl => pl.Id == door.Plate && grid.Reached(pl.Contains));
                    if (opens)
                    {
                        open[d] = true;
                        changed = true;
                    }
                }
                if (!changed) return false;
            }
        }

        public static float DistanceToLoop(Vec2[] loop, Vec2 p) => ClearanceTo(loop, p);

        // How close the player's centre must come to a key to pick it up
        // (LevelRunner uses the same number).
        public const float KeyPickupRadius = 0.45f;

        private sealed class FloodResult
        {
            public List<Vec2> Cells = new List<Vec2>();

            public bool Reached(Func<Vec2, bool> where)
            {
                foreach (var c in Cells) if (where(c)) return true;
                return false;
            }
        }

        // Flood fill on a grid of player-centre positions. A cell is open
        // when it is inside the room, outside every object and closed door,
        // and at least playerRadius from every edge.
        private static FloodResult Flood(LevelData level, float playerRadius, bool[] doorOpen, float step)
        {
            var result = new FloodResult();
            var room = new Polygon(level.Room);
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            foreach (var p in level.Room)
            {
                minX = Math.Min(minX, p.X); minY = Math.Min(minY, p.Y);
                maxX = Math.Max(maxX, p.X); maxY = Math.Max(maxY, p.Y);
            }
            int nx = (int)Math.Ceiling((maxX - minX) / step) + 1;
            int ny = (int)Math.Ceiling((maxY - minY) / step) + 1;
            var solids = new List<Vec2[]>();
            foreach (var o in level.Objects) solids.Add(o.Points);
            for (int d = 0; d < level.Doors.Count; d++) if (!doorOpen[d]) solids.Add(level.Doors[d].Points);
            var solidPolys = new List<Polygon>();
            foreach (var sp in solids) solidPolys.Add(new Polygon(sp));

            Vec2 CellCentre(int ix, int iy) => new Vec2(minX + ix * step, minY + iy * step);

            bool Open(int ix, int iy)
            {
                var c = CellCentre(ix, iy);
                if (!room.Contains(c)) return false;
                foreach (var poly in solidPolys) if (poly.Contains(c)) return false;
                if (ClearanceTo(level.Room, c) < playerRadius) return false;
                foreach (var sp in solids) if (ClearanceTo(sp, c) < playerRadius) return false;
                return true;
            }

            int sx = (int)Math.Round((level.Spawn.X - minX) / step);
            int sy = (int)Math.Round((level.Spawn.Y - minY) / step);
            var state = new sbyte[nx * ny]; // 0 unknown, 1 open+seen, -1 blocked
            var queue = new Queue<(int, int)>();
            if (sx < 0 || sy < 0 || sx >= nx || sy >= ny || !Open(sx, sy)) return result;
            state[sy * nx + sx] = 1;
            queue.Enqueue((sx, sy));

            while (queue.Count > 0)
            {
                var (x, y) = queue.Dequeue();
                result.Cells.Add(CellCentre(x, y));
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
            return result;
        }
    }
}
