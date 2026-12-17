using System;

namespace EchoLocation.Core
{
    // Procedural soft, breathy low "huuu" tone used for the player's voice and its
    // echoes (replaces the old white-noise click). A sum of decaying
    // harmonics on a low fundamental, a small upward pitch scoop at the
    // start (the way a blown horn settles onto its note), slow vibrato, a
    // touch of breath noise, then a one-pole low-pass so it stays dull and
    // muffled rather than bright. Pure maths so EditMode tests can check it.
    public static class HornSynth
    {
        public struct Settings
        {
            public float FundamentalHz;
            public float DurationSeconds;
            public float AttackSeconds;
            public float ReleaseSeconds;
            // 0 = flat sustain then release; >0 = exponential decay rate (1/s) after the attack.
            public float DecayPerSecond;
            public float ScoopSemitones;
            public float ScoopSeconds;
            public float VibratoHz;
            public float VibratoDepth;
            public float BreathNoise;
            public float ToneCutoffHz;
            public float Peak;
            // Harmonic k is weighted 1/k^HarmonicRolloff: higher = rounder, more "oo".
            public float HarmonicRolloff;
        }

        // The player's own call: a full, sustained horn blast.
        public static Settings Voice => new Settings
        {
            FundamentalHz = 110f,     // A2
            DurationSeconds = 0.95f,
            AttackSeconds = 0.2f,     // slow swell in, no hard start
            ReleaseSeconds = 0.45f,
            DecayPerSecond = 0f,
            ScoopSemitones = 0.7f,
            ScoopSeconds = 0.2f,
            VibratoHz = 4.5f,
            VibratoDepth = 0.005f,
            BreathNoise = 0.12f,      // airy "h" in "huuu"
            ToneCutoffHz = 520f,
            Peak = 0.7f,
            HarmonicRolloff = 2.4f,
        };

        // A returning echo: the same horn timbre, but a short, soft swell
        // that dies away, so many echoes overlapping stay a low rumble
        // instead of a wall of sound.
        public static Settings Echo => new Settings
        {
            FundamentalHz = 110f,
            DurationSeconds = 0.45f,
            AttackSeconds = 0.07f,
            ReleaseSeconds = 0.15f,
            DecayPerSecond = 6f,
            ScoopSemitones = 0f,
            ScoopSeconds = 0f,
            VibratoHz = 4.5f,
            VibratoDepth = 0.004f,
            BreathNoise = 0.08f,
            ToneCutoffHz = 450f,
            Peak = 0.65f,
            HarmonicRolloff = 2.6f,
        };

        private const int Harmonics = 10;

        public static float[] Generate(Settings s, int sampleRate, int seed = 1)
        {
            int n = Math.Max(1, (int)Math.Ceiling(sampleRate * s.DurationSeconds));
            var data = new float[n];
            var rng = new Random(seed);
            double phase = 0;
            float dt = 1f / sampleRate;

            for (int i = 0; i < n; i++)
            {
                float t = i * dt;

                float scoop = 0f;
                if (s.ScoopSeconds > 0f && t < s.ScoopSeconds)
                {
                    float u = 1f - t / s.ScoopSeconds;
                    scoop = -s.ScoopSemitones * u * u;
                }
                float freq = s.FundamentalHz * MathF.Pow(2f, scoop / 12f)
                             * (1f + s.VibratoDepth * MathF.Sin(2f * MathF.PI * s.VibratoHz * t));
                phase += 2.0 * Math.PI * freq * dt;

                float tone = 0f;
                for (int k = 1; k <= Harmonics; k++)
                {
                    tone += MathF.Sin((float)(phase * k)) / MathF.Pow(k, s.HarmonicRolloff);
                }
                tone += s.BreathNoise * 4f * (float)(rng.NextDouble() * 2.0 - 1.0);

                data[i] = tone * Envelope(s, t);
            }

            LowPass(data, s.ToneCutoffHz, sampleRate);
            LowPass(data, s.ToneCutoffHz, sampleRate); // two poles: rounder, more "through a wall"
            Normalize(data, s.Peak);
            return data;
        }

        public static float Envelope(Settings s, float t)
        {
            if (t < 0f || t >= s.DurationSeconds) return 0f;
            float a = s.AttackSeconds > 0f ? Math.Clamp(t / s.AttackSeconds, 0f, 1f) : 1f;
            a = a * a * (3f - 2f * a);
            float body = s.DecayPerSecond > 0f ? MathF.Exp(-s.DecayPerSecond * MathF.Max(0f, t - s.AttackSeconds)) : 1f;
            float tail = s.DurationSeconds - t;
            float r = s.ReleaseSeconds > 0f ? Math.Clamp(tail / s.ReleaseSeconds, 0f, 1f) : 1f;
            return a * body * r;
        }

        public static void LowPass(float[] data, float cutoffHz, int sampleRate)
        {
            float alpha = 1f - MathF.Exp(-2f * MathF.PI * cutoffHz / sampleRate);
            float y = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                y += alpha * (data[i] - y);
                data[i] = y;
            }
        }

        private static void Normalize(float[] data, float peak)
        {
            float max = 0f;
            for (int i = 0; i < data.Length; i++) max = MathF.Max(max, MathF.Abs(data[i]));
            if (max <= 0f) return;
            float g = peak / max;
            for (int i = 0; i < data.Length; i++) data[i] *= g;
        }
    }
}
