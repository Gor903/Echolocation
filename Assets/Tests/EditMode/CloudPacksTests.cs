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
        public void MoreLevels_FetchesEveryNewPack_InOrder()
        {
            var remote = new List<CloudPack> { Pack("a", 1, "41"), Pack("b", 1, "81") };
            var none = new List<CloudPack>();

            Assert.IsEmpty(CloudPlan.ToFetch(remote, none, fetchNew: false, out _), "only updates without fetchNew");

            var all = CloudPlan.ToFetch(remote, none, fetchNew: true, out _);
            CollectionAssert.AreEqual(new[] { "a", "b" }, all.ConvertAll(p => p.Id), "41-80 and 81-120 at once");

            var rest = CloudPlan.ToFetch(remote, new List<CloudPack> { Pack("a", 1, "41") }, fetchNew: true, out _);
            CollectionAssert.AreEqual(new[] { "b" }, rest.ConvertAll(p => p.Id));

            Assert.IsEmpty(CloudPlan.ToFetch(remote, remote, fetchNew: true, out bool needsUpdate));
            Assert.IsFalse(needsUpdate);
        }

        [Test]
        public void NewerVersionOfAnOwnedPack_IsFetched_EvenBeforeTheEnd()
        {
            var remote = new List<CloudPack> { Pack("a", 2, "41", "42") };
            var fetch = CloudPlan.ToFetch(remote, new List<CloudPack> { Pack("a", 1, "41") }, fetchNew: false, out _);
            Assert.AreEqual(1, fetch.Count);
            Assert.AreEqual(2, fetch[0].Version);
        }

        [Test]
        public void PackNeedingANewerFormat_IsLeftForAStoreUpdate()
        {
            var pack = Pack("a", 1, "41");
            pack.Format = LevelData.FormatVersion + 1;
            var later = Pack("b", 1, "81");
            Assert.IsEmpty(CloudPlan.ToFetch(new List<CloudPack> { pack, later }, new List<CloudPack>(), true, out bool needsUpdate),
                "nor the packs after it, which would leave a gap");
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
