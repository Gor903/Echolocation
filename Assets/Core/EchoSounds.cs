using System;

namespace EchoLocation.Core
{
    // The sounds the player can pick for their call and its echoes. Order is
    // the order the in-game setting cycles through; the saved value is the
    // int, so append new sounds at the end.
    public enum EchoSound
    {
        WaterDrop = 0,
        Sonar = 1,
        GlassBell = 2,
    }

    // Procedural clips for each EchoSound: pure maths (engine-free) so
    // EditMode tests can check them. Call = the player's own sound; Echo =
    // what a wall sends back (same sound, slightly lower). EchoAudio bakes
    // its distance low-pass on top of the echo clip.
    public static class EchoSounds
    {
        public const EchoSound Default = EchoSound.WaterDrop;
        public const float EchoPitch = 0.92f;

        public static int Count => 3;

        public static EchoSound Next(EchoSound s) => (EchoSound)(((int)s + 1) % Count);

        public static EchoSound FromSaved(int value) =>
            value >= 0 && value < Count ? (EchoSound)value : Default;

        public static float[] Call(EchoSound s, int sampleRate) => Make(s, 1f, sampleRate);

        public static float[] Echo(EchoSound s, int sampleRate) => Make(s, EchoPitch, sampleRate);

        private static float[] Make(EchoSound s, float pitch, int rate)
        {
            float[] d;
            switch (s)
            {
                case EchoSound.Sonar:
                    d = Sonar(pitch, rate);
                    d = Reverb(d, rate, wet: 0.18f, tailSeconds: 0.6f);
                    break;
                case EchoSound.GlassBell:
                    d = Bell(pitch, rate);
                    break;
                default:
                    d = Drop(pitch, rate);
                    d = Reverb(d, rate, wet: 0.45f, tailSeconds: 1.1f);
                    break;
            }
            FadeEdges(d, rate);
            Normalize(d, 0.9f);
            return d;
        }

        // Submarine-style "pinggg": near-pure sine, instant attack, long tail.
        private static float[] Sonar(float pitch, int rate)
        {
            int n = (int)(rate * 1.4f);
            var d = new float[n];
            float f = 1250f * pitch;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / rate;
                float env = MathF.Min(t / 0.004f, 1f) * MathF.Exp(-t * 3.2f);
                float x = MathF.Sin(2f * MathF.PI * f * t)
                          + 0.12f * MathF.Sin(4f * MathF.PI * f * t) * MathF.Exp(-t * 8f);
                d[i] = x * env;
            }
            return d;
        }

        // Struck glass bell: a few inharmonic partials, each fading at its
        // own rate, plus a slightly detuned copy of the fundamental for the
        // slow shimmer.
        private static readonly float[,] BellPartials =
        {
            // ratio, amplitude, decay per second
            { 1f, 1f, 1.6f },
            { 2f, 0.45f, 2.4f },
            { 2.76f, 0.3f, 3.5f },
            { 5.4f, 0.15f, 6f },
            { 1.003f, 0.6f, 1.6f },
        };

        private static float[] Bell(float pitch, int rate)
        {
            int n = (int)(rate * 2.2f);
            var d = new float[n];
            float f = 523f * pitch;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / rate;
                float x = 0f;
                for (int p = 0; p < BellPartials.GetLength(0); p++)
                {
                    x += BellPartials[p, 1] * MathF.Sin(2f * MathF.PI * f * BellPartials[p, 0] * t)
                         * MathF.Exp(-t * BellPartials[p, 2]);
                }
                d[i] = x * MathF.Min(t / 0.003f, 1f);
            }
            return d;
        }

        // Water drop "plip": a short sine whose pitch sweeps up fast.
        private static float[] Drop(float pitch, int rate)
        {
            int n = (int)(rate * 0.25f);
            var d = new float[n];
            double phase = 0;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / rate;
                float f = (900f + 1400f * (1f - MathF.Exp(-t * 40f))) * pitch;
                phase += 2.0 * Math.PI * f / rate;
                d[i] = (float)Math.Sin(phase) * MathF.Min(t / 0.002f, 1f) * MathF.Exp(-t * 28f);
            }
            return d;
        }

        // Small Schroeder reverb (4 combs + 2 all-passes): a cave/room tail
        // in linear time, so building clips at startup stays cheap.
        public static float[] Reverb(float[] dry, int rate, float wet, float tailSeconds)
        {
            int n = dry.Length + (int)(rate * tailSeconds);
            var input = new float[n];
            Array.Copy(dry, input, dry.Length);
            var acc = new float[n];

            float scale = rate / 44100f;
            int[] combs = { 1557, 1617, 1491, 1422 };
            float feedback = 0.80f;
            foreach (int c in combs)
            {
                int len = Math.Max(1, (int)(c * scale));
                var buf = new float[len];
                int k = 0;
                float damp = 0f;
                for (int i = 0; i < n; i++)
                {
                    float y = buf[k];
                    damp = y * 0.6f + damp * 0.4f;
                    buf[k] = input[i] + damp * feedback;
                    acc[i] += y;
                    if (++k == len) k = 0;
                }
            }
            int[] allpasses = { 225, 556 };
            foreach (int a in allpasses)
            {
                int len = Math.Max(1, (int)(a * scale));
                var buf = new float[len];
                int k = 0;
                for (int i = 0; i < n; i++)
                {
                    float b = buf[k];
                    float y = -acc[i] + b;
                    buf[k] = acc[i] + b * 0.5f;
                    acc[i] = y;
                    if (++k == len) k = 0;
                }
            }

            float dryPeak = Peak(dry), wetPeak = Peak(acc);
            float g = wetPeak > 0f ? wet * dryPeak / wetPeak : 0f;
            var outp = new float[n];
            for (int i = 0; i < n; i++) outp[i] = input[i] + acc[i] * g;
            return outp;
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

        public static float Peak(float[] d)
        {
            float m = 0f;
            for (int i = 0; i < d.Length; i++) m = MathF.Max(m, MathF.Abs(d[i]));
            return m;
        }

        private static void FadeEdges(float[] d, int rate)
        {
            int inN = Math.Min(d.Length, rate / 1000);        // 1 ms
            int outN = Math.Min(d.Length, rate * 30 / 1000);  // 30 ms
            for (int i = 0; i < inN; i++) d[i] *= (float)i / inN;
            for (int i = 0; i < outN; i++) d[d.Length - 1 - i] *= (float)i / outN;
        }

        private static void Normalize(float[] d, float peak)
        {
            float m = Peak(d);
            if (m <= 0f) return;
            float g = peak / m;
            for (int i = 0; i < d.Length; i++) d[i] *= g;
        }
    }
}
