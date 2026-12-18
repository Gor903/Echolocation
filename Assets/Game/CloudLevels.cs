using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;
using EchoLocation.Core;

namespace EchoLocation.Game
{
    // Level packs downloaded after install (Gor, 18 Dec). The game ships
    // levels 1-40; the next packs (41-80, 81-120, ...) live as plain JSON
    // world files in the repo's cloud/levels folder and are fetched over
    // https when the player taps MORE LEVELS after reaching the last level
    // they have. Downloaded packs are kept on the phone, so they play
    // offline, and they keep their stars like shipped levels.
    //
    // Only data is downloaded: a pack can use anything this build already
    // knows (walls, objects, keys, plates, doors, red, sources). Every file
    // is parsed and checked (LevelCheck) before the pack is added; a broken
    // pack is skipped whole and the game carries on as before.
    public static class CloudLevels
    {
        // The repo is public, so GitHub serves its files over https with no
        // setup. To move to GitHub Pages (or any other host), change this
        // address: it must hold index.json and <level>.json side by side.
        public const string DefaultBaseUrl = "https://raw.githubusercontent.com/Gor903/Echolocation/main/cloud/levels/";

        // Tests and the editor can point somewhere else (a file:// folder works).
        public static string BaseUrlOverride;

        // In the Unity editor the game reads the project's own cloud/levels
        // folder, so new levels can be tried before they are merged and
        // published. Built games always use DefaultBaseUrl.
        public static string BaseUrl
        {
            get
            {
                if (BaseUrlOverride != null) return BaseUrlOverride;
#if UNITY_EDITOR
                string local = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "cloud", "levels"));
                return new Uri(local + Path.DirectorySeparatorChar).AbsoluteUri;
#else
                return DefaultBaseUrl;
#endif
            }
        }

        // Tuning.asset playerRadius, as in LevelFileTests.
        private const float PlayerRadius = 0.3f;
        private const int TimeoutSeconds = 20;
        private const string ManifestName = "installed.json";

        public enum Outcome
        {
            Added,        // a new pack is in the game
            Updated,      // only packs the player had were refreshed
            NothingNew,   // the server has nothing new for this player yet
            NeedsUpdate,  // the next pack needs a newer game from the store
            Offline,      // no connection, or the server didn't answer
            Broken,       // the server's files failed the checks; nothing changed
        }

        public static bool Busy { get; private set; }

        private static string _dirOverride;
        // Tests use a temp folder instead of the real save folder.
        public static string Dir
        {
            get => _dirOverride ?? Path.Combine(Application.persistentDataPath, "cloud-levels");
            set
            {
                _dirOverride = value;
                _installed = null;
            }
        }

        private static List<CloudPack> _installed;

        public static IReadOnlyList<CloudPack> Installed
        {
            get
            {
                if (_installed == null) _installed = ReadManifest();
                return _installed;
            }
        }

        public static IEnumerable<string> InstalledLevelIds()
        {
            foreach (var pack in Installed)
                foreach (var id in pack.Levels)
                    yield return id;
        }

        // The text of a downloaded world file, or null.
        public static string ReadLevel(string id)
        {
            if (!CloudIndex.IsSafeId(id)) return null;
            string path = Path.Combine(Dir, id + ".json");
            try
            {
                return File.Exists(path) ? File.ReadAllText(path) : null;
            }
            catch (IOException)
            {
                return null;
            }
        }

        // Checks the server and downloads what this player should have now:
        // newer versions of packs they own, and the next pack when
        // `reachedEnd` (they have reached the last level they have).
        // `done` runs on the main thread with the outcome and the number of
        // levels added to the end of the list.
        public static void Fetch(bool reachedEnd, Action<Outcome, int> done)
        {
            if (Busy)
            {
                done?.Invoke(Outcome.NothingNew, 0);
                return;
            }
            Busy = true;
            Action<Outcome, int> finish = (o, n) =>
            {
                Busy = false;
                if (o == Outcome.Added || o == Outcome.Updated) LevelSession.Refresh();
                done?.Invoke(o, n);
            };

            Get("index.json", (ok, text) =>
            {
                if (!ok)
                {
                    finish(text == NotFound ? Outcome.Broken : Outcome.Offline, 0);
                    return;
                }
                List<CloudPack> remote;
                try
                {
                    remote = CloudIndex.Parse(text, "cloud index.json");
                }
                catch (LevelFormatException e)
                {
                    Debug.LogWarning("Cloud levels: " + e.Message);
                    finish(Outcome.Broken, 0);
                    return;
                }
                var queue = CloudPlan.ToFetch(remote, _installedCopy(), reachedEnd, out bool needsUpdate);
                if (queue.Count == 0)
                {
                    finish(needsUpdate ? Outcome.NeedsUpdate : Outcome.NothingNew, 0);
                    return;
                }
                int before = LevelSession.Count;
                FetchPacks(remote, queue, 0, Outcome.Updated, result =>
                {
                    LevelSession.Refresh();
                    int added = LevelSession.Count - before;
                    finish(added > 0 ? Outcome.Added : result, added);
                });
            });
        }

        private static List<CloudPack> _installedCopy() => new List<CloudPack>(Installed);

        // One pack after another; a broken pack is skipped and the ones
        // after it are not fetched (they would follow a gap).
        // `result` is Updated so far, or why it stopped (Offline / Broken).
        private static void FetchPacks(List<CloudPack> remote, List<CloudPack> queue, int i, Outcome result, Action<Outcome> done)
        {
            if (i >= queue.Count || result != Outcome.Updated)
            {
                done(result);
                return;
            }
            var pack = queue[i];
            var files = new Dictionary<string, string>();
            FetchLevels(pack, 0, files, ok =>
            {
                if (!ok)
                {
                    done(Outcome.Offline);
                    return;
                }
                var taken = new HashSet<string>(LevelSession.ShippedOrder);
                foreach (var other in Installed)
                    if (other.Id != pack.Id)
                        foreach (var id in other.Levels) taken.Add(id);
                var problems = CloudPlan.Problems(pack, files, taken, PlayerRadius);
                if (problems.Count > 0)
                {
                    Debug.LogWarning($"Cloud levels: pack {pack.Id} v{pack.Version} skipped:\n" + string.Join("\n", problems));
                    FetchPacks(remote, queue, i + 1, Outcome.Broken, done);
                    return;
                }
                try
                {
                    Install(remote, pack, files);
                    Debug.Log($"Cloud levels: installed pack {pack.Id} v{pack.Version} ({pack.Levels.Count} levels)");
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"Cloud levels: could not save pack {pack.Id}: {e.Message}");
                    FetchPacks(remote, queue, i + 1, Outcome.Broken, done);
                    return;
                }
                FetchPacks(remote, queue, i + 1, Outcome.Updated, done);
            });
        }

        private static void FetchLevels(CloudPack pack, int i, Dictionary<string, string> files, Action<bool> done)
        {
            if (i >= pack.Levels.Count)
            {
                done(true);
                return;
            }
            string id = pack.Levels[i];
            Get(id + ".json", (ok, text) =>
            {
                if (!ok)
                {
                    // A missing file fails the checks; no connection stops.
                    if (text != NotFound)
                    {
                        done(false);
                        return;
                    }
                    text = null;
                }
                if (text != null) files[id] = text;
                FetchLevels(pack, i + 1, files, done);
            });
        }

        // Level files first, the list of installed packs last: if the game
        // is closed half way, the old list still stands.
        private static void Install(List<CloudPack> remote, CloudPack pack, Dictionary<string, string> files)
        {
            Directory.CreateDirectory(Dir);
            foreach (var kv in files) File.WriteAllText(Path.Combine(Dir, kv.Key + ".json"), kv.Value);
            var merged = CloudPlan.Merge(remote, _installedCopy(), pack);
            string manifest = Path.Combine(Dir, ManifestName);
            string temp = manifest + ".tmp";
            File.WriteAllText(temp, CloudIndex.Write(merged));
            if (File.Exists(manifest)) File.Delete(manifest);
            File.Move(temp, manifest);
            _installed = merged;
        }

        private static List<CloudPack> ReadManifest()
        {
            string path = Path.Combine(Dir, ManifestName);
            try
            {
                if (!File.Exists(path)) return new List<CloudPack>();
                return CloudIndex.Parse(File.ReadAllText(path), "installed packs");
            }
            catch (Exception e)
            {
                Debug.LogWarning("Cloud levels: installed list unreadable, ignoring it: " + e.Message);
                return new List<CloudPack>();
            }
        }

        // Forget every downloaded pack (tests).
        public static void ClearForTests()
        {
            if (Directory.Exists(Dir)) Directory.Delete(Dir, true);
            _installed = null;
            LevelSession.Refresh();
        }

        // Passed as the text of a failed Get when the server answered.
        private const string NotFound = "\u0000notfound";

        private static void Get(string file, Action<bool, string> done)
        {
            string url = BaseUrl + file;
            // GitHub's file server caches for a few minutes; a fresh query
            // string means a new upload is seen at once.
            if (url.StartsWith("http")) url += "?t=" + DateTime.UtcNow.Ticks;
            var request = UnityWebRequest.Get(url);
            request.timeout = TimeoutSeconds;
            request.SendWebRequest().completed += _ =>
            {
                bool ok = request.result == UnityWebRequest.Result.Success;
                // Reached the server, but it said no (404...): not a
                // connection problem, so don't ask the player to connect.
                bool reached = request.result == UnityWebRequest.Result.ProtocolError;
                string text = ok ? request.downloadHandler.text : null;
                if (!ok) Debug.LogWarning($"Cloud levels: {url}: {request.error}");
                request.Dispose();
                done(ok, ok ? text : reached ? NotFound : null);
            };
        }
    }
}
