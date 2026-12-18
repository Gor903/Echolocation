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
    }
}
