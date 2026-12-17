using System;

namespace EchoLocation.Core
{
    // Pure numeric rules for the wave: attenuation, lifetime, ring brightness.
    public static class WaveMath
    {
        private static readonly float[] RingStrengths = { 1.00f, 0.60f, 0.35f, 0.18f };

        // Legacy fixed-keep overload: kept so any caller not yet migrated to
        // the configured-keep overload below still works unchanged.
        public static float BounceAttenuation(int bounces) => MathF.Pow(0.6f, bounces);

        public static float BounceAttenuation(int bounces, float bounceKeep) => MathF.Pow(bounceKeep, bounces);

        // Rule А of docs/ECHO-WAVE-LIFECYCLE.md: a bounce at hitDistance
        // keeps bounceKeep * reflectivity of the remaining travel
        // (lifeDistance - hitDistance). Returns where the reflected wave
        // ends; a fully absorbing surface (r=0) leaves hitDistance itself.
        public static float ReflectedBudget(float hitDistance, float life, float bounceKeep, float reflectivity)
            => hitDistance + bounceKeep * reflectivity * (life - hitDistance);

        // How far an echo can travel on its way back after touching a
        // surface at hitDistance (outbound) - the same bounceKeep cut rule А
        // applies, since the return leg is physically the same kind of
        // reflection as any other bounce: ReflectedBudget(hitDistance, life, bounceKeep,
        // reflectivity 1) - hitDistance, simplified. A reveal must
        // not fire unless this is at least the straight-line distance back
        // to the player - otherwise the echo runs out of travel before it
        // arrives and was never actually heard.
        public static float EchoReturnBudget(float outbound, float lifeDistance, float bounceKeep)
            => Math.Max(0f, bounceKeep * (lifeDistance - outbound));

        public static float RingStrength(int ring) => RingStrengths[ring];

        // Life is a time budget, not a room-relative distance: a wave simply
        // travels at waveSpeed for lifeSeconds, then it's done. A short
        // lifeSeconds relative to the room means distant walls may fall
        // outside echo range entirely - that's an intentional tuning
        // trade-off, not a bug.
        public static float LifeDistance(float waveSpeed, float lifeSeconds) => waveSpeed * lifeSeconds;

        // Full strength until fadeStart of the life distance, then a linear ramp to zero at life.
        public static float DistanceFalloff(float travelled, float life, float fadeStart)
        {
            if (travelled <= 0f) return 1f;
            if (travelled >= life) return 0f;
            float t = travelled / life;
            if (t <= fadeStart) return 1f;
            return 1f - (t - fadeStart) / (1f - fadeStart);
        }

        // findings.txt: "wave should be visible while his whole life, it is
        // getting weaker and tinier and dimmer, but will be visible for whole
        // life". DistanceFalloff ramps to exactly 0 at the life distance, so
        // with distanceFadeStart = 0 the last stretch of the ring drew at a
        // few percent alpha and read as already gone. RingLifeAlpha keeps
        // the same monotonic fade but lands on minAlpha (never 0) at the
        // last moment of life, then cuts to 0 once life is over.
        public static float RingLifeAlpha(float travelled, float life, float fadeStart, float minAlpha)
        {
            if (travelled < 0f || travelled > life) return 0f;
            float m = Math.Clamp(minAlpha, 0f, 1f);
            return m + (1f - m) * DistanceFalloff(travelled, life, fadeStart);
        }

        // "tinier": the ring line thins linearly from full width at the
        // voice press to endWidthScale of it at the end of life.
        public static float RingWidthScale(float travelled, float life, float endWidthScale)
        {
            if (life <= 0f) return 1f;
            float t = Math.Clamp(travelled / life, 0f, 1f);
            float e = Math.Clamp(endWidthScale, 0f, 1f);
            return 1f + (e - 1f) * t;
        }

    }
}
