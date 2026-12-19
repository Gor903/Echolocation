using System;
using System.Collections.Generic;
using GoogleMobileAds.Api;
using GoogleMobileAds.Common;
using GoogleMobileAds.Ump.Api;
using UnityEngine;

namespace EchoLocation.Game
{
    // AdMob behind the seam, as in Gor's 2048: one rewarded unit per placement (no banner: the game is played by ear), held until UMP allows ad requests.
    public sealed class AdMobAdService : IAdService
    {
        readonly AdSettings settings = AdSettings.Load();
        readonly Dictionary<RewardedPlacement, RewardedAd> rewarded = new Dictionary<RewardedPlacement, RewardedAd>();
        readonly HashSet<RewardedPlacement> loadingRewarded = new HashSet<RewardedPlacement>();
        bool started;

        public void Init()
        {
            MobileAdsEventExecutor.Initialize();

            ConsentInformation.Update(new ConsentRequestParameters(), updateError => OnMain(() =>
            {
                if (updateError != null)
                {
                    Debug.LogWarning($"Consent update failed: {updateError.Message}");
                    StartIfAllowed();
                    return;
                }
                ConsentForm.LoadAndShowConsentFormIfRequired(formError => OnMain(() =>
                {
                    if (formError != null) Debug.LogWarning($"Consent form failed: {formError.Message}");
                    StartIfAllowed();
                }));
            }));

            // Consent given in an earlier session already allows requests, so ads need not wait for the round-trip.
            StartIfAllowed();
        }

        // The SDK calls back on its own threads; the game's UI and state are main-thread only.
        static void OnMain(Action action) => MobileAdsEventExecutor.ExecuteInUpdate(action);

        void StartIfAllowed()
        {
            if (started || !ConsentInformation.CanRequestAds()) return;
            started = true;
            MobileAds.Initialize(_ => OnMain(() =>
            {
                foreach (RewardedPlacement placement in Enum.GetValues(typeof(RewardedPlacement)))
                    LoadRewarded(placement);
            }));
        }

        void LoadRewarded(RewardedPlacement placement)
        {
            if (!started || loadingRewarded.Contains(placement) || rewarded.ContainsKey(placement)) return;
            loadingRewarded.Add(placement);
            RewardedAd.Load(settings.RewardedId(placement), new AdRequest(), (ad, error) => OnMain(() =>
            {
                loadingRewarded.Remove(placement);
                if (error != null) Debug.LogWarning($"Rewarded ad for {placement} failed to load: {error.GetMessage()}");
                if (ad != null) rewarded[placement] = ad;
            }));
        }

        public void ShowRewarded(RewardedPlacement placement, Action<bool> onReward)
        {
            if (!rewarded.TryGetValue(placement, out RewardedAd ad) || !ad.CanShowAd())
            {
                // An expired ad can no longer show, so it is dropped and a fresh one requested.
                if (ad != null)
                {
                    rewarded.Remove(placement);
                    ad.Destroy();
                }
                LoadRewarded(placement);
                onReward?.Invoke(false);
                return;
            }

            rewarded.Remove(placement);
            bool earned = false, finished = false;

            // Close and fail can both arrive for one ad, and the reward lands before either.
            void Finish()
            {
                if (finished) return;
                finished = true;
                ad.Destroy();
                onReward?.Invoke(earned);
                LoadRewarded(placement);
            }

            ad.OnAdFullScreenContentClosed += () => OnMain(Finish);
            ad.OnAdFullScreenContentFailed += _ => OnMain(Finish);
            ad.Show(_ => OnMain(() => earned = true));
        }

        public void ShowPrivacyOptions()
        {
            if (ConsentInformation.PrivacyOptionsRequirementStatus != PrivacyOptionsRequirementStatus.Required)
            {
                Application.OpenURL(AdSettings.PrivacyPolicyUrl);
                return;
            }

            ConsentForm.ShowPrivacyOptionsForm(error => OnMain(() =>
            {
                if (error != null) Application.OpenURL(AdSettings.PrivacyPolicyUrl);
                StartIfAllowed();
            }));
        }
    }
}
