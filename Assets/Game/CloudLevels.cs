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
    // https when the player taps MORE LEVELS (any time; Gor, 18 Dec).
    // Downloaded packs are kept on the phone, so they play
    // offline, and they keep their stars like shipped levels.
    //
    // Only data is downloaded: a pack can use anything this build already
    // knows (walls, objects, keys, plates, doors, red, sources). Every file
    // is parsed and checked (LevelCheck) before the pack is added; a broken
    // pack is skipped whole and the game carries on as before.
    public static class CloudLevels
    {
        // GitHub Pages serves the repo's cloud folder (pages.yml deploys it on
        // every merge that touches cloud/): free, on a CDN, made for this.
        // raw.githubusercontent.com is the fallback while Pages is off or down.
        // Each address must hold packs.json and <level>.json side by side.
        public static readonly string[] DefaultBaseUrls =
        {
            "https://gor903.github.io/Echolocation/levels/",
            "https://raw.githubusercontent.com/Gor903/Echolocation/main/cloud/levels/",
        };

        // The pack list with release dates and products. index.json next to it
        // is the older list, kept unchanged for builds from before paid packs.
        public const string IndexFile = "packs.json";

        // Tests and the editor can point somewhere else (a file:// folder works).
        public static string BaseUrlOverride;

        // In the Unity editor the game reads the project's own cloud/levels
        // folder, so new levels can be tried before they are merged and
        // published. Built games use DefaultBaseUrls.
        public static string[] BaseUrls
        {
            get
            {
                if (BaseUrlOverride != null) return new[] { BaseUrlOverride };
#if UNITY_EDITOR
                string local = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "cloud", "levels"));
                return new[] { new Uri(local + Path.DirectorySeparatorChar).AbsoluteUri };
#else
                return DefaultBaseUrls;
#endif
            }
        }

        // The address that answered last, tried first next time.
        private static int _baseIndex;

        // The server's clock, from the Date header of the last index download,
        // moved on by the time played since. The phone's own clock is only
        // used before any download (or for file:// in the editor).
        private static DateTime? _serverTimeAtFetch;
        private static float _realtimeAtFetch;

        // Editor menu: pretend days have passed, to try early access and ad unlock.
        public static int DebugDayOffset;

        public static bool HasServerTime => _serverTimeAtFetch.HasValue;

        public static DateTime ServerNowUtc
        {
            get
            {
                DateTime now = _serverTimeAtFetch.HasValue
                    ? _serverTimeAtFetch.Value.AddSeconds(Time.realtimeSinceStartup - _realtimeAtFetch)
                    : DateTime.UtcNow;
                return now.AddDays(DebugDayOffset);
            }
        }

        private static List<CloudPack> _remote;

        // The server's pack list as last downloaded (kept on the phone, so
        // the store can be asked for prices before the next download).
        public static IReadOnlyList<CloudPack> Remote
        {
            get
            {
                if (_remote == null) _remote = ReadList(RemoteName, "last pack list");
                return _remote;
            }
        }

        // Packs on the server the player has no levels from yet, in order.
        public static List<CloudPack> NotInstalled() =>
            PackAccess.NotInstalled(new List<CloudPack>(Remote), _installedCopy());

        public static PackState StateOf(CloudPack pack) =>
            CloudPlan.Find(_installedCopy(), pack.Id) != null
                ? PackState.Owned
                : PackAccess.StateOf(pack, ServerNowUtc, PackOwnership.Owns(pack));

        // Tuning.asset playerRadius, as in LevelFileTests.
        private const float PlayerRadius = 0.3f;
        private const int TimeoutSeconds = 20;
        private const string ManifestName = "installed.json";
        private const string RemoteName = "remote-packs.json";

        public enum Outcome
        {
            Added,        // a new pack is in the game
            Updated,      // only packs the player had were refreshed
            NothingNew,   // the server has nothing new for this player yet
            NeedsUpdate,  // the next pack needs a newer game from the store
            Offline,      // no connection, or the server didn't answer
            Broken,       // the server's files failed the checks; nothing changed
            Locked,       // the next pack is announced, in early access or needs an ad (PackOfferPanel)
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
                _remote = null;
            }
        }

        private static List<CloudPack> _installed;

        public static IReadOnlyList<CloudPack> Installed
        {
            get
            {
                if (_installed == null) _installed = ReadList(ManifestName, "installed packs");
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

        // Checks the server and downloads newer versions of packs the player
        // owns and, with `fetchNew`, every pack they don't have yet.
        // `done` runs on the main thread with the outcome and the number of
        // levels added to the end of the list.
        public static void Fetch(bool fetchNew, Action<Outcome, int> done)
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

            Get(IndexFile, (ok, text) =>
            {
                if (!ok)
                {
                    finish(text == NotFound ? Outcome.Broken : Outcome.Offline, 0);
                    return;
                }
                List<CloudPack> remote;
                try
                {
                    remote = CloudIndex.Parse(text, "cloud " + IndexFile);
                }
                catch (LevelFormatException e)
                {
                    Debug.LogWarning("Cloud levels: " + e.Message);
                    finish(Outcome.Broken, 0);
                    return;
                }
                SaveRemote(remote);
                var queue = CloudPlan.ToFetch(remote, _installedCopy(), fetchNew,
                    pack => PackAccess.MayInstall(StateOf(pack)), out bool needsUpdate);
                if (queue.Count == 0)
                {
                    finish(needsUpdate ? Outcome.NeedsUpdate : NotInstalled().Count > 0 ? Outcome.Locked : Outcome.NothingNew, 0);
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

        private static List<CloudPack> ReadList(string name, string what)
        {
            string path = Path.Combine(Dir, name);
            try
            {
                if (!File.Exists(path)) return new List<CloudPack>();
                return CloudIndex.Parse(File.ReadAllText(path), what);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Cloud levels: {what} unreadable, ignoring it: {e.Message}");
                return new List<CloudPack>();
            }
        }

        private static void SaveRemote(List<CloudPack> remote)
        {
            _remote = remote;
            try
            {
                Directory.CreateDirectory(Dir);
                File.WriteAllText(Path.Combine(Dir, RemoteName), CloudIndex.Write(remote));
            }
            catch (IOException e)
            {
                Debug.LogWarning("Cloud levels: could not keep the pack list: " + e.Message);
            }
            RemoteChanged?.Invoke();
        }

        // The pack list changed (new products to ask the store about).
        public static event Action RemoteChanged;

        // Forget every downloaded pack (tests).
        public static void ClearForTests()
        {
            if (Directory.Exists(Dir)) Directory.Delete(Dir, true);
            _installed = null;
            _remote = null;
            LevelSession.Refresh();
        }

        // Passed as the text of a failed Get when the server answered.
        private const string NotFound = "\u0000notfound";

        private static void Get(string file, Action<bool, string> done) => Get(file, 0, done);

        // Tries each address in turn, starting with the one that answered last.
        private static void Get(string file, int attempt, Action<bool, string> done)
        {
            var bases = BaseUrls;
            int which = (_baseIndex + attempt) % bases.Length;
            string url = bases[which] + file;
            // The servers cache for a few minutes; a fresh query string means
            // a new upload is seen at once.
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
                if (ok && file == IndexFile && PackAccess.TryParseHttpDate(request.GetResponseHeader("Date"), out var serverNow))
                {
                    _serverTimeAtFetch = serverNow;
                    _realtimeAtFetch = Time.realtimeSinceStartup;
                }
                if (!ok) Debug.LogWarning($"Cloud levels: {url}: {request.error}");
                request.Dispose();
                if (!ok && attempt + 1 < bases.Length)
                {
                    Get(file, attempt + 1, done);
                    return;
                }
                if (ok) _baseIndex = which;
                done(ok, ok ? text : reached ? NotFound : null);
            };
        }
    }
}
