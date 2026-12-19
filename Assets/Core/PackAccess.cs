using System;
using System.Collections.Generic;
using System.Globalization;

namespace EchoLocation.Core
{
    public enum PackState
    {
        Free,         // no release date: anyone can download it
        Owned,        // bought, unlocked with an ad, or already on the phone
        Upcoming,     // announced; not out yet (or no levels yet)
        EarlyAccess,  // its first days out: only buying unlocks it
        AdUnlock,     // after early access: one rewarded ad unlocks it for good
    }

    // Paid early access, then free with one ad (Gor, 19 Dec): a new pack can
    // be bought for its first EarlyAccessDays; after that one rewarded ad
    // unlocks it permanently. "Now" is the server's clock (the Date header
    // of the index download), so changing the phone's clock skips nothing.
    public static class PackAccess
    {
        public const int DefaultEarlyAccessDays = 7;

        public static PackState StateOf(CloudPack pack, DateTime serverNowUtc, bool owned)
        {
            if (owned) return PackState.Owned;
            if (!pack.Release.HasValue) return pack.Levels.Count > 0 ? PackState.Free : PackState.Upcoming;
            if (pack.Levels.Count == 0 || serverNowUtc < pack.Release.Value) return PackState.Upcoming;
            return serverNowUtc < AdUnlockFrom(pack) ? PackState.EarlyAccess : PackState.AdUnlock;
        }

        public static DateTime AdUnlockFrom(CloudPack pack) =>
            pack.Release.Value.AddDays(pack.EarlyAccessDays);

        // Whole days left until `when`, counting a part day as one (shown as "in 3 days").
        public static int DaysUntil(DateTime when, DateTime serverNowUtc)
        {
            double days = (when - serverNowUtc).TotalDays;
            return days <= 0 ? 0 : (int)Math.Ceiling(days);
        }

        public static bool MayInstall(PackState state) => state == PackState.Free || state == PackState.Owned;

        // The packs the player doesn't have yet, in order: the first one is
        // the only one that can be unlocked now, because level numbers follow
        // the pack order and a pack can't come after a missing one.
        public static List<CloudPack> NotInstalled(IList<CloudPack> remote, IList<CloudPack> installed)
        {
            var result = new List<CloudPack>();
            foreach (var pack in remote)
                if (CloudPlan.Find(installed, pack.Id) == null) result.Add(pack);
            return result;
        }

        // Level numbers a pack will get, given how many levels come before it
        // ("41-80"); a pack still being written shows its planned size.
        public static string RangeLabel(int levelsBefore, CloudPack pack)
        {
            int size = Math.Max(1, Math.Max(pack.Levels.Count, pack.Size));
            return $"{levelsBefore + 1}-{levelsBefore + size}";
        }

        // The HTTP Date header ("Sat, 19 Dec 2026 11:30:47 GMT") as UTC.
        public static bool TryParseHttpDate(string header, out DateTime utc)
        {
            utc = default;
            if (string.IsNullOrEmpty(header)) return false;
            return DateTime.TryParseExact(header.Trim(), "r", CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out utc);
        }
    }
}
