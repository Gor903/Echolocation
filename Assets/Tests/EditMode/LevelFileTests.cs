using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using EchoLocation.Core;

namespace EchoLocation.Tests
{
    // Every shipped world file in Assets/Resources/Levels parses, is listed
    // in levels.json, and is playable: things sit inside the room and the
    // player can walk from the spawn onto the exit.
    public class LevelFileTests
    {
        // Tuning.asset: playerRadius 0.3, waveSpeed 5 * lifeSeconds 1.5.
        private const float PlayerRadius = 0.3f;
        private const float LifeDistance = 7.5f;

        private static string LevelsDir
        {
            get
            {
                // Unity runs tests from the project root; the cloud .NET
                // harness sets ECHO_PROJECT_ROOT.
                string root = Environment.GetEnvironmentVariable("ECHO_PROJECT_ROOT") ?? Directory.GetCurrentDirectory();
                return Path.Combine(root, "Assets", "Resources", "Levels");
            }
        }

        private static List<string> LevelOrder()
        {
            var index = (Dictionary<string, object>)JsonLite.Parse(File.ReadAllText(Path.Combine(LevelsDir, "levels.json")));
            var result = new List<string>();
            foreach (var name in (List<object>)index["levels"]) result.Add((string)name);
            return result;
        }

        private static LevelData Load(string id) =>
            LevelParser.Parse(File.ReadAllText(Path.Combine(LevelsDir, id + ".json")), id);

        private static IEnumerable<string> ShippedLevels()
        {
            foreach (var path in Directory.GetFiles(LevelsDir, "*.json"))
            {
                string id = Path.GetFileNameWithoutExtension(path);
                if (id != "levels") yield return id;
            }
        }

        [Test]
        public void EveryLevelFile_IsListedInLevelsJson_AndEveryListedLevelExists()
        {
            var order = LevelOrder();
            Assert.GreaterOrEqual(order.Count, 3);
            CollectionAssert.AllItemsAreUnique(order);
            CollectionAssert.AreEquivalent(new List<string>(ShippedLevels()), order);
        }

        [Test]
        public void EveryLevel_ParsesAndPassesLevelCheck()
        {
            // Every broken level at once, not just the first.
            var all = new List<string>();
            foreach (var id in LevelOrder())
            {
                var level = Load(id);
                var problems = LevelCheck.Problems(level, PlayerRadius);
                if (problems.Count > 0) all.Add($"{id}: {string.Join("; ", problems)}");
                Assert.IsFalse(string.IsNullOrEmpty(level.Name), id);
                Assert.Greater(new Polygon(level.Room).SignedArea(), 0f, $"{id}: room must end up counter-clockwise");
            }
            Assert.IsEmpty(all, string.Join("\n", all));
        }

        [Test]
        public void FirstLevel_ExitIsSeenByTheVeryFirstWave()
        {
            var level = Load(LevelOrder()[0]);
            Assert.IsTrue(ExitVisibleFrom(level, level.Spawn), "level 1 teaches one wave = see the exit");
            Assert.AreEqual(1, level.ThreeStarWaves);
        }

        [Test]
        public void AroundTheCorner_ExitIsHiddenFromTheSpawn()
        {
            var level = Load("03-around-the-corner");
            Assert.IsFalse(ExitVisibleFrom(level, level.Spawn), "the exit must need a second wave from elsewhere");
        }

        [Test]
        public void Hotel_MatchesTheOldHotelLayout()
        {
            var level = Load("22-hotel");
            var hotel = HotelLayout.Default;
            Assert.AreEqual(hotel.Points.Length, level.Room.Length);
            for (int i = 0; i < hotel.Points.Length; i++)
            {
                Assert.AreEqual(hotel.Points[i].X, level.Room[i].X, 1e-4f, $"corner {i}");
                Assert.AreEqual(hotel.Points[i].Y, level.Room[i].Y, 1e-4f, $"corner {i}");
                Assert.AreEqual(hotel.EdgeReflectivity[i], level.RoomReflectivity[i], 1e-5f, $"wall {i}");
            }
            Assert.AreEqual(hotel.PlayerSpawn.X, level.Spawn.X, 1e-4f);
            Assert.AreEqual(hotel.PlayerSpawn.Y, level.Spawn.Y, 1e-4f);
        }

        [Test]
        public void EveryDoor_Matters_TheExitIsShutOffUntilItOpens()
        {
            int levelsWithDoors = 0;
            foreach (var id in LevelOrder())
            {
                var level = Load(id);
                if (level.Doors.Count == 0) continue;
                levelsWithDoors++;
                Assert.IsFalse(LevelCheck.ExitReachable(level, PlayerRadius, openDoors: false),
                    $"{id}: the exit can be reached without opening any door");
                Assert.IsFalse(ExitVisibleFrom(level, level.Spawn), $"{id}: the exit is in sight of the spawn");
            }
            Assert.GreaterOrEqual(levelsWithDoors, 3);
        }

        [Test]
        public void DangerLevels_SpawnIsNotTouchingRed()
        {
            foreach (var id in LevelOrder())
            {
                var level = Load(id);
                if (!level.RedKills) continue;
                for (int i = 0; i < level.Room.Length; i++)
                {
                    if (level.RoomReflectivity[i] > 0.01f) continue;
                    Assert.Greater(LevelCheck.DistanceToSegment(level.Spawn, level.Room[i], level.Room[(i + 1) % level.Room.Length]), 0.6f, id);
                }
                foreach (var o in level.Objects)
                {
                    if (o.Reflectivity != 0f) continue;
                    for (int i = 0; i < o.Points.Length; i++)
                        Assert.Greater(LevelCheck.DistanceToSegment(level.Spawn, o.Points[i], o.Points[(i + 1) % o.Points.Length]), 0.6f, id);
                }
            }
        }

        // Gor's plan (18 Dec): 40 levels in four packs of ten. 1-10 only
        // walls and furniture, no red; 11-20 plates/keys/doors, no red;
        // 21-30 red walls (deadly in every one, Gor 18 Dec); 31-40 sound sources and clock
        // doors.
        [Test]
        public void FortyLevels_InFourPacks()
        {
            var order = LevelOrder();
            Assert.AreEqual(40, order.Count);
            for (int i = 0; i < order.Count; i++)
            {
                var level = Load(order[i]);
                int pack = i / 10;
                bool hasRed = HasRed(level);
                bool hasDoorsOrPlates = level.Doors.Count > 0 || level.Plates.Count > 0 || level.Keys.Count > 0;
                bool hasSound = level.Sources.Count > 0 || level.Doors.Exists(d => d.Timed);
                string id = order[i];
                StringAssert.StartsWith((i + 1).ToString("00") + "-", id, "file names are numbered in play order");
                switch (pack)
                {
                    case 0:
                        Assert.IsFalse(hasRed || hasDoorsOrPlates || hasSound, $"{id}: the first pack is only about finding the exit");
                        break;
                    case 1:
                        Assert.IsTrue(level.Doors.Count > 0, $"{id}: pack 2 levels have doors");
                        Assert.IsFalse(hasRed || hasSound, id);
                        break;
                    case 2:
                        Assert.IsTrue(hasRed, $"{id}: pack 3 levels have red");
                        Assert.IsFalse(hasSound, id);
                        Assert.IsTrue(level.RedKills, $"{id}: red kills in every red level");
                        break;
                    default:
                        Assert.IsTrue(hasSound, $"{id}: pack 4 levels have sounds on a beat");
                        break;
                }
            }
        }

        private static bool HasRed(LevelData level)
        {
            foreach (var r in level.RoomReflectivity) if (r <= 0.01f) return true;
            foreach (var o in level.Objects) if (o.Reflectivity == 0f) return true;
            return false;
        }

        internal static bool ExitVisibleFrom(LevelData level, Vec2 from)
        {
            var sources = new List<SegmentSource> { new SegmentSource(level.Room, true, level.RoomReflectivity, 0) };
            foreach (var o in level.Objects) sources.Add(new SegmentSource(o.Points, false, null, (int)o.Kind));
            foreach (var d in level.Doors) sources.Add(new SegmentSource(d.Points, false, null, (int)LevelObjectKind.Door));
            var segments = RoomSegments.From(sources);
            var poly = Visibility.Compute(from, segments, LifeDistance, new List<VisibleInterval>());
            return Vec2.Distance(from, level.Exit.Center) <= LifeDistance && Visibility.IsVisible(poly, level.Exit.Center);
        }
    }
}
