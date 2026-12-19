using System;
using System.IO;
using EchoLocation.Game;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace EchoLocation.EditorTools
{
    // Ad network IDs never enter the repo (as in Gor's 2048): each build writes them from env vars into gitignored assets.
    public sealed class AdIdsBuildStep : IPreprocessBuildWithReport
    {
        const string IdsPath = "Assets/Resources/" + AdSettings.ResourceName + ".json";
        const string PluginSettingsPath = "Assets/GoogleMobileAds/Resources/GoogleMobileAdsSettings.asset";
        const string PluginSettingsType = "GoogleMobileAds.Editor.GoogleMobileAdsSettings, GoogleMobileAds.Editor";
        const string PluginAndroidAppIdField = "adMobAndroidAppId";
        const string PluginIosAppIdField = "adMobIOSAppId";

        // Before the plugin's manifest/plist step (order 0), which reads the app IDs written here.
        public int callbackOrder => -10;

        public static bool HasLiveAndroidIds => AdSettings.HasLiveIds(Environment.GetEnvironmentVariable, AdSettings.AndroidVars);

        public void OnPreprocessBuild(BuildReport report) => Write();

        public static void Write()
        {
            AdSettings ids = AdSettings.FromEnvironment(Environment.GetEnvironmentVariable);
            Directory.CreateDirectory(Path.GetDirectoryName(IdsPath));
            File.WriteAllText(IdsPath, JsonUtility.ToJson(ids));
            AssetDatabase.ImportAsset(IdsPath);

            SetPluginAppIds(AdSettings.AndroidAppIdFrom(Environment.GetEnvironmentVariable),
                AdSettings.IosAppIdFrom(Environment.GetEnvironmentVariable));
        }

        // The plugin's settings class is internal, so its fields are set through serialization.
        static void SetPluginAppIds(string androidAppId, string iosAppId)
        {
            var settings = AssetDatabase.LoadAssetAtPath<ScriptableObject>(PluginSettingsPath);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance(Type.GetType(PluginSettingsType, true));
                Directory.CreateDirectory(Path.GetDirectoryName(PluginSettingsPath));
                AssetDatabase.CreateAsset(settings, PluginSettingsPath);
            }

            var serialized = new SerializedObject(settings);
            Field(serialized, PluginAndroidAppIdField).stringValue = androidAppId;
            Field(serialized, PluginIosAppIdField).stringValue = iosAppId;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }

        static SerializedProperty Field(SerializedObject serialized, string name) =>
            serialized.FindProperty(name)
            ?? throw new BuildFailedException($"Google Mobile Ads settings have no '{name}' field; the plugin changed.");
    }
}
