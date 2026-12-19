using System.Collections.Generic;
using UnityEngine;

namespace EchoLocation.Game
{
    public enum StringKey
    {
        Title,
        StartButton,
        HeadphonesNotice,
        PauseResume,
        PauseQuit,
        SoundLabel,
        SoundWaterDrop,
        SoundSonar,
        SoundGlassBell,
        LevelTitle,
        WaveCounter,
        LevelComplete,
        AllLevelsComplete,
        WavesUsed,
        NextLevel,
        PlayAgain,
        Retry,
        RestartLevel,
        KeyCounter,
        TouchedRed,
        Paused,
        SignalLost,
        RedIsDeadly,
        TouchedRedOnLevel,
        TryAgain,
        Menu,
        HudLevel,
        LevelChoice,
        ThreeStarsAt,
        StarTotal,
        ChooseLevel,
        Back,
        LevelTileNumber,
        MoreLevels,
        LoadingLevels,
        NoNewLevels,
        NoConnection,
        NeedsGameUpdate,
        LevelsAdded,
        PagePrev,
        PageNext,
        ConnectToDownload,
        Ok,
        Settings,
        ExitTwinkleLabel,
        SwitchOn,
        SwitchOff,
        PackLevels,
        PackComingOn,
        PackComingSoon,
        PackEarlyAccess,
        PackEarlyAccessLastDay,
        PackFreeWithAd,
        PackFree,
        PackAfterPrevious,
        BuyPack,
        BuyPackNoPrice,
        WatchAd,
        AdNotReady,
        StoreUnavailable,
        PurchasePending,
        PurchaseFailed,
        RestorePurchases,
        PurchasesRestored,
        Close,
        Privacy,
    }

    // One table per language. v1 ships English only (docs/DECISIONS.md), but
    // the lookup already resolves by system locale with an English fallback,
    // so adding a language later is "add a table to ByLanguage", not a
    // rewrite - this is the phase-6 gate, not the string count.
    public static class Strings
    {
        private static readonly Dictionary<StringKey, string> English = new()
        {
            { StringKey.Title, "Echolocation" },
            { StringKey.StartButton, "Start" },
            { StringKey.HeadphonesNotice, "Headphones required" },
            { StringKey.PauseResume, "Resume" },
            { StringKey.PauseQuit, "Quit to menu" },
            { StringKey.SoundLabel, "Sound" },
            { StringKey.SoundWaterDrop, "Water drop" },
            { StringKey.SoundSonar, "Sonar" },
            { StringKey.SoundGlassBell, "Glass bell" },
            // {0} level number, {1} level name.
            { StringKey.LevelTitle, "Level {0}: {1}" },
            { StringKey.WaveCounter, "Waves {0:00}" },
            { StringKey.LevelComplete, "Level complete" },
            { StringKey.AllLevelsComplete, "All levels complete" },
            { StringKey.WavesUsed, "Waves used {0:00}" },
            { StringKey.NextLevel, "Next level" },
            { StringKey.PlayAgain, "Play again" },
            { StringKey.Retry, "Retry" },
            { StringKey.RestartLevel, "Restart" },
            // {0} keys picked up, {1} keys in the level.
            { StringKey.KeyCounter, "Keys {0} / {1}" },
            { StringKey.TouchedRed, "Red is deadly. Try again" },
            { StringKey.Paused, "Paused" },
            { StringKey.SignalLost, "Signal lost" },
            { StringKey.RedIsDeadly, "Red is deadly" },
            // {0} level number.
            { StringKey.TouchedRedOnLevel, "You touched red · Level {0:00}" },
            { StringKey.TryAgain, "Try again" },
            { StringKey.Menu, "Menu" },
            // In-game top-left line: {0} level number, {1} level name.
            { StringKey.HudLevel, "Lvl {0:00} · {1}" },
            // Start screen level picker: {0} level number.
            { StringKey.LevelChoice, "Level {0:00}" },
            // {0} waves needed for three stars.
            { StringKey.ThreeStarsAt, "3 stars at {0:00}" },
            // {0} stars earned, {1} stars possible.
            { StringKey.StarTotal, "{0} / {1}" },
            // Level select screen title and its back button.
            { StringKey.ChooseLevel, "Choose level" },
            { StringKey.Back, "Back" },
            // Level select tile: {0} level number.
            { StringKey.LevelTileNumber, "{0:00}" },
            // Downloading the next level pack (CloudLevels).
            { StringKey.MoreLevels, "More levels" },
            { StringKey.LoadingLevels, "Loading..." },
            { StringKey.NoNewLevels, "No new levels yet" },
            { StringKey.NoConnection, "No connection" },
            { StringKey.NeedsGameUpdate, "Update the game" },
            // {0} levels added.
            { StringKey.LevelsAdded, "+{0} levels" },
            // Level select page buttons.
            { StringKey.PagePrev, "<" },
            { StringKey.PageNext, ">" },
            // Box shown when MORE LEVELS finds no internet.
            { StringKey.ConnectToDownload, "Turn on Wi-Fi or mobile data to download new levels" },
            { StringKey.Ok, "OK" },
            // Settings screen (start menu and pause menu).
            { StringKey.Settings, "Settings" },
            // The exit's twinkle every 2.5 s: "Exit twinkle: On".
            { StringKey.ExitTwinkleLabel, "Exit twinkle" },
            { StringKey.SwitchOn, "On" },
            { StringKey.SwitchOff, "Off" },
            // Level packs box (PackOfferPanel). {0} level range "41-80".
            { StringKey.PackLevels, "Levels {0}" },
            // {0} release day "5 Jan".
            { StringKey.PackComingOn, "Coming {0}" },
            { StringKey.PackComingSoon, "Coming soon" },
            // {0} days until one ad unlocks it.
            { StringKey.PackEarlyAccess, "Early access · free with an ad in {0} days" },
            { StringKey.PackEarlyAccessLastDay, "Early access · free with an ad tomorrow" },
            { StringKey.PackFreeWithAd, "Free · watch one ad" },
            { StringKey.PackFree, "Free" },
            { StringKey.PackAfterPrevious, "Opens after the pack before it" },
            // {0} store price "$0.99".
            { StringKey.BuyPack, "Buy {0}" },
            { StringKey.BuyPackNoPrice, "Buy" },
            { StringKey.WatchAd, "Watch ad" },
            { StringKey.AdNotReady, "No ad right now. Try again soon" },
            { StringKey.StoreUnavailable, "Store not available. Try again soon" },
            { StringKey.PurchasePending, "Payment pending. The pack opens when it clears" },
            { StringKey.PurchaseFailed, "Purchase did not go through" },
            { StringKey.RestorePurchases, "Restore purchases" },
            { StringKey.PurchasesRestored, "Purchases restored" },
            { StringKey.Close, "Close" },
            { StringKey.Privacy, "Privacy" },
        };

        private static readonly Dictionary<SystemLanguage, Dictionary<StringKey, string>> ByLanguage = new()
        {
            { SystemLanguage.English, English },
        };

        public static SystemLanguage CurrentLanguage { get; } = Resolve(Application.systemLanguage);

        public static string Get(StringKey key)
        {
            var table = ByLanguage.TryGetValue(CurrentLanguage, out var t) ? t : English;
            return table.TryGetValue(key, out var s) ? s : English[key];
        }

        public static string Format(StringKey key, params object[] args) => string.Format(Get(key), args);

        private static SystemLanguage Resolve(SystemLanguage systemLanguage) =>
            ByLanguage.ContainsKey(systemLanguage) ? systemLanguage : SystemLanguage.English;
    }
}
