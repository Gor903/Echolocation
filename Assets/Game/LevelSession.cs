using System.Collections.Generic;
using UnityEngine;
using EchoLocation.Core;

namespace EchoLocation.Game
{
    // The list of levels (Assets/Resources/Levels/levels.json, then any
    // packs downloaded later: CloudLevels), which one is being played, and the best stars won on each. The choice and the
    // stars are saved in PlayerPrefs.
    public static class LevelSession
    {
        private const string IndexKey = "levelIndex";
        private const string StarsKeyPrefix = "levelStars.";

        // Tests set this to play a specific level regardless of the saved
        // choice. Cleared by the test.
        public static string ForcedLevelId;

        private static List<string> _shipped;
        private static List<string> _order;

        // Levels built into the game.
        public static IReadOnlyList<string> ShippedOrder
        {
            get
            {
                if (_shipped == null) _shipped = ReadOrder();
                return _shipped;
            }
        }

        // Shipped levels, then downloaded packs in order.
        public static IReadOnlyList<string> Order
        {
            get
            {
                if (_order == null)
                {
                    _order = new List<string>(ShippedOrder);
                    var seen = new HashSet<string>(_order);
                    foreach (var id in CloudLevels.InstalledLevelIds())
                        if (seen.Add(id)) _order.Add(id);
                }
                return _order;
            }
        }

        // Call after packs were downloaded.
        public static void Refresh()
        {
            _order = null;
            NameCache.Clear();
        }

        // The player has reached the last level they have (it is open or
        // passed), so the next pack may be downloaded.
        public static bool ReachedEnd => Count > 0 && StateOf(Count - 1) != LevelState.Locked;

        public static int Count => Order.Count;

        public static int CurrentIndex
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(IndexKey, 0), 0, Mathf.Max(0, Count - 1));
            set
            {
                PlayerPrefs.SetInt(IndexKey, Count == 0 ? 0 : ((value % Count) + Count) % Count);
                PlayerPrefs.Save();
            }
        }

        public static string CurrentId => ForcedLevelId ?? (Count > 0 ? Order[CurrentIndex] : null);

        public static bool IsLast => ForcedLevelId == null && CurrentIndex >= Count - 1;

        public static LevelData Load(string id)
        {
            var asset = Resources.Load<TextAsset>("Levels/" + id);
            if (asset != null) return LevelParser.Parse(asset.text, id);
            string downloaded = CloudLevels.ReadLevel(id);
            if (downloaded != null) return LevelParser.Parse(downloaded, id);
            throw new LevelFormatException($"{id}: no file Assets/Resources/Levels/{id}.json and not downloaded");
        }

        public static LevelData LoadCurrent()
        {
            string id = CurrentId;
            if (id == null) return null;
            try
            {
                return Load(id);
            }
            catch (LevelFormatException e)
            {
                Debug.LogError("Level file problem: " + e.Message);
                return null;
            }
        }

        // Display name without loading the whole file twice per frame.
        private static readonly Dictionary<string, string> NameCache = new Dictionary<string, string>();

        public static string NameOf(string id)
        {
            if (NameCache.TryGetValue(id, out var name)) return name;
            try
            {
                name = Load(id).Name;
            }
            catch (LevelFormatException)
            {
                name = id;
            }
            NameCache[id] = name;
            return name;
        }

        public static int BestStars(string id) => PlayerPrefs.GetInt(StarsKeyPrefix + id, 0);

        public static void RecordStars(string id, int stars)
        {
            if (stars <= BestStars(id)) return;
            PlayerPrefs.SetInt(StarsKeyPrefix + id, stars);
            PlayerPrefs.Save();
        }

        public static bool IsPassed(int index) => index >= 0 && index < Count && BestStars(Order[index]) > 0;

        public static LevelState StateOf(int index) => LevelProgress.StateOf(index, IsPassed);

        // The start menu calls this: if the saved choice is a locked level
        // (it could be picked freely before the level select), choose the
        // first level not yet passed instead.
        public static void EnsurePlayable()
        {
            if (Count == 0 || LevelProgress.CanPlay(CurrentIndex, IsPassed)) return;
            CurrentIndex = LevelProgress.FirstUnpassed(Count, IsPassed);
        }

        private static List<string> ReadOrder()
        {
            var result = new List<string>();
            var asset = Resources.Load<TextAsset>("Levels/levels");
            if (asset == null)
            {
                Debug.LogError("Missing Assets/Resources/Levels/levels.json");
                return result;
            }
            try
            {
                var root = JsonLite.Parse(asset.text) as Dictionary<string, object>;
                if (root != null && root.TryGetValue("levels", out var raw) && raw is List<object> list)
                {
                    foreach (var item in list)
                    {
                        if (item is string s) result.Add(s);
                    }
                }
            }
            catch (JsonParseException e)
            {
                Debug.LogError("levels.json: " + e.Message);
            }
            return result;
        }
    }
}
