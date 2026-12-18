using System.Collections.Generic;
using NUnit.Framework;
using EchoLocation.Core;

namespace EchoLocation.Tests
{
    // The rules for downloaded level packs (Core.CloudPacks).
    public class CloudPacksTests
    {
        private static CloudPack Pack(string id, int version, params string[] levels) =>
            new CloudPack { Id = id, Version = version, Levels = new List<string>(levels) };

        private const string GoodLevel = "{ \"name\": \"T\", \"room\": [[-3,-3],[3,-3],[3,3],[-3,3]], \"spawn\": [-2,0], \"exit\": [2,0] }";

        [Test]
        public void Index_ParsesPacksInOrder_AndRoundTrips()
        {
            var packs = CloudIndex.Parse("// c\n{ \"format\": 1, \"packs\": [ { \"id\": \"a\", \"version\": 2, \"levels\": [\"41-x\", \"42-y\"] }, { \"id\": \"b\", \"levels\": [\"81-z\"], } ] }");
            Assert.AreEqual(2, packs.Count);
            Assert.AreEqual("a", packs[0].Id);
            Assert.AreEqual(2, packs[0].Version);
            Assert.AreEqual(1, packs[1].Version);
            CollectionAssert.AreEqual(new[] { "41-x", "42-y" }, packs[0].Levels);

            var again = CloudIndex.Parse(CloudIndex.Write(packs));
            Assert.AreEqual(2, again.Count);
            Assert.AreEqual(2, again[0].Version);
            CollectionAssert.AreEqual(packs[1].Levels, again[1].Levels);
        }

        [TestCase("../evil")]
        [TestCase("Upper")]
        [TestCase("a/b")]
        [TestCase("")]
        public void Index_RefusesUnsafeLevelNames(string name)
        {
            Assert.Throws<LevelFormatException>(() =>
                CloudIndex.Parse("{ \"packs\": [ { \"id\": \"a\", \"levels\": [\"" + name + "\"] } ] }"));
        }

        [Test]
        public void Index_RefusesTheSameLevelTwice()
        {
            Assert.Throws<LevelFormatException>(() =>
                CloudIndex.Parse("{ \"packs\": [ { \"id\": \"a\", \"levels\": [\"x\"] }, { \"id\": \"b\", \"levels\": [\"x\"] } ] }"));
        }

        [Test]
        public void NextPack_OnlyWhenTheEndIsReached_AndOneAtATime()
        {
            var remote = new List<CloudPack> { Pack("a", 1, "41"), Pack("b", 1, "81") };
            var none = new List<CloudPack>();

            Assert.IsEmpty(CloudPlan.ToFetch(remote, none, reachedEnd: false, out _), "not at level 40 yet");

            var first = CloudPlan.ToFetch(remote, none, reachedEnd: true, out _);
            Assert.AreEqual(1, first.Count, "41-80 only, not 81-120 too");
            Assert.AreEqual("a", first[0].Id);

            var second = CloudPlan.ToFetch(remote, new List<CloudPack> { Pack("a", 1, "41") }, reachedEnd: true, out _);
            Assert.AreEqual("b", second[0].Id, "after 80: 81-120");

            Assert.IsEmpty(CloudPlan.ToFetch(remote, remote, reachedEnd: true, out bool needsUpdate));
            Assert.IsFalse(needsUpdate);
        }

        [Test]
        public void NewerVersionOfAnOwnedPack_IsFetched_EvenBeforeTheEnd()
        {
            var remote = new List<CloudPack> { Pack("a", 2, "41", "42") };
            var fetch = CloudPlan.ToFetch(remote, new List<CloudPack> { Pack("a", 1, "41") }, reachedEnd: false, out _);
            Assert.AreEqual(1, fetch.Count);
            Assert.AreEqual(2, fetch[0].Version);
        }

        [Test]
        public void PackNeedingANewerFormat_IsLeftForAStoreUpdate()
        {
            var pack = Pack("a", 1, "41");
            pack.Format = LevelData.FormatVersion + 1;
            Assert.IsEmpty(CloudPlan.ToFetch(new List<CloudPack> { pack }, new List<CloudPack>(), true, out bool needsUpdate));
            Assert.IsTrue(needsUpdate);
        }

        [Test]
        public void Problems_BrokenMissingOrTakenLevels_FailThePack()
        {
            var pack = Pack("a", 1, "41-ok", "42-broken", "43-missing", "01-first-echo");
            var files = new Dictionary<string, string>
            {
                { "41-ok", GoodLevel },
                { "42-broken", "{ \"name\": " },
                { "01-first-echo", GoodLevel },
            };
            var problems = CloudPlan.Problems(pack, files, new HashSet<string> { "01-first-echo" }, 0.3f);
            Assert.AreEqual(3, problems.Count, string.Join("\n", problems));

            Assert.IsEmpty(CloudPlan.Problems(Pack("a", 1, "41-ok"), files, new HashSet<string>(), 0.3f));
        }

        [Test]
        public void Merge_KeepsIndexOrder_AndNeverDropsOwnedPacks()
        {
            var remote = new List<CloudPack> { Pack("a", 1, "41"), Pack("b", 1, "81") };
            var installed = new List<CloudPack> { Pack("old", 1, "x") , Pack("a", 1, "41") };
            var merged = CloudPlan.Merge(remote, installed, Pack("b", 1, "81"));
            CollectionAssert.AreEqual(new[] { "a", "b", "old" }, merged.ConvertAll(p => p.Id));
        }
    }
}
