using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using EchoLocation.Core;

namespace EchoLocation.Tests
{
    // The downloadable packs in cloud/levels (served from the repo's main
    // branch): the index parses, every file it lists is there and passes
    // the same checks the game runs before it installs a pack, and doors
    // matter as in the shipped levels.
    public class CloudLevelFileTests
    {
        private const float PlayerRadius = 0.3f;

        private static string Root =>
            Environment.GetEnvironmentVariable("ECHO_PROJECT_ROOT") ?? Directory.GetCurrentDirectory();

        private static string CloudDir => Path.Combine(Root, "cloud", "levels");

        private static List<string> ShippedIds()
        {
            var index = (Dictionary<string, object>)JsonLite.Parse(File.ReadAllText(Path.Combine(Root, "Assets", "Resources", "Levels", "levels.json")));
            var result = new List<string>();
            foreach (var name in (List<object>)index["levels"]) result.Add((string)name);
            return result;
        }

        private static List<CloudPack> Packs() =>
            CloudIndex.Parse(File.ReadAllText(Path.Combine(CloudDir, "packs.json")), "cloud/levels/packs.json");

        [Test]
        public void EveryPack_PassesTheInstallChecks()
        {
            var taken = new HashSet<string>(ShippedIds());
            var all = new List<string>();
            foreach (var pack in Packs())
            {
                Assert.LessOrEqual(pack.Format, LevelData.FormatVersion, pack.Id);
                var files = new Dictionary<string, string>();
                foreach (var id in pack.Levels)
                {
                    string path = Path.Combine(CloudDir, id + ".json");
                    if (File.Exists(path)) files[id] = File.ReadAllText(path);
                }
                all.AddRange(CloudPlan.Problems(pack, files, taken, PlayerRadius));
                foreach (var id in pack.Levels) taken.Add(id);
            }
            Assert.IsEmpty(all, string.Join("\n", all));
        }

        [Test]
        public void EveryFileInTheFolder_IsListed()
        {
            var listed = new HashSet<string>();
            foreach (var pack in Packs()) listed.UnionWith(pack.Levels);
            foreach (var path in Directory.GetFiles(CloudDir, "*.json"))
            {
                string id = Path.GetFileNameWithoutExtension(path);
                if (id == "index" || id == "packs") continue;
                Assert.IsTrue(listed.Contains(id), $"cloud/levels/{id}.json is not in packs.json");
            }
        }

        // Builds from before paid packs read index.json with the old rules
        // (every pack has levels); it must keep parsing and keep its packs.
        [Test]
        public void OldIndex_StillParses_AndItsPacksComeFirstInPacksJson()
        {
            var old = CloudIndex.Parse(File.ReadAllText(Path.Combine(CloudDir, "index.json")), "cloud/levels/index.json");
            var packs = Packs();
            for (int i = 0; i < old.Count; i++)
            {
                Assert.IsNotEmpty(old[i].Levels, $"{old[i].Id}: old builds refuse a pack with no levels");
                Assert.AreEqual(old[i].Id, packs[i].Id, "same pack order in both lists");
            }
        }

        [Test]
        public void PaidPacks_HaveTheirOwnProduct()
        {
            var products = new HashSet<string>();
            foreach (var pack in Packs())
            {
                if (pack.Product == null) continue;
                Assert.IsTrue(products.Add(pack.Product), $"{pack.Product} sells two packs");
            }
        }

        [Test]
        public void Levels_AreNumberedOnFromTheShippedOnes()
        {
            int number = ShippedIds().Count;
            foreach (var pack in Packs())
                foreach (var id in pack.Levels)
                {
                    number++;
                    StringAssert.StartsWith($"{number:00}-", id, "file names carry their level number");
                }
        }

        [Test]
        public void EveryDoor_Matters()
        {
            foreach (var pack in Packs())
                foreach (var id in pack.Levels)
                {
                    var level = LevelParser.Parse(File.ReadAllText(Path.Combine(CloudDir, id + ".json")), id);
                    if (level.Doors.Count == 0) continue;
                    Assert.IsFalse(LevelCheck.ExitReachable(level, PlayerRadius, openDoors: false), $"{id}: exit reachable with doors shut");
                    Assert.IsFalse(LevelFileTests.ExitVisibleFrom(level, level.Spawn), $"{id}: exit in sight of the spawn");
                }
        }
    }
}
