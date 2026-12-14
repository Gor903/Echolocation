using System;

namespace EchoLocation.Core
{
    // The reveal stripe's cross-section brightness curve: exponential decay,
    // not linear - a real glow stays bright near its source edge and tapers
    // into a long soft tail rather than ramping down at a constant rate and
    // stopping abruptly. t=0 is the wall-facing edge (full strength), t=1 is
    // the stripe's outer edge.
    public static class GradientFalloff
    {
        public static float Alpha(float t, float decay)
        {
            float clamped = t < 0f ? 0f : (t > 1f ? 1f : t);
            return MathF.Exp(-decay * clamped);
        }
    }
}
