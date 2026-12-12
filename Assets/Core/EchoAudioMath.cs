using System;

namespace EchoLocation.Core
{
    // Volume and low-pass cutoff for a single echo audio cue, driven by
    // distance and bounce count rather than a full HRTF/material model.
    public static class EchoAudioMath
    {
        private const float FullBandwidthHz = 18000f;
        private const float FloorHz = 700f;

        public static float CutoffHz(float distance, float life, int bounces)
        {
            float k = Math.Clamp(0.7f * distance / life + 0.15f * bounces, 0f, 1f);
            return FullBandwidthHz + (FloorHz - FullBandwidthHz) * k;
        }

        // fadeStart is threaded in from the same tuning value the visual
        // fade uses (TuningData.DistanceFadeStart), instead of a hardcoded
        // 0.6 - see docs/ECHO-WAVE-LIFECYCLE.md's "Заметки" note that audio
        // and visual used to fade on different curves. audioFadeGamma
        // applies a perceptual exponent on top of the same curve family so
        // distant echoes don't go silent too fast (gamma < 1 keeps mid-
        // distance echoes more audible than the raw linear falloff would).
        // interferenceGain multiplies in a concave-corner constructive/
        // destructive modulation (option (b): never creates a reveal on its
        // own, only scales a volume that otherwise already applies).
        public static float Volume(float baseVolume, int bounces, float travelled, float life, float reflectivity,
            float fadeStart = 0.6f, float audioFadeGamma = 1f, float interferenceGain = 1f)
        {
            float falloff = MathF.Pow(WaveMath.DistanceFalloff(travelled, life, fadeStart), audioFadeGamma);
            float volume = baseVolume * WaveMath.BounceAttenuation(bounces) * falloff * reflectivity * interferenceGain;
            return Math.Clamp(volume, 0f, 1f);
        }
    }
}
