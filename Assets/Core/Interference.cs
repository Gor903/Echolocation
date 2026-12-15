using System;

namespace EchoLocation.Core
{
    // Concave-corner interference (docs/ECHO-WAVE-LIFECYCLE.md phase 1, "the
    // reverse case" - a corner facing away from the player, like the inside
    // of a box or niche): the reflected field off a flat edge equals the
    // direct field of the player's mirror image across that edge's line.
    // Superposing the direct source and its mirror images gives the
    // constructive/destructive pattern a real wall notch should show.
    //
    // Deliberate simplification, named here and in TuningData: this uses a
    // stylized pseudo-wavelength (TuningData.InterferenceWavelength,
    // default ~1.0m), not the real 2-50cm acoustic wavelengths - at true
    // wavelengths the fringe period is below the 0.25m sample spacing and
    // the pattern aliases into noise.
    public static class Interference
    {
        // edgeNormal must be unit length.
        public static Vec2 MirrorSource(Vec2 source, Vec2 edgePoint, Vec2 edgeNormal)
            => source - edgeNormal * (2f * Vec2.Dot(source - edgePoint, edgeNormal));

        public readonly struct PathContribution
        {
            public readonly float Length;
            public readonly float Amplitude;

            public PathContribution(float length, float amplitude)
            {
                Length = length;
                Amplitude = amplitude;
            }
        }

        public static (float amplitude, float strongest) Superpose(PathContribution[] paths, float wavelength)
        {
            float re = 0f, im = 0f, strongest = 0f;
            foreach (var p in paths)
            {
                float phase = 2f * MathF.PI * p.Length / wavelength;
                re += p.Amplitude * MathF.Cos(phase);
                im += p.Amplitude * MathF.Sin(phase);
                if (p.Amplitude > strongest) strongest = p.Amplitude;
            }
            float amplitude = MathF.Sqrt(re * re + im * im);
            return (amplitude, strongest);
        }

        // Baseline is deliberately the strongest single path, not the
        // incoherent sum: two equal-amplitude paths then give gain 2.0 fully
        // constructive, 0.0 fully destructive - reads as "brighter where
        // reinforcing, dark where cancelling", not just always dimmer.
        // depth = 0 fully disables the feature (gain always 1) - the
        // rollback switch.
        public static float Gain(float amplitude, float strongest, float depth, float minGain, float maxGain)
        {
            float raw = strongest > 0f ? amplitude / strongest : 1f;
            float gain = 1f + (raw - 1f) * depth;
            return Math.Clamp(gain, minGain, maxGain);
        }

        // Mirror-image path amplitude for one reflected contribution off a
        // wall edge with the given reflectivity - the same bounceKeep cut
        // every real bounce takes (see WaveMath.ReflectedBudget), scaled by
        // the edge's own reflectivity on top of the usual distance falloff.
        // reflectivity=1 reproduces the old hardcoded-fully-reflective
        // formula exactly (multiply-by-one) - the regression guard for the
        // hotel-corridor feature's per-edge reflectivity wiring.
        public static float MirrorAmplitude(float bounceKeep, float reflectivity, float pathLength, float lifeDistance, float distanceFadeStart)
            => bounceKeep * reflectivity * WaveMath.DistanceFalloff(pathLength, lifeDistance, distanceFadeStart);

        // Physics-intent wrapper: a concave corner (an acoustic niche, two
        // edges meeting at an interior angle < 180 degrees) is the opposite
        // of a reflex vertex of the room polygon.
        public static bool IsConcaveVertex(Polygon polygon, int i) => !polygon.IsReflex(i);
    }
}
