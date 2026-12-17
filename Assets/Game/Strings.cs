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
            { StringKey.PauseQuit, "Quit" },
            { StringKey.SoundLabel, "Sound" },
            { StringKey.SoundWaterDrop, "Water drop" },
            { StringKey.SoundSonar, "Sonar" },
            { StringKey.SoundGlassBell, "Glass bell" },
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

        private static SystemLanguage Resolve(SystemLanguage systemLanguage) =>
            ByLanguage.ContainsKey(systemLanguage) ? systemLanguage : SystemLanguage.English;
    }
}
