using System;

namespace EchoLocation.Core
{
    // The exit's light: a heartbeat. A strong beat ("lub"), a softer one
    // 0.22 s later ("dub"), then a rest, once every Period seconds.
    // Returns 0..1 (0 = resting light, 1 = the top of the strong beat).
    public static class HeartBeat
    {
        public const float Period = 1.1f;
        public const float SecondBeatDelay = 0.22f;
        public const float SecondBeatStrength = 0.6f;
        private const float Width = 0.06f; // seconds, how sharp each beat is

        public static float Light(float time)
        {
            float t = time % Period;
            if (t < 0f) t += Period;
            float first = Bump(t - 0.0f) + Bump(t - Period); // wrap the strong beat
            float second = SecondBeatStrength * Bump(t - SecondBeatDelay);
            return Math.Min(1f, first + second);
        }

        private static float Bump(float dt)
        {
            float x = dt / Width;
            return MathF.Exp(-0.5f * x * x);
        }
    }
}
