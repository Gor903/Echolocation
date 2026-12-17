using System;
using System.IO;

namespace EchoLocation.Game
{
    // Where builds, screenshots and other generated files go: outside the
    // repo, in ~/Desktop/games/game-artifacts/EchoLocation (Gor, 17 Dec:
    // artifacts live outside the repo, in the games folder's game-artifacts).
    // Set ECHOLOCATION_ARTIFACTS to use another folder. Editor/test tooling only.
    public static class ArtifactPaths
    {
        public static string Root
        {
            get
            {
                var overridden = Environment.GetEnvironmentVariable("ECHOLOCATION_ARTIFACTS");
                if (!string.IsNullOrEmpty(overridden)) return overridden;
                var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                return Path.Combine(home, "Desktop", "games", "game-artifacts", "EchoLocation");
            }
        }

        // Root/<parts...>, created if missing.
        public static string Dir(params string[] parts)
        {
            var all = new string[parts.Length + 1];
            all[0] = Root;
            Array.Copy(parts, 0, all, 1, parts.Length);
            var dir = Path.Combine(all);
            Directory.CreateDirectory(dir);
            return dir;
        }
    }
}
