using System;
using System.Collections.Generic;
using NUnit.Framework;
using EchoLocation.Core;

namespace EchoLocation.Tests
{
    // Paid early access, then free with one ad (Core.PackAccess, Gor 19 Dec).
    public class PackAccessTests
    {
        private static readonly DateTime Release = new DateTime(2027, 1, 5, 0, 0, 0, DateTimeKind.Utc);

        private static CloudPack Paid(params string[] levels) => new CloudPack
        {
            Id = "pack-41-80", Release = Release, Product = "pack_41_80", Size = 40, Levels = new List<string>(levels),
        };

        [Test]
        public void BeforeRelease_IsUpcoming_EvenWithLevels()
        {
            Assert.AreEqual(PackState.Upcoming, PackAccess.StateOf(Paid("41-a"), Release.AddSeconds(-1), owned: false));
        }

        [Test]
        public void FirstWeek_IsEarlyAccess_ThenOneAdUnlocks()
        {
            var pack = Paid("41-a");
            Assert.AreEqual(PackState.EarlyAccess, PackAccess.StateOf(pack, Release, false));
            Assert.AreEqual(PackState.EarlyAccess, PackAccess.StateOf(pack, Release.AddDays(7).AddSeconds(-1), false));
            Assert.AreEqual(PackState.AdUnlock, PackAccess.StateOf(pack, Release.AddDays(7), false));
            Assert.AreEqual(PackState.AdUnlock, PackAccess.StateOf(pack, Release.AddDays(400), false));
        }

        [Test]
        public void Owned_WinsOverEveryDate()
        {
            Assert.AreEqual(PackState.Owned, PackAccess.StateOf(Paid("41-a"), Release.AddDays(-30), owned: true));
            Assert.AreEqual(PackState.Owned, PackAccess.StateOf(Paid("41-a"), Release.AddDays(2), owned: true));
        }

        [Test]
        public void NoReleaseDay_IsFree_OrComingSoonWithoutLevels()
        {
            Assert.AreEqual(PackState.Free, PackAccess.StateOf(new CloudPack { Id = "a", Levels = { "41-a" } }, Release, false));
            Assert.AreEqual(PackState.Upcoming, PackAccess.StateOf(new CloudPack { Id = "a" }, Release, false));
            Assert.AreEqual(PackState.Upcoming, PackAccess.StateOf(Paid(), Release.AddDays(10), false), "out, but no levels yet");
        }

        [Test]
        public void EarlyAccessLength_ComesFromTheIndex()
        {
            var packs = CloudIndex.Parse("{ \"earlyAccessDays\": 3, \"packs\": [ { \"id\": \"a\", \"release\": \"2027-01-05\", \"product\": \"pack_a\", \"levels\": [\"41-a\"] }, { \"id\": \"b\", \"earlyAccessDays\": 10, \"release\": \"2027-02-05\", \"product\": \"pack_b\", \"levels\": [\"81-a\"] } ] }");
            Assert.AreEqual(Release, packs[0].Release);
            Assert.AreEqual(3, packs[0].EarlyAccessDays);
            Assert.AreEqual(10, packs[1].EarlyAccessDays);
            Assert.AreEqual(PackState.AdUnlock, PackAccess.StateOf(packs[0], Release.AddDays(3), false));
        }

        [Test]
        public void DaysUntilTheAd_CountsAPartDayAsOne()
        {
            var pack = Paid("41-a");
            Assert.AreEqual(7, PackAccess.DaysUntil(PackAccess.AdUnlockFrom(pack), Release));
            Assert.AreEqual(1, PackAccess.DaysUntil(PackAccess.AdUnlockFrom(pack), Release.AddDays(6.5)));
            Assert.AreEqual(0, PackAccess.DaysUntil(PackAccess.AdUnlockFrom(pack), Release.AddDays(8)));
        }

        [Test]
        public void Index_PaidFields_ParseAndRoundTrip()
        {
            var packs = CloudIndex.Parse("{ \"packs\": [ { \"id\": \"a\", \"size\": 40, \"release\": \"2027-01-05\", \"product\": \"pack_41_80\", \"levels\": [\"41-a\"] }, { \"id\": \"b\", \"levels\": [] } ] }");
            Assert.AreEqual("pack_41_80", packs[0].Product);
            Assert.AreEqual(40, packs[0].Size);
            Assert.IsTrue(packs[0].IsPaid);
            Assert.IsEmpty(packs[1].Levels, "announced, levels not ready");

            var again = CloudIndex.Parse(CloudIndex.Write(packs));
            Assert.AreEqual(Release, again[0].Release);
            Assert.AreEqual("pack_41_80", again[0].Product);
            Assert.AreEqual(40, again[0].Size);
        }

        [TestCase("\"release\": \"5 Jan 2027\", \"product\": \"p\"")]
        [TestCase("\"release\": \"2027-01-05\"")]
        [TestCase("\"release\": \"2027-01-05\", \"product\": \"Pack-1\"")]
        public void Index_RefusesBadPaidFields(string fields)
        {
            Assert.Throws<LevelFormatException>(() =>
                CloudIndex.Parse("{ \"packs\": [ { \"id\": \"a\", " + fields + ", \"levels\": [\"41-a\"] } ] }"));
        }

        [Test]
        public void MoreLevels_StopsAtTheFirstLockedPack()
        {
            var remote = new List<CloudPack>
            {
                new CloudPack { Id = "free", Levels = { "41-a" } },
                Paid("81-a"),
                new CloudPack { Id = "later", Levels = { "121-a" } },
            };
            remote[1].Id = "paid";
            var none = new List<CloudPack>();

            var locked = CloudPlan.ToFetch(remote, none, true, p => p.Id != "paid", out _);
            CollectionAssert.AreEqual(new[] { "free" }, locked.ConvertAll(p => p.Id), "nothing after a locked pack");

            var unlocked = CloudPlan.ToFetch(remote, none, true, p => true, out _);
            CollectionAssert.AreEqual(new[] { "free", "paid", "later" }, unlocked.ConvertAll(p => p.Id));
        }

        [Test]
        public void ComingSoonPack_IsNotFetched_AndStopsTheList()
        {
            var remote = new List<CloudPack> { new CloudPack { Id = "soon" }, new CloudPack { Id = "b", Levels = { "41-a" } } };
            Assert.IsEmpty(CloudPlan.ToFetch(remote, new List<CloudPack>(), true, null, out _));
        }

        [Test]
        public void HttpDateHeader_IsServerTimeInUtc()
        {
            Assert.IsTrue(PackAccess.TryParseHttpDate("Sat, 19 Dec 2026 11:30:47 GMT", out var t));
            Assert.AreEqual(new DateTime(2026, 12, 19, 11, 30, 47, DateTimeKind.Utc), t);
            Assert.AreEqual(DateTimeKind.Utc, t.Kind);
            Assert.IsFalse(PackAccess.TryParseHttpDate("", out _));
            Assert.IsFalse(PackAccess.TryParseHttpDate("yesterday", out _));
        }

        [Test]
        public void RangeLabel_UsesThePlannedSize()
        {
            Assert.AreEqual("41-80", PackAccess.RangeLabel(40, Paid("41-a", "42-b")));
            Assert.AreEqual("41-41", PackAccess.RangeLabel(40, new CloudPack { Id = "x" }));
        }
    }
}
