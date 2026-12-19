using UnityEditor;
using UnityEngine;
using EchoLocation.Game;

namespace EchoLocation.EditorTools
{
    // Editor-only shortcuts for trying the downloaded level packs without
    // playing all 40 levels (Gor, 18 Dec). Menu: EchoLocation > Cloud levels.
    public static class CloudLevelsTestMenu
    {
        // One star on every level the game has, so the last one is
        // reached: MORE LEVELS shows in the level select, and START plays
        // the last level, whose NEXT LEVEL button becomes MORE LEVELS.
        [MenuItem("EchoLocation/Cloud levels/Pass all levels except the last")]
        public static void PassAllButLast()
        {
            LevelSession.Refresh();
            var order = LevelSession.Order;
            for (int i = 0; i < order.Count - 1; i++) LevelSession.RecordStars(order[i], 1);
            LevelSession.CurrentIndex = order.Count - 1;
            Debug.Log($"Cloud levels test: levels 1-{order.Count - 1} passed; level {order.Count} is next.");
        }

        // Forget downloaded packs (they download again on MORE LEVELS).
        [MenuItem("EchoLocation/Cloud levels/Delete downloaded levels")]
        public static void DeleteDownloaded()
        {
            CloudLevels.ClearForTests();
            Debug.Log("Cloud levels test: downloaded levels deleted from " + CloudLevels.Dir);
        }
    
        // Paid packs (Gor, 19 Dec): move the pack clock to try early access
        // (BUY, the editor's fake store) and then the ad unlock (WATCH AD,
        // granted at once in the editor). Resets when Unity reloads scripts.
        [MenuItem("EchoLocation/Cloud levels/Packs: pretend 7 days later")]
        public static void SevenDaysLater() => ShiftDays(7);

        [MenuItem("EchoLocation/Cloud levels/Packs: pretend 1 day later")]
        public static void OneDayLater() => ShiftDays(1);

        [MenuItem("EchoLocation/Cloud levels/Packs: back to today")]
        public static void BackToToday() => ShiftDays(-CloudLevels.DebugDayOffset);

        [MenuItem("EchoLocation/Cloud levels/Packs: forget bought and ad-unlocked packs")]
        public static void ForgetUnlocks()
        {
            PackOwnership.ClearForTests();
            Debug.Log("Cloud levels test: no pack is bought or unlocked now (downloaded ones stay; delete them too to see the offer).");
        }

        private static void ShiftDays(int days)
        {
            CloudLevels.DebugDayOffset += days;
            Debug.Log($"Cloud levels test: pack clock is {CloudLevels.DebugDayOffset} days ahead ({CloudLevels.ServerNowUtc:yyyy-MM-dd}).");
        }
    }
}
