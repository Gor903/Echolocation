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

        public static float Volume(float baseVolume, int bounces, float travelled, float life, float reflectivity)
            => baseVolume * WaveMath.BounceAttenuation(bounces) * WaveMath.DistanceFalloff(travelled, life, 0.6f) * reflectivity;
    }
}
