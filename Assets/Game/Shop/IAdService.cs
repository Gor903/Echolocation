using System;

namespace EchoLocation.Game
{
    public enum RewardedPlacement
    {
        UnlockPack,
    }

    // The single ad seam (as in Gor's 2048), so the game builds, runs and tests with no ad SDK.
    public interface IAdService
    {
        void Init();

        // Called with false on no fill, no network or a dismissed ad.
        void ShowRewarded(RewardedPlacement placement, Action<bool> onReward);

        void ShowPrivacyOptions();
    }
}
