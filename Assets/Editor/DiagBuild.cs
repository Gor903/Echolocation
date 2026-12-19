using System.IO;
using EchoLocation.Game;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace EchoLocation.EditorTools
{
    // Lag hunt (19 Dec): two development APKs, installed next to the Play
    // version over USB, never uploaded anywhere. Both log "[diag]" lines
    // (Game/DiagLog.cs). "diag" keeps Android frame pacing (Swappy) on like
    // the release; "diag2" turns it off. Debug-signed, own package ids.
    public static class DiagBuild
    {
        public static void CIBuildDiagApks()
        {
            bool ok = Build("com.gor903.echolocation.diag", "Echolocation diag", swappy: true, "Echolocation-diag-swappy.apk")
                   && Build("com.gor903.echolocation.diag2", "Echolocation diag2", swappy: false, "Echolocation-diag-noswappy.apk");
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }

        // One plain debug APK: proves the Android build (AdMob, Unity IAP, their Gradle libraries) still goes through.
        public static void CIBuildCheckApk()
        {
            bool ok = Build("com.gor903.echolocation.check", "Echolocation check", swappy: true, "Echolocation-check.apk");
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }

        private static bool Build(string id, string name, bool swappy, string file)
        {
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, id);
            PlayerSettings.productName = name;
            PlayerSettings.Android.optimizedFramePacing = swappy;
            PlayerSettings.enableFrameTimingStats = true;
            PlayerSettings.Android.useCustomKeystore = false;
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.development = true;

            string dir = ArtifactPaths.Dir("Build");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, file);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Game.unity" },
                locationPathName = path,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.Development,
            });
            if (report.summary.result != BuildResult.Succeeded)
            {
                Debug.LogError($"DiagBuild: {file}: {report.summary.result}, {report.summary.totalErrors} errors");
                return false;
            }
            Debug.Log($"DiagBuild: built {path}, {new FileInfo(path).Length / (1024.0 * 1024.0):F1} MB");
            return true;
        }
    }
}
