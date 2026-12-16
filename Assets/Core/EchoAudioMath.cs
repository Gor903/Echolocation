using System;

namespace EchoLocation.Core
{
    // Volume and low-pass cutoff for a single echo audio cue, driven by
    // distance and bounce count rather than a full HRTF/material model.
    public static class EchoAudioMath
    {
        private const float FullBandwidthHz = 18000f;
        private const float FloorHz = 700f;

        // Stage 4: the fixed cutoffs EchoAudio pre-filters its click clip
        // variants at (one-pole low-pass, baked once in Awake()) instead of
        // a per-voice AudioLowPassFilter driven every echo.
        public static readonly float[] BakedCutoffsHz = { 18000f, 8000f, 3000f, 900f };

        public static float CutoffHz(float distance, float life, int bounces)
        {
            float k = Math.Clamp(0.7f * distance / life + 0.15f * bounces, 0f, 1f);
            return FullBandwidthHz + (FloorHz - FullBandwidthHz) * k;
        }

        // Nearest-baked-cutoff lookup: variantCount lets a caller shrink how
        // many of BakedCutoffsHz's entries are actually in play (clamped to
        // [1, BakedCutoffsHz.Length]) without changing the table itself.
        public static int ClipVariant(float cutoffHz, int variantCount)
        {
            int count = Math.Clamp(variantCount, 1, BakedCutoffsHz.Length);
            int best = 0;
            float bestDiff = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                float diff = MathF.Abs(BakedCutoffsHz[i] - cutoffHz);
                if (diff < bestDiff)
                {
                    bestDiff = diff;
                    best = i;
                }
            }
            return best;
        }

        // fadeStart is threaded in from the same tuning value the visual
        // fade uses (TuningData.DistanceFadeStart), instead of a hardcoded
        // 0.6 - see docs/ECHO-WAVE-LIFECYCLE.md's "Заметки" note that audio
        // and visual used to fade on different curves. audioFadeGamma
        // applies a perceptual exponent on top of the same curve family so
        // distant echoes don't go silent too fast (gamma < 1 keeps mid-
        // distance echoes more audible than the raw linear falloff would).
        // Stage 4: the interferenceGain parameter this used to carry is
        // gone - a caller that still wants it (the pre-Stage-4 scheduler
        // path, until Stage 6 deletes it) pre-multiplies it into
        // reflectivity itself before calling in; the maths is identical
        // either way, only the call shape changed.
        public static float Volume(float baseVolume, int bounces, float travelled, float life, float reflectivity,
            float fadeStart = 0.6f, float audioFadeGamma = 1f)
        {
            float falloff = MathF.Pow(WaveMath.DistanceFalloff(travelled, life, fadeStart), audioFadeGamma);
            float volume = baseVolume * WaveMath.BounceAttenuation(bounces) * falloff * reflectivity;
            return Math.Clamp(volume, 0f, 1f);
        }
    }
}
