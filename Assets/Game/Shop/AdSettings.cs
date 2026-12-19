using System;
using System.Collections.Generic;
using UnityEngine;

namespace EchoLocation.Game
{
    // Live AdMob IDs are written at build time from env vars (EchoLocation.EditorTools.AdIdsBuildStep); without them a build serves Google's test ads.
    [Serializable]
    public sealed class AdSettings
    {
        public const string ResourceName = "AdUnitIds";

        public const string AndroidAppIdVar = "ECHOLOCATION_ADMOB_ANDROID_APP_ID";
        public const string AndroidRewardedPackIdVar = "ECHOLOCATION_ADMOB_ANDROID_REWARDED_PACK_ID";
        public const string IosAppIdVar = "ECHOLOCATION_ADMOB_IOS_APP_ID";
        public const string IosRewardedPackIdVar = "ECHOLOCATION_ADMOB_IOS_REWARDED_PACK_ID";

        public static readonly IReadOnlyList<string> AndroidVars = new[] { AndroidAppIdVar, AndroidRewardedPackIdVar };
        public static readonly IReadOnlyList<string> IosVars = new[] { IosAppIdVar, IosRewardedPackIdVar };

        // Google's published sample IDs: they always fill and never pay.
        public const string TestAndroidAppId = "ca-app-pub-3940256099942544~3347511713";
        public const string TestAndroidRewardedId = "ca-app-pub-3940256099942544/5224354917";
        public const string TestIosAppId = "ca-app-pub-3940256099942544~1458002511";
        public const string TestIosRewardedId = "ca-app-pub-3940256099942544/1712485313";

        public const string PrivacyPolicyUrl = "https://echolocation-privacy.gor-beglaryan-rw.workers.dev/";

        public string AndroidRewardedPack = TestAndroidRewardedId;
        public string IosRewardedPack = TestIosRewardedId;

        public string RewardedId(RewardedPlacement placement)
        {
            switch (placement)
            {
                case RewardedPlacement.UnlockPack:
#if UNITY_IOS
                    return IosRewardedPack;
#else
                    return AndroidRewardedPack;
#endif
                default:
                    throw new ArgumentOutOfRangeException(nameof(placement), placement, null);
            }
        }

        public static AdSettings Load()
        {
            var asset = Resources.Load<TextAsset>(ResourceName);
            return asset != null ? JsonUtility.FromJson<AdSettings>(asset.text) : new AdSettings();
        }

        // env returns a variable's value or null; blank counts as unset.
        public static AdSettings FromEnvironment(Func<string, string> env) => new AdSettings
        {
            AndroidRewardedPack = Read(env, AndroidRewardedPackIdVar) ?? TestAndroidRewardedId,
            IosRewardedPack = Read(env, IosRewardedPackIdVar) ?? TestIosRewardedId,
        };

        public static string AndroidAppIdFrom(Func<string, string> env) => Read(env, AndroidAppIdVar) ?? TestAndroidAppId;
        public static string IosAppIdFrom(Func<string, string> env) => Read(env, IosAppIdVar) ?? TestIosAppId;

        public static bool HasLiveIds(Func<string, string> env, IReadOnlyList<string> vars)
        {
            foreach (string name in vars)
                if (Read(env, name) == null) return false;
            return true;
        }

        static string Read(Func<string, string> env, string name) =>
            env(name) is string value && value.Trim().Length > 0 ? value.Trim() : null;
    }
}
