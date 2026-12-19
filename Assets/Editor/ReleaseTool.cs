using EchoLocation.Game;
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace EchoLocation.EditorTools
{
    // Stage-1 MVP build only: throwaway application id, throwaway key, an
    // APK (not a bundle) for a phone, not a store. The real id/key/AAB are
    // phase 7/10 of ship-game's stage 3, gated on the human confirming the
    // irreversible five - not reached here.
    public static class ReleaseTool
    {
        private const string MvpApplicationId = "com.example.echolocation.mvp";
        private const string ReleaseApplicationId = "com.gor903.echolocation"; // docs/DECISIONS.md #2 - fixed forever by the first upload
        private static string OutputDir => ArtifactPaths.Dir("Build");
        // LevelSession and SonarStyle load these via Resources.Load; anything else under Resources is dead weight.
        // AdUnitIds.json is written by AdIdsBuildStep; BillingMode.json is Unity IAP's chosen Android store.
        private static readonly string[] AllowedResourceEntries =
        {
            "Levels", "Levels.meta", "Fonts", "Fonts.meta",
            AdSettings.ResourceName + ".json", AdSettings.ResourceName + ".json.meta", "BillingMode.json", "BillingMode.json.meta",
        };

        private const string EnvKeystore = "ECHO_MVP_KEYSTORE";
        private const string EnvKeystorePass = "ECHO_MVP_KEYSTORE_PASS";
        private const string EnvAlias = "ECHO_MVP_KEY_ALIAS";
        private const string EnvAliasPass = "ECHO_MVP_KEY_PASS";

        private const string ReleaseEnvKeystore = "ECHOLOCATION_KEYSTORE";
        private const string ReleaseEnvKeystorePass = "ECHOLOCATION_KEYSTORE_PASS";
        private const string ReleaseEnvAlias = "ECHOLOCATION_KEY_ALIAS";
        private const string ReleaseEnvAliasPass = "ECHOLOCATION_KEY_PASS";

        public static void CIApply()
        {
            Apply();
            Debug.Log("ReleaseTool.CIApply complete.");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        public static void CIVerify()
        {
            var problems = Verify();
            if (problems.Count > 0)
            {
                foreach (var p in problems) Debug.LogError($"EchoLocation preflight: {p}");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            Debug.Log("ReleaseTool.CIVerify: clean.");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        public static void CIBuildMvpApk()
        {
            Apply();
            var problems = Verify();
            if (problems.Count > 0)
            {
                foreach (var p in problems) Debug.LogError($"EchoLocation preflight: {p}");
                Fail("project is not ready for the MVP build");
                return;
            }

            bool signed = ApplySigning();
            Directory.CreateDirectory(OutputDir);

            string version = PlayerSettings.bundleVersion;
            int code = PlayerSettings.Android.bundleVersionCode;
            string suffix = signed ? "" : "-UNSIGNED";
            string path = Path.Combine(OutputDir, $"EchoLocation-MVP-{version}-{code}{suffix}.apk");

            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Game.unity" },
                locationPathName = path,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None,
            };

            BuildReport report;
            try
            {
                report = BuildPipeline.BuildPlayer(options);
            }
            finally
            {
                ClearSigning();
            }

            var summary = report.summary;
            if (summary.result != BuildResult.Succeeded)
            {
                Fail($"build result {summary.result}, errors {summary.totalErrors}");
                return;
            }

            double megabytes = new FileInfo(path).Length / (1024.0 * 1024.0);
            Debug.Log($"EchoLocation MVP: built {path}, {megabytes:F1} MB, {summary.totalTime.TotalMinutes:F1} min");

            if (!signed)
            {
                Debug.LogWarning($"EchoLocation MVP: signed with the debug key - set {EnvKeystore}/{EnvKeystorePass}/{EnvAlias}/{EnvAliasPass} to sign for real.");
            }

            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        // ---- Stage 3 release: real id, real key, AAB -----------------

        public static void CIApplyRelease()
        {
            ApplyRelease();
            Debug.Log("ReleaseTool.CIApplyRelease complete.");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        public static void CIVerifyRelease()
        {
            var problems = VerifyRelease();
            if (problems.Count > 0)
            {
                foreach (var p in problems) Debug.LogError($"Echolocation release preflight: {p}");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            Debug.Log("ReleaseTool.CIVerifyRelease: clean.");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        public static void CIBuildRelease()
        {
            ApplyRelease();
            var problems = VerifyRelease();
            if (problems.Count > 0)
            {
                foreach (var p in problems) Debug.LogError($"Echolocation release preflight: {p}");
                Fail("project is not ready for the release build");
                return;
            }

            bool signed = ApplyReleaseSigning(out string signingProblem);
            if (!signed && signingProblem != null)
            {
                Fail(signingProblem);
                return;
            }

            Directory.CreateDirectory(OutputDir);

            string version = PlayerSettings.bundleVersion;
            int code = PlayerSettings.Android.bundleVersionCode;
            string suffix = signed ? "" : "-UNSIGNED";
            string path = Path.Combine(OutputDir, $"Echolocation-{version}-{code}{suffix}.aab");

            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Game.unity" },
                locationPathName = path,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None,
            };

            BuildReport report;
            try
            {
                report = BuildPipeline.BuildPlayer(options);
            }
            finally
            {
                ClearReleaseSigning();
            }

            var summary = report.summary;
            if (summary.result != BuildResult.Succeeded)
            {
                Fail($"build result {summary.result}, errors {summary.totalErrors}");
                return;
            }

            double megabytes = new FileInfo(path).Length / (1024.0 * 1024.0);
            Debug.Log($"Echolocation release: built {path}, {megabytes:F1} MB, {summary.totalTime.TotalMinutes:F1} min, signed={signed}");

            if (!signed)
            {
                Debug.LogWarning($"Echolocation release: UNSIGNED - set {ReleaseEnvKeystore}/{ReleaseEnvKeystorePass}/{ReleaseEnvAlias}/{ReleaseEnvAliasPass} and rebuild before this ever reaches Console.");
            }

            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        // Same settings as CIBuildRelease but forces an .apk instead of an
        // .aab, for sideloading onto a real device/emulator: a plain APK can
        // be adb-installed directly, unlike an AAB. Debug-signed is fine
        // here since it never leaves the local machine.
        public static void CIBuildReleaseApkForLocalTesting()
        {
            ApplyRelease();
            EditorUserBuildSettings.buildAppBundle = false;
            bool signed = ApplySigning();
            Directory.CreateDirectory(OutputDir);

            string version = PlayerSettings.bundleVersion;
            int code = PlayerSettings.Android.bundleVersionCode;
            string path = Path.Combine(OutputDir, $"Echolocation-{version}-{code}-localtest.apk");

            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Game.unity" },
                locationPathName = path,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None,
            };

            BuildReport report;
            try
            {
                report = BuildPipeline.BuildPlayer(options);
            }
            finally
            {
                ClearSigning();
                EditorUserBuildSettings.buildAppBundle = true; // restore release default
            }

            var summary = report.summary;
            if (summary.result != BuildResult.Succeeded)
            {
                Fail($"build result {summary.result}, errors {summary.totalErrors}");
                return;
            }

            double megabytes = new FileInfo(path).Length / (1024.0 * 1024.0);
            Debug.Log($"Echolocation local-test apk: built {path}, {megabytes:F1} MB, signed={signed}");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        // Bumps Android bundleVersionCode by exactly one and writes
        // ProjectSettings.asset - phases.md's "up only", never edited by
        // hand. Call before every upload after the first.
        public static void CIBumpVersionCode()
        {
            int next = PlayerSettings.Android.bundleVersionCode + 1;
            PlayerSettings.Android.bundleVersionCode = next;
            AssetDatabase.SaveAssets();
            Debug.Log($"Echolocation: bundleVersionCode bumped to {next}.");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        private static void ApplyRelease()
        {
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, ReleaseApplicationId);
            PlayerSettings.productName = "Echolocation";
            PlayerSettings.companyName = "Gor903";
            PlayerSettings.bundleVersion = "1.0";
            PlayerSettings.Android.bundleVersionCode = Mathf.Max(1, PlayerSettings.Android.bundleVersionCode);

            EditorUserBuildSettings.buildAppBundle = true; // AAB - stage 3 is for the store
            EditorUserBuildSettings.development = false;

            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel36;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26; // docs/DECISIONS.md, house default
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;

            // Explicit, not ambient: both of these are scripting-API settings
            // that persist in ProjectSettings.asset once touched by any build
            // (including a local debug build), so leaving them unset here
            // means a release build could silently inherit whatever a prior
            // debug session left behind instead of the real release config.
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.Minimal);

            // "Landscape, locked" (docs/DECISIONS.md) means a single fixed
            // orientation, not auto-rotation between the two landscapes -
            // the MVP used AutoRotation; this is a correction, recorded in
            // DECISIONS.md's Corrections section.
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;

            PlayerSettings.Android.useCustomKeystore = false; // set only by ApplyReleaseSigning, never left dangling

            // Play Console can deobfuscate native (il2cpp/libunity) crash
            // stacks if a matching symbols archive is uploaded alongside the
            // bundle. "Public" is the minimal symbol set sufficient for that -
            // "Debugging" is full local-debug symbols and far larger.
            EditorUserBuildSettings.androidCreateSymbols = AndroidCreateSymbols.Public;

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene("Assets/Scenes/Game.unity", true),
            };
        }

        private static List<string> VerifyRelease()
        {
            var problems = new List<string>();

            string androidId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
            if (androidId != ReleaseApplicationId)
            {
                problems.Add($"Android applicationIdentifier is '{androidId}', expected release id '{ReleaseApplicationId}'");
            }
            if (!EditorUserBuildSettings.buildAppBundle)
            {
                problems.Add("buildAppBundle is false - the release build must produce an AAB");
            }
            if (PlayerSettings.Android.targetSdkVersion != AndroidSdkVersions.AndroidApiLevel36)
            {
                problems.Add($"targetSdkVersion is {PlayerSettings.Android.targetSdkVersion}, expected 36");
            }
            if (PlayerSettings.Android.minSdkVersion != AndroidSdkVersions.AndroidApiLevel26)
            {
                problems.Add($"minSdkVersion is {PlayerSettings.Android.minSdkVersion}, expected 26");
            }
            if (PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android) != ScriptingImplementation.IL2CPP)
            {
                problems.Add("scripting backend is not IL2CPP");
            }
            if (EditorUserBuildSettings.development)
            {
                problems.Add("development build is on");
            }
            if (PlayerSettings.defaultInterfaceOrientation != UIOrientation.LandscapeLeft)
            {
                problems.Add($"defaultInterfaceOrientation is {PlayerSettings.defaultInterfaceOrientation}, expected LandscapeLeft (locked)");
            }
            if (PlayerSettings.allowedAutorotateToPortrait || PlayerSettings.allowedAutorotateToLandscapeRight)
            {
                problems.Add("orientation is not fully locked - an autorotate flag is still enabled");
            }

            const string manifestPath = "Assets/Plugins/Android/AndroidManifest.xml";
            if (!File.Exists(manifestPath))
            {
                problems.Add($"{manifestPath} is missing - its absence silently restores the INTERNET/ACCESS_NETWORK_STATE permissions Unity adds by default");
            }

            string manifestText = File.Exists(manifestPath) ? File.ReadAllText(manifestPath) : "";
            if (!manifestText.Contains("UnityPlayerGameActivity") || !manifestText.Contains("LAUNCHER"))
            {
                problems.Add($"{manifestPath} does not declare the LAUNCHER activity - the app would install with no icon and no way to start");
            }

            string manifestJsonPath = "Packages/manifest.json";
            if (File.Exists(manifestJsonPath) && File.ReadAllText(manifestJsonPath).Contains("com.unity.pipeline"))
            {
                problems.Add("Packages/manifest.json still references com.unity.pipeline - that live-editor bridge must never ship in a release build");
            }

            if (Directory.Exists("Assets/Resources"))
            {
                foreach (var entry in Directory.GetFileSystemEntries("Assets/Resources"))
                {
                    string name = Path.GetFileName(entry);
                    if (Array.IndexOf(AllowedResourceEntries, name) < 0)
                    {
                        problems.Add($"Assets/Resources/{name} is not a folder the game loads by name - everything under Resources is forced into the build regardless of use");
                    }
                }
            }

            // Test IDs in a store build would serve no paid ads (games/CLAUDE.md section 7).
            if (!AdIdsBuildStep.HasLiveAndroidIds)
            {
                problems.Add($"AdMob IDs are not set: {string.Join(", ", AdSettings.AndroidVars)} must all be in the environment (GitHub secrets)");
            }

            var scenes = EditorBuildSettings.scenes;
            if (scenes.Length != 1 || !scenes[0].path.EndsWith("Game.unity"))
            {
                problems.Add("build scene list is not exactly [Game.unity] (the game has one scene)");
            }

            if (EditorUserBuildSettings.androidCreateSymbols == AndroidCreateSymbols.Disabled)
            {
                problems.Add("androidCreateSymbols is Disabled - Play Console cannot deobfuscate a native crash without the symbols archive");
            }

            if (!PlayerSettings.stripEngineCode)
            {
                problems.Add("stripEngineCode is off - a prior local debug build likely left this disabled");
            }
            if (PlayerSettings.GetManagedStrippingLevel(NamedBuildTarget.Android) == ManagedStrippingLevel.Disabled)
            {
                problems.Add("managedStrippingLevel is Disabled - a prior local debug build likely left this disabled");
            }

            return problems;
        }

        private static bool ApplyReleaseSigning(out string problem)
        {
            problem = null;
            string keystore = Environment.GetEnvironmentVariable(ReleaseEnvKeystore);
            string keystorePass = Environment.GetEnvironmentVariable(ReleaseEnvKeystorePass);
            string alias = Environment.GetEnvironmentVariable(ReleaseEnvAlias);
            string aliasPass = Environment.GetEnvironmentVariable(ReleaseEnvAliasPass);

            if (string.IsNullOrEmpty(keystore) || string.IsNullOrEmpty(keystorePass) ||
                string.IsNullOrEmpty(alias) || string.IsNullOrEmpty(aliasPass))
            {
                ClearReleaseSigning();
                return false; // produces a filename nobody can mistake for a real one: -UNSIGNED
            }

            if (!File.Exists(keystore))
            {
                problem = $"keystore {keystore} not found";
                return false;
            }

            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = Path.GetFullPath(keystore);
            PlayerSettings.Android.keystorePass = keystorePass;
            PlayerSettings.Android.keyaliasName = alias;
            PlayerSettings.Android.keyaliasPass = aliasPass;
            return true;
        }

        private static void ClearReleaseSigning()
        {
            PlayerSettings.Android.keystorePass = "";
            PlayerSettings.Android.keyaliasPass = "";
        }

        // ---- Stage 1 MVP (throwaway) -----------------------------------

        private static void Apply()
        {
            // The generic PlayerSettings.applicationIdentifier setter writes
            // under whatever the *active* build target happens to be (here,
            // Standalone) - it does not touch Android at all unless the
            // editor's active platform is already Android. The per-group
            // setter is the only reliable way to set it headlessly without
            // switching the active build target first.
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, MvpApplicationId);
            PlayerSettings.productName = "Echolocation MVP";
            PlayerSettings.companyName = "Gor903";
            PlayerSettings.bundleVersion = "0.1";
            PlayerSettings.Android.bundleVersionCode = Mathf.Max(1, PlayerSettings.Android.bundleVersionCode);

            EditorUserBuildSettings.buildAppBundle = false; // APK, not AAB - stage 1 is for a phone, not a store
            EditorUserBuildSettings.development = false;

            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel36;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26; // house default, ACCOUNT.md
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64; // ARM64 only - halves cold-build time

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene("Assets/Scenes/Game.unity", true),
            };
        }

        private static List<string> Verify()
        {
            var problems = new List<string>();

            string androidId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
            if (androidId != MvpApplicationId)
            {
                problems.Add($"Android applicationIdentifier is '{androidId}', expected throwaway id '{MvpApplicationId}'");
            }
            if (EditorUserBuildSettings.buildAppBundle)
            {
                problems.Add("buildAppBundle is true - stage 1 must produce an APK, not a bundle");
            }
            if (PlayerSettings.Android.targetSdkVersion != AndroidSdkVersions.AndroidApiLevel36)
            {
                problems.Add($"targetSdkVersion is {PlayerSettings.Android.targetSdkVersion}, expected 36");
            }
            if (PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android) != ScriptingImplementation.IL2CPP)
            {
                problems.Add("scripting backend is not IL2CPP");
            }
            if (EditorUserBuildSettings.development)
            {
                problems.Add("development build is on");
            }
            // The custom manifest that strips INTERNET/ACCESS_NETWORK_STATE is
            // phase 7 (stage 3) scope - a throwaway MVP build legitimately
            // ships with Unity's default manifest, so this is not a stage-1
            // preflight failure. Tracked in docs/OPEN-QUESTIONS.md.

            var scenes = EditorBuildSettings.scenes;
            if (scenes.Length != 1 || !scenes[0].path.EndsWith("Game.unity"))
            {
                problems.Add("build scene list is not exactly [Game.unity] (the game has one scene)");
            }

            return problems;
        }

        private static bool ApplySigning()
        {
            string keystore = Environment.GetEnvironmentVariable(EnvKeystore);
            string keystorePass = Environment.GetEnvironmentVariable(EnvKeystorePass);
            string alias = Environment.GetEnvironmentVariable(EnvAlias);
            string aliasPass = Environment.GetEnvironmentVariable(EnvAliasPass);

            if (string.IsNullOrEmpty(keystore) || string.IsNullOrEmpty(keystorePass) ||
                string.IsNullOrEmpty(alias) || string.IsNullOrEmpty(aliasPass))
            {
                ClearSigning();
                return false;
            }

            if (!File.Exists(keystore))
            {
                Fail($"keystore {keystore} not found");
                return false;
            }

            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = Path.GetFullPath(keystore);
            PlayerSettings.Android.keystorePass = keystorePass;
            PlayerSettings.Android.keyaliasName = alias;
            PlayerSettings.Android.keyaliasPass = aliasPass;
            return true;
        }

        private static void ClearSigning()
        {
            PlayerSettings.Android.keystorePass = "";
            PlayerSettings.Android.keyaliasPass = "";
        }

        private static void Fail(string message)
        {
            Debug.LogError($"EchoLocation MVP: {message}");
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }
    }
}
