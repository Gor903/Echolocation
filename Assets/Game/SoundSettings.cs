using System;
using UnityEngine;
using EchoLocation.Core;

namespace EchoLocation.Game
{
    // The player's chosen call/echo sound, saved between sessions in
    // PlayerPrefs. EchoAudio listens to Changed and rebuilds its clips.
    public static class SoundSettings
    {
        private const string Key = "echoSound";

        public static event Action<EchoSound> Changed;

        public static EchoSound Current => EchoSounds.FromSaved(PlayerPrefs.GetInt(Key, (int)EchoSounds.Default));

        public static void Set(EchoSound sound)
        {
            PlayerPrefs.SetInt(Key, (int)sound);
            PlayerPrefs.Save();
            Changed?.Invoke(sound);
        }

        public static string DisplayName(EchoSound sound)
        {
            switch (sound)
            {
                case EchoSound.Sonar: return Strings.Get(StringKey.SoundSonar);
                case EchoSound.GlassBell: return Strings.Get(StringKey.SoundGlassBell);
                default: return Strings.Get(StringKey.SoundWaterDrop);
            }
        }

        public static string Label(EchoSound sound) => $"{Strings.Get(StringKey.SoundLabel)}: {DisplayName(sound)}";

        // The exit's twinkle every 2.5 s (FloorMarker's beacon), on by
        // default. Off silences only the sound: the hint light beside the
        // player and the exit's waves stay.
        private const string ExitTwinkleKey = "exitTwinkle";

        public static bool ExitTwinkle
        {
            get => PlayerPrefs.GetInt(ExitTwinkleKey, 1) != 0;
            set
            {
                PlayerPrefs.SetInt(ExitTwinkleKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        public static string ExitTwinkleLabel(bool on) =>
            $"{Strings.Get(StringKey.ExitTwinkleLabel)}: {Strings.Get(on ? StringKey.SwitchOn : StringKey.SwitchOff)}";
    }
}
