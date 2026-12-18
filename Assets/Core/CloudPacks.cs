using System;
using System.Collections.Generic;
using System.Text;

namespace EchoLocation.Core
{
    // One downloadable pack of levels, as listed in the cloud index
    // (cloud/levels/index.json in the repo). Its levels come after the
    // shipped ones and after every pack before it, in this order.
    public sealed class CloudPack
    {
        public string Id;
        // Raise it to make players who already have the pack fetch it
        // again (a fixed level, or more levels added at the end).
        public int Version = 1;
        // The world file format the pack needs. A game that knows an older
        // format leaves the pack alone until it is updated from the store.
        public int Format = LevelData.FormatVersion;
        public List<string> Levels = new List<string>();
    }

    // Reads and writes the pack list. The same shape is used for the index
    // on the server and for the list of packs installed on the phone.
    public static class CloudIndex
    {
        public const int FormatVersion = 1;

        public static List<CloudPack> Parse(string json, string where = "index")
        {
            object root;
            try
            {
                root = JsonLite.Parse(json);
            }
            catch (JsonParseException e)
            {
                throw new LevelFormatException($"{where}: {e.Message}");
            }
            var obj = root as Dictionary<string, object>;
            if (obj == null) throw new LevelFormatException($"{where}: must be one {{ ... }} object");
            if (obj.TryGetValue("format", out var f) && f is double fd && fd > FormatVersion)
                throw new LevelFormatException($"{where}: index format {fd} is newer than this game understands");
            if (!obj.TryGetValue("packs", out var raw) || !(raw is List<object> list))
                throw new LevelFormatException($"{where}: \"packs\" list is missing");

            var packs = new List<CloudPack>();
            var seenPacks = new HashSet<string>();
            var seenLevels = new HashSet<string>();
            foreach (var item in list)
            {
                var p = item as Dictionary<string, object>;
                if (p == null) throw new LevelFormatException($"{where}: each pack must be a {{ ... }} object");
                var pack = new CloudPack();
                pack.Id = p.TryGetValue("id", out var id) ? id as string : null;
                if (!IsSafeId(pack.Id)) throw new LevelFormatException($"{where}: pack id \"{pack.Id}\" must be lower-case letters, digits and dashes");
                if (!seenPacks.Add(pack.Id)) throw new LevelFormatException($"{where}: pack \"{pack.Id}\" is listed twice");
                if (p.TryGetValue("version", out var v) && v is double vd) pack.Version = (int)vd;
                if (p.TryGetValue("format", out var pf) && pf is double pfd) pack.Format = (int)pfd;
                if (!p.TryGetValue("levels", out var lv) || !(lv is List<object> levels) || levels.Count == 0)
                    throw new LevelFormatException($"{where}: pack \"{pack.Id}\" has no \"levels\"");
                foreach (var l in levels)
                {
                    var name = l as string;
                    if (!IsSafeId(name)) throw new LevelFormatException($"{where}: level name \"{name}\" in \"{pack.Id}\" must be lower-case letters, digits and dashes");
                    if (!seenLevels.Add(name)) throw new LevelFormatException($"{where}: level \"{name}\" is listed twice");
                    pack.Levels.Add(name);
                }
                packs.Add(pack);
            }
            return packs;
        }

        public static string Write(IEnumerable<CloudPack> packs)
        {
            var sb = new StringBuilder();
            sb.Append("{\n  \"format\": ").Append(FormatVersion).Append(",\n  \"packs\": [");
            bool first = true;
            foreach (var p in packs)
            {
                sb.Append(first ? "\n" : ",\n");
                first = false;
                sb.Append("    { \"id\": \"").Append(p.Id).Append("\", \"version\": ").Append(p.Version)
                  .Append(", \"format\": ").Append(p.Format).Append(", \"levels\": [");
                for (int i = 0; i < p.Levels.Count; i++)
                {
                    if (i > 0) sb.Append(", ");
                    sb.Append('"').Append(p.Levels[i]).Append('"');
                }
                sb.Append("] }");
            }
            sb.Append("\n  ]\n}\n");
            return sb.ToString();
        }

        // Ids become file names on the phone and parts of the download
        // address, so only a-z, 0-9 and "-" are allowed.
        public static bool IsSafeId(string id)
        {
            if (string.IsNullOrEmpty(id) || id.Length > 64 || id[0] == '-') return false;
            foreach (char c in id)
            {
                bool ok = (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-';
                if (!ok) return false;
            }
            return true;
        }
    }

    // What to download, and whether a downloaded pack is safe to add.
    public static class CloudPlan
    {
        // Packs to fetch now, in index order:
        //  - packs already on the phone whose version went up;
        //  - the next new pack, but only when the player has reached the
        //    last level they have (Gor, 18 Dec: reach level 40, then get
        //    41-80; reach 80, then get 81-120), and only one at a time.
        // Packs that need a newer world format are skipped (NeedsUpdate).
        public static List<CloudPack> ToFetch(IList<CloudPack> remote, IList<CloudPack> installed, bool reachedEnd, out bool needsUpdate)
        {
            needsUpdate = false;
            var result = new List<CloudPack>();
            bool allBeforeInstalled = true;
            foreach (var pack in remote)
            {
                var have = Find(installed, pack.Id);
                bool readable = pack.Format <= LevelData.FormatVersion;
                if (have != null)
                {
                    if (pack.Version > have.Version)
                    {
                        if (readable) result.Add(pack);
                        else needsUpdate = true;
                    }
                    continue;
                }
                if (allBeforeInstalled && reachedEnd)
                {
                    if (readable) result.Add(pack);
                    else needsUpdate = true;
                }
                allBeforeInstalled = false;
            }
            return result;
        }

        // Every problem with a downloaded pack: a level missing, a level
        // that doesn't parse or can't be finished, or a level name that is
        // already taken by a shipped level or another pack. Any problem
        // means the whole pack is skipped (so level numbers never shift).
        public static List<string> Problems(CloudPack pack, IDictionary<string, string> files, ICollection<string> takenIds, float playerRadius)
        {
            var problems = new List<string>();
            foreach (var id in pack.Levels)
            {
                if (takenIds.Contains(id))
                {
                    problems.Add($"{id}: this level name is already used");
                    continue;
                }
                if (!files.TryGetValue(id, out var json) || string.IsNullOrEmpty(json))
                {
                    problems.Add($"{id}: file missing");
                    continue;
                }
                try
                {
                    var level = LevelParser.Parse(json, id);
                    foreach (var p in LevelCheck.Problems(level, playerRadius)) problems.Add($"{id}: {p}");
                }
                catch (LevelFormatException e)
                {
                    problems.Add(e.Message);
                }
            }
            return problems;
        }

        // Installed packs after `fetched` is added or replaces its older
        // copy, kept in the remote index order.
        public static List<CloudPack> Merge(IList<CloudPack> remote, IList<CloudPack> installed, CloudPack fetched)
        {
            var result = new List<CloudPack>();
            foreach (var pack in remote)
            {
                if (pack.Id == fetched.Id) result.Add(fetched);
                else
                {
                    var have = Find(installed, pack.Id);
                    if (have != null) result.Add(have);
                }
            }
            // Installed packs the server no longer lists stay at the end, so
            // nobody loses levels they already have.
            foreach (var have in installed)
            {
                if (Find(result, have.Id) == null) result.Add(have);
            }
            return result;
        }

        public static CloudPack Find(IList<CloudPack> packs, string id)
        {
            foreach (var p in packs) if (p.Id == id) return p;
            return null;
        }
    }
}
