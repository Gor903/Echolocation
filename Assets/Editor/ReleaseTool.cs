using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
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
        private const string OutputDir = "Build";

        private const string EnvKeystore = "ECHO_MVP_KEYSTORE";
        private const string EnvKeystorePass = "ECHO_MVP_KEYSTORE_PASS";
        private const string EnvAlias = "ECHO_MVP_KEY_ALIAS";
        private const string EnvAliasPass = "ECHO_MVP_KEY_PASS";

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
                scenes = new[] { "Assets/Scenes/Start.unity", "Assets/Scenes/Gameplay.unity" },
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

        private static void Apply()
        {
            PlayerSettings.applicationIdentifier = MvpApplicationId;
            PlayerSettings.productName = "Echolocation MVP";
            PlayerSettings.companyName = "Gor903";
            PlayerSettings.bundleVersion = "0.1";
            PlayerSettings.Android.bundleVersionCode = Mathf.Max(1, PlayerSettings.Android.bundleVersionCode);

            EditorUserBuildSettings.buildAppBundle = false; // APK, not AAB - stage 1 is for a phone, not a store
            EditorUserBuildSettings.development = false;

            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel36;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64; // ARM64 only - halves cold-build time

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene("Assets/Scenes/Start.unity", true),
                new EditorBuildSettingsScene("Assets/Scenes/Gameplay.unity", true),
            };
        }

        private static List<string> Verify()
        {
            var problems = new List<string>();

            if (PlayerSettings.applicationIdentifier != MvpApplicationId)
            {
                problems.Add($"applicationIdentifier is '{PlayerSettings.applicationIdentifier}', expected throwaway id '{MvpApplicationId}'");
            }
            if (EditorUserBuildSettings.buildAppBundle)
            {
                problems.Add("buildAppBundle is true - stage 1 must produce an APK, not a bundle");
            }
            if (PlayerSettings.Android.targetSdkVersion != AndroidSdkVersions.AndroidApiLevel36)
            {
                problems.Add($"targetSdkVersion is {PlayerSettings.Android.targetSdkVersion}, expected 36");
            }
            if (PlayerSettings.GetScriptingBackend(BuildTargetGroup.Android) != ScriptingImplementation.IL2CPP)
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
            if (scenes.Length != 2 || !scenes[0].path.EndsWith("Start.unity") || !scenes[1].path.EndsWith("Gameplay.unity"))
            {
                problems.Add("build scene list is not exactly [Start.unity, Gameplay.unity]");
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
