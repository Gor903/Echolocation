using System;
using UnityEngine;

namespace EchoLocation.Game
{
    // No SDK, no network. In the editor a rewarded "ad" is granted at once,
    // so the unlock flow can be tried by hand; elsewhere it fails like a no-fill.
    public sealed class NullAdService : IAdService
    {
        private readonly bool _grant;

        public NullAdService(bool grant) => _grant = grant;

        public void Init() { }

        public void ShowRewarded(RewardedPlacement placement, Action<bool> onReward)
        {
            if (_grant) Debug.Log($"Ads: pretend rewarded ad for {placement} watched (editor)");
            onReward?.Invoke(_grant);
        }

        public void ShowPrivacyOptions() => Application.OpenURL(AdSettings.PrivacyPolicyUrl);
    }
}
