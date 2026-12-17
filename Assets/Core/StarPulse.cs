using System;

namespace EchoLocation.Core
{
    // The player's "star in the night sky" pulse: a slow breath with a
    // faster, smaller shimmer on top, so it twinkles instead of ticking like
    // a metronome. Returns 0..1 (0 = dimmest, 1 = brightest). The shimmer
    // period is not a whole multiple of the breath, so the two never lock
    // into an obvious repeating beat.
    public static class StarPulse
    {
        public const float ShimmerShare = 0.25f;
        public const float ShimmerRatio = 2.618f;

        public static float Brightness(float time, float period)
        {
            if (period <= 0f) return 1f;
            float phase = 2f * MathF.PI * time / period;
            float breath = 0.5f + 0.5f * MathF.Sin(phase);
            float shimmer = 0.5f + 0.5f * MathF.Sin(phase * ShimmerRatio + 1.3f);
            return (1f - ShimmerShare) * breath + ShimmerShare * shimmer;
        }
    }
}
