using System;

namespace EchoLocation.Core
{
    // Volume and low-pass cutoff for a single echo audio cue, driven by
    // distance rather than a full HRTF/material model.
    public static class EchoAudioMath
    {
        private const float FullBandwidthHz = 18000f;
        private const float FloorHz = 700f;

        // Stage 4: the fixed cutoffs EchoAudio pre-filters its click clip
        // variants at (one-pole low-pass, baked once in Awake()) instead of
        // a per-voice AudioLowPassFilter driven every echo.
        public static readonly float[] BakedCutoffsHz = { 18000f, 8000f, 3000f, 900f };

        public static float CutoffHz(float distance, float life)
        {
            float k = Math.Clamp(0.7f * distance / life, 0f, 1f);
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

        // fadeStart is the same tuning value the visual ring fade uses, so
        // audio and picture fade on one curve; audioFadeGamma (< 1) keeps
        // mid-distance echoes more audible than the raw linear falloff.
        public static float Volume(float travelled, float life, float reflectivity, float fadeStart, float audioFadeGamma = 1f)
        {
            float falloff = MathF.Pow(WaveMath.DistanceFalloff(travelled, life, fadeStart), audioFadeGamma);
            return Math.Clamp(falloff * reflectivity, 0f, 1f);
        }
    }
}
