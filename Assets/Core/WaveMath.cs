using System;

namespace EchoLocation.Core
{
    // Pure numeric rules for the wave: attenuation, lifetime, ring brightness.
    public static class WaveMath
    {
        private static readonly float[] RingStrengths = { 1.00f, 0.60f, 0.35f, 0.18f };

        public static float BounceAttenuation(int bounces) => MathF.Pow(0.6f, bounces);

        public static bool IsDrawn(int bounces, float travelled, float life)
            => bounces <= 2 && travelled >= 0f && travelled <= life;

        public static float RingStrength(int ring) => RingStrengths[ring];

        public static float LifeDistance(float roomWidth) => 1.5f * roomWidth;

        // Full strength until fadeStart of the life distance, then a linear ramp to zero at life.
        public static float DistanceFalloff(float travelled, float life, float fadeStart)
        {
            if (travelled <= 0f) return 1f;
            if (travelled >= life) return 0f;
            float t = travelled / life;
            if (t <= fadeStart) return 1f;
            return 1f - (t - fadeStart) / (1f - fadeStart);
        }

        public static float CombinedAlpha(int ring, int bounces, float travelled, float life)
            => RingStrength(ring) * BounceAttenuation(bounces) * DistanceFalloff(travelled, life, 0.6f);

        // Strongest at the lit edge of a diffraction fan (u=0), weakest in deep shadow (u=1).
        public static float DiffractionAttenuation(float u) => 0.85f - 0.5f * u;
    }
}
