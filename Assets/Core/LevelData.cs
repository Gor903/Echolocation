using System;
using System.Collections.Generic;
using System.Globalization;

namespace EchoLocation.Core
{
    // What a level object is. The number is also its material id
    // (EchoAudio's tables: 0 = wall, 1..5 = Box, Table, Pillar, Chair,
    // Shelf), which picks its reveal colour, echo pitch and default
    // reflectivity.
    public enum LevelObjectKind { Wall = 0, Box = 1, Table = 2, Pillar = 3, Chair = 4, Shelf = 5, Door = 6 }

    // One solid thing inside the room: furniture, or an inner wall.
    public sealed class LevelObject
    {
        public LevelObjectKind Kind;
        // World-space outline, counter-clockwise.
        public Vec2[] Points;
        // null = the kind's own default; 0 = silent (red, never echoes).
        public float? Reflectivity;
    }

    // A key on the floor. Walking over it picks it up; it opens every door
    // with the same Id.
    public sealed class LevelKey
    {
        public string Id;
        public Vec2 Position;
    }

    // A pressure plate: a square on the floor. Stepping on it opens every
    // door that names it. Seconds 0 = it stays open for good; otherwise the
    // doors close again that many seconds after the player steps off.
    public sealed class LevelPlate
    {
        public string Id;
        public Vec2 Center;
        public float Size;
        public float Seconds;

        public bool Contains(Vec2 p) =>
            Math.Abs(p.X - Center.X) <= Size * 0.5f && Math.Abs(p.Y - Center.Y) <= Size * 0.5f;
    }

    // A door: a solid block (like an object) that blocks the player and
    // the wave until it opens - by a key (Key), a plate (Plate), or on its
    // own on a beat (Every > 0: open for OpenSeconds out of every Every
    // seconds, starting Offset seconds into the level; a bell rings as it
    // opens).
    public sealed class LevelDoor
    {
        public Vec2[] Points; // counter-clockwise
        public string Key;
        public string Plate;
        public float Every;
        public float OpenSeconds;
        public float Offset;

        public bool Timed => Every > 0f;

        // Is a timed door open this many seconds into the level?
        public bool OpenAt(float levelTime) => Schedule.InWindow(levelTime, Every, Offset, OpenSeconds);
    }

    // What a sound source sounds like. Each has its own pitch and colour.
    public enum SourceSound { Drip, Bell, Tick, Hum }

    // A sound source: something in the room that makes a noise on a
    // schedule (every Every seconds, the first one Offset seconds into the
    // level). Each sound sends out a wave from where it is, so walls near
    // it light up as if the player had sent one there - for free.
    public sealed class LevelSource
    {
        public Vec2 Position;
        public SourceSound Sound;
        public float Every;
        public float Offset;

        // How many times it has sounded by levelTime (0 before Offset).
        public int CountAt(float levelTime) => Schedule.Count(levelTime, Every, Offset);
    }

    public static class Schedule
    {
        // Number of beats at Offset, Offset + Every, ... up to and including t.
        public static int Count(float t, float every, float offset)
        {
            if (every <= 0f || t < offset) return 0;
            return (int)Math.Floor((t - offset) / every) + 1;
        }

        // True during the first `length` seconds after each beat.
        public static bool InWindow(float t, float every, float offset, float length)
        {
            if (every <= 0f || t < offset) return false;
            float since = (t - offset) % every;
            return since < length;
        }
    }

    // The win point: an axis-aligned square the player walks onto.
    public sealed class LevelExit
    {
        public Vec2 Center;
        public float Size;

        public bool Contains(Vec2 p) =>
            Math.Abs(p.X - Center.X) <= Size * 0.5f && Math.Abs(p.Y - Center.Y) <= Size * 0.5f;
    }

    // One level, read from a world file (Assets/Resources/Levels/*.json,
    // format described in docs/LEVELS.md). Engine-free: RoomBuilder turns
    // it into colliders and segments.
    public sealed class LevelData
    {
        public const int FormatVersion = 1;

        public string Id;
        public string Name;
        public string Hint;
        // Room outline, counter-clockwise. RoomReflectivity[i] belongs to
        // the wall from Room[i] to Room[i + 1].
        public Vec2[] Room;
        public float[] RoomReflectivity;
        public List<LevelObject> Objects = new List<LevelObject>();
        public List<LevelKey> Keys = new List<LevelKey>();
        public List<LevelPlate> Plates = new List<LevelPlate>();
        public List<LevelDoor> Doors = new List<LevelDoor>();
        public List<LevelSource> Sources = new List<LevelSource>();
        // Danger stage: touching a red (silent) wall or object kills.
        public bool RedKills;
        public Vec2 Spawn;
        public LevelExit Exit;
        // Waves allowed for 3 and for 2 stars; more than TwoStarWaves = 1 star.
        public int ThreeStarWaves;
        public int TwoStarWaves;

        public int StarsFor(int wavesUsed) => LevelScore.Stars(wavesUsed, ThreeStarWaves, TwoStarWaves);

        // Default footprint (width, height) of each kind when a file gives
        // only "at". Same sizes the random furniture used before levels.
        public static (float w, float h) DefaultSize(LevelObjectKind kind)
        {
            switch (kind)
            {
                case LevelObjectKind.Table: return (1.0f, 0.6f);
                case LevelObjectKind.Pillar: return (0.7f, 0.7f);
                case LevelObjectKind.Chair: return (0.4f, 0.4f);
                case LevelObjectKind.Shelf: return (1.2f, 0.3f);
                case LevelObjectKind.Box: return (0.6f, 0.6f);
                default: return (0f, 0f); // a wall needs an explicit size
            }
        }
    }

    public static class LevelScore
    {
        public static int Stars(int wavesUsed, int threeStarWaves, int twoStarWaves)
        {
            if (wavesUsed <= threeStarWaves) return 3;
            if (wavesUsed <= twoStarWaves) return 2;
            return 1;
        }
    }

    public sealed class LevelFormatException : Exception
    {
        public LevelFormatException(string message) : base(message) { }
    }

    // Reads a world file into LevelData. Errors name the level and the
    // field, so a typo in a hand-edited file says where it is.
    public static class LevelParser
    {
        public const float SilentReflectivity = 0f;

        public static LevelData Parse(string json, string id = "level")
        {
            object root;
            try
            {
                root = JsonLite.Parse(json);
            }
            catch (JsonParseException e)
            {
                throw new LevelFormatException($"{id}: {e.Message}");
            }

            var obj = root as Dictionary<string, object>;
            if (obj == null) throw new LevelFormatException($"{id}: the file must be one {{ ... }} object");

            var level = new LevelData { Id = id };
            int format = (int)Number(obj, "format", id, required: false, fallback: LevelData.FormatVersion);
            if (format > LevelData.FormatVersion)
                throw new LevelFormatException($"{id}: format {format} is newer than this game understands ({LevelData.FormatVersion})");

            level.Name = Text(obj, "name", id) ?? id;
            level.Hint = Text(obj, "hint", id) ?? "";

            ParseRoom(obj, level, id);
            level.Spawn = Point(Required(obj, "spawn", id), $"{id}: spawn");
            ParseExit(obj, level, id);
            ParseObjects(obj, level, id);
            ParseKeysPlatesDoors(obj, level, id);
            ParseSources(obj, level, id);
            ParseStars(obj, level, id);
            if (obj.TryGetValue("redKills", out var redKills) && redKills != null)
            {
                if (!(redKills is bool b)) throw new LevelFormatException($"{id}: redKills must be true or false");
                level.RedKills = b;
            }
            return level;
        }

        private static void ParseRoom(Dictionary<string, object> obj, LevelData level, string id)
        {
            var list = Required(obj, "room", id) as List<object>;
            if (list == null || list.Count < 3)
                throw new LevelFormatException($"{id}: room must be a list of at least 3 corners, like [[0,0],[4,0],[4,3]]");

            var points = new Vec2[list.Count];
            var reflectivity = new float[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                string where = $"{id}: room corner {i + 1}";
                var corner = list[i] as List<object>;
                if (corner == null || corner.Count < 2 || corner.Count > 3)
                    throw new LevelFormatException($"{where} must be [x, y] or [x, y, wall type]");
                points[i] = new Vec2(ToFloat(corner[0], where), ToFloat(corner[1], where));
                reflectivity[i] = corner.Count == 3 ? Surface(corner[2], where) ?? 1f : 1f;
            }

            // Walls must run counter-clockwise (the room's inside on their
            // left). Accept either winding and fix it here, carrying each
            // wall's type with it.
            if (new Polygon(points).SignedArea() < 0f)
            {
                int n = points.Length;
                var p2 = new Vec2[n];
                var r2 = new float[n];
                for (int k = 0; k < n; k++)
                {
                    p2[k] = points[n - 1 - k];
                    r2[k] = reflectivity[((n - 2 - k) % n + n) % n];
                }
                points = p2;
                reflectivity = r2;
            }

            level.Room = points;
            level.RoomReflectivity = reflectivity;
        }

        private static void ParseExit(Dictionary<string, object> obj, LevelData level, string id)
        {
            var exit = Required(obj, "exit", id);
            if (exit is List<object>)
            {
                level.Exit = new LevelExit { Center = Point(exit, $"{id}: exit"), Size = 0.8f };
                return;
            }
            var e = exit as Dictionary<string, object>;
            if (e == null) throw new LevelFormatException($"{id}: exit must be [x, y] or {{ \"at\": [x, y], \"size\": 0.8 }}");
            level.Exit = new LevelExit
            {
                Center = Point(Required(e, "at", $"{id}: exit"), $"{id}: exit.at"),
                Size = Number(e, "size", $"{id}: exit", required: false, fallback: 0.8f),
            };
            if (level.Exit.Size <= 0f) throw new LevelFormatException($"{id}: exit.size must be above 0");
        }

        private static void ParseObjects(Dictionary<string, object> obj, LevelData level, string id)
        {
            if (!obj.TryGetValue("objects", out var raw) || raw == null) return;
            var list = raw as List<object>;
            if (list == null) throw new LevelFormatException($"{id}: objects must be a list [ ... ]");

            for (int i = 0; i < list.Count; i++)
            {
                string where = $"{id}: object {i + 1}";
                var o = list[i] as Dictionary<string, object>;
                if (o == null) throw new LevelFormatException($"{where} must be {{ ... }}");

                string kindName = Text(o, "kind", where) ?? "box";
                if (kindName.Equals("door", StringComparison.OrdinalIgnoreCase))
                    throw new LevelFormatException($"{where}: doors go in \"doors\", not \"objects\"");
                if (kindName.Length == 0 || char.IsDigit(kindName[0]) || !Enum.TryParse(kindName, ignoreCase: true, out LevelObjectKind kind) || !Enum.IsDefined(typeof(LevelObjectKind), kind))
                    throw new LevelFormatException($"{where}: unknown kind \"{kindName}\" (use wall, box, table, pillar, chair or shelf)");

                var points = Shape(o, kind, where);

                float? reflectivity = null;
                if (o.TryGetValue("type", out var type) && type != null) reflectivity = Surface(type, where);

                level.Objects.Add(new LevelObject { Kind = kind, Points = points, Reflectivity = reflectivity });
            }
        }

        // "points": [[x,y],...] or "at": [x,y] + "size": [w,h] (size
        // optional when the kind has a default).
        private static Vec2[] Shape(Dictionary<string, object> o, LevelObjectKind kind, string where)
        {
            if (o.TryGetValue("points", out var rawPoints))
            {
                var pl = rawPoints as List<object>;
                if (pl == null || pl.Count < 3) throw new LevelFormatException($"{where}: points must list at least 3 corners");
                var points = new Vec2[pl.Count];
                for (int k = 0; k < pl.Count; k++) points[k] = Point(pl[k], $"{where}: point {k + 1}");
                if (new Polygon(points).SignedArea() < 0f) Array.Reverse(points);
                return points;
            }

            var at = Point(Required(o, "at", where), $"{where}: at");
            var (w, h) = LevelData.DefaultSize(kind);
            if (o.TryGetValue("size", out var rawSize))
            {
                var size = Point(rawSize, $"{where}: size");
                w = size.X;
                h = size.Y;
            }
            if (w <= 0f || h <= 0f) throw new LevelFormatException($"{where}: needs \"size\": [width, height] above 0");
            return new[]
            {
                new Vec2(at.X - w / 2, at.Y - h / 2), new Vec2(at.X + w / 2, at.Y - h / 2),
                new Vec2(at.X + w / 2, at.Y + h / 2), new Vec2(at.X - w / 2, at.Y + h / 2),
            };
        }

        private static List<object> OptionalList(Dictionary<string, object> obj, string key, string id)
        {
            if (!obj.TryGetValue(key, out var raw) || raw == null) return new List<object>();
            if (raw is List<object> list) return list;
            throw new LevelFormatException($"{id}: {key} must be a list [ ... ]");
        }

        private static void ParseKeysPlatesDoors(Dictionary<string, object> obj, LevelData level, string id)
        {
            var keys = OptionalList(obj, "keys", id);
            for (int i = 0; i < keys.Count; i++)
            {
                string where = $"{id}: key {i + 1}";
                var k = keys[i] as Dictionary<string, object> ?? throw new LevelFormatException($"{where} must be {{ ... }}");
                level.Keys.Add(new LevelKey
                {
                    Id = Text(k, "id", where) ?? "key",
                    Position = Point(Required(k, "at", where), $"{where}: at"),
                });
            }

            var plates = OptionalList(obj, "plates", id);
            for (int i = 0; i < plates.Count; i++)
            {
                string where = $"{id}: plate {i + 1}";
                var p = plates[i] as Dictionary<string, object> ?? throw new LevelFormatException($"{where} must be {{ ... }}");
                var plate = new LevelPlate
                {
                    Id = Text(p, "id", where) ?? throw new LevelFormatException($"{where}: \"id\" is missing"),
                    Center = Point(Required(p, "at", where), $"{where}: at"),
                    Size = Number(p, "size", where, required: false, fallback: 0.8f),
                    Seconds = Number(p, "seconds", where, required: false, fallback: 0f),
                };
                if (plate.Size <= 0f || plate.Seconds < 0f) throw new LevelFormatException($"{where}: size must be above 0 and seconds 0 or more");
                foreach (var other in level.Plates)
                    if (other.Id == plate.Id) throw new LevelFormatException($"{where}: id \"{plate.Id}\" is used twice");
                level.Plates.Add(plate);
            }

            var doors = OptionalList(obj, "doors", id);
            for (int i = 0; i < doors.Count; i++)
            {
                string where = $"{id}: door {i + 1}";
                var d = doors[i] as Dictionary<string, object> ?? throw new LevelFormatException($"{where} must be {{ ... }}");
                var door = new LevelDoor
                {
                    Points = Shape(d, LevelObjectKind.Door, where),
                    Key = Text(d, "key", where),
                    Plate = Text(d, "plate", where),
                    Every = Number(d, "every", where, required: false, fallback: 0f),
                    OpenSeconds = Number(d, "open", where, required: false, fallback: 0f),
                    Offset = Number(d, "offset", where, required: false, fallback: 0f),
                };
                int ways = (door.Key != null ? 1 : 0) + (door.Plate != null ? 1 : 0) + (door.Timed ? 1 : 0);
                if (ways != 1)
                    throw new LevelFormatException($"{where}: needs one of \"key\", \"plate\" or \"every\" (exactly one)");
                if (door.Every < 0f || door.Offset < 0f)
                    throw new LevelFormatException($"{where}: every and offset must be 0 or more");
                if (door.Timed && (door.OpenSeconds < 1f || door.OpenSeconds >= door.Every))
                    throw new LevelFormatException($"{where}: \"open\" must be at least 1 and shorter than \"every\"");
                if (door.Key != null && !level.Keys.Exists(k => k.Id == door.Key))
                    throw new LevelFormatException($"{where}: no key with id \"{door.Key}\"");
                if (door.Plate != null && !level.Plates.Exists(p => p.Id == door.Plate))
                    throw new LevelFormatException($"{where}: no plate with id \"{door.Plate}\"");
                level.Doors.Add(door);
            }
        }

        private static void ParseSources(Dictionary<string, object> obj, LevelData level, string id)
        {
            var sources = OptionalList(obj, "sources", id);
            for (int i = 0; i < sources.Count; i++)
            {
                string where = $"{id}: source {i + 1}";
                var s = sources[i] as Dictionary<string, object> ?? throw new LevelFormatException($"{where} must be {{ ... }}");
                string soundName = Text(s, "sound", where) ?? "drip";
                if (soundName.Length == 0 || char.IsDigit(soundName[0]) || !Enum.TryParse(soundName, ignoreCase: true, out SourceSound sound) || !Enum.IsDefined(typeof(SourceSound), sound))
                    throw new LevelFormatException($"{where}: unknown sound \"{soundName}\" (use drip, bell, tick or hum)");
                var source = new LevelSource
                {
                    Position = Point(Required(s, "at", where), $"{where}: at"),
                    Sound = sound,
                    Every = Number(s, "every", where, required: false, fallback: 3f),
                    Offset = Number(s, "offset", where, required: false, fallback: 0f),
                };
                // Waves from one source must not pile up on each other (a
                // wave lives 1.5 s; the reveal memory has 8 slots).
                if (source.Every < 2f) throw new LevelFormatException($"{where}: every must be 2 seconds or more");
                if (source.Offset < 0f) throw new LevelFormatException($"{where}: offset must be 0 or more");
                level.Sources.Add(source);
            }
        }

        private static void ParseStars(Dictionary<string, object> obj, LevelData level, string id)
        {
            level.ThreeStarWaves = 3;
            level.TwoStarWaves = 6;
            if (!obj.TryGetValue("stars", out var raw) || raw == null) return;
            var s = raw as Dictionary<string, object>;
            if (s == null) throw new LevelFormatException($"{id}: stars must be {{ \"three\": 2, \"two\": 4 }}");
            level.ThreeStarWaves = (int)Number(s, "three", $"{id}: stars", required: true, fallback: 0);
            level.TwoStarWaves = (int)Number(s, "two", $"{id}: stars", required: true, fallback: 0);
            if (level.ThreeStarWaves < 1 || level.TwoStarWaves < level.ThreeStarWaves)
                throw new LevelFormatException($"{id}: stars needs 1 <= three <= two");
        }

        // "echo" (default), "silent" (red, reflectivity 0) or a number 0..1.
        // "echo" gives null: the surface's own default.
        private static float? Surface(object value, string where)
        {
            switch (value)
            {
                case double d:
                    if (d < 0 || d > 1) throw new LevelFormatException($"{where}: reflectivity {d} must be from 0 to 1");
                    return (float)d;
                case string s when s.Equals("silent", StringComparison.OrdinalIgnoreCase):
                    return SilentReflectivity;
                case string s when s.Equals("echo", StringComparison.OrdinalIgnoreCase):
                    return null;
                default:
                    throw new LevelFormatException($"{where}: wall type must be \"echo\", \"silent\" or a number 0..1, not {Describe(value)}");
            }
        }

        private static object Required(Dictionary<string, object> obj, string key, string where)
        {
            if (!obj.TryGetValue(key, out var value) || value == null)
                throw new LevelFormatException($"{where}: \"{key}\" is missing");
            return value;
        }

        private static string Text(Dictionary<string, object> obj, string key, string where)
        {
            if (!obj.TryGetValue(key, out var value) || value == null) return null;
            if (value is string s) return s;
            throw new LevelFormatException($"{where}: \"{key}\" must be text in quotes");
        }

        private static float Number(Dictionary<string, object> obj, string key, string where, bool required, float fallback)
        {
            if (!obj.TryGetValue(key, out var value) || value == null)
            {
                if (required) throw new LevelFormatException($"{where}: \"{key}\" is missing");
                return fallback;
            }
            return ToFloat(value, $"{where}: {key}");
        }

        private static Vec2 Point(object value, string where)
        {
            var list = value as List<object>;
            if (list == null || list.Count != 2) throw new LevelFormatException($"{where} must be [x, y]");
            return new Vec2(ToFloat(list[0], where), ToFloat(list[1], where));
        }

        private static float ToFloat(object value, string where)
        {
            if (value is double d) return (float)d;
            throw new LevelFormatException($"{where}: expected a number, found {Describe(value)}");
        }

        private static string Describe(object value) => value switch
        {
            null => "null",
            string s => $"\"{s}\"",
            double d => d.ToString(CultureInfo.InvariantCulture),
            _ => value.GetType().Name,
        };
    }
}
