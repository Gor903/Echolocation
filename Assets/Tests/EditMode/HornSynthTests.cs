using System;
using NUnit.Framework;
using EchoLocation.Core;

namespace EchoLocation.Tests
{
    public class HornSynthTests
    {
        private const int Rate = 44100;

        private static float Peak(float[] d)
        {
            float m = 0f;
            foreach (var x in d) m = MathF.Max(m, MathF.Abs(x));
            return m;
        }

        // Zero crossings per second: a low, muffled tone crosses far less
        // often than the old white-noise click (thousands per second).
        private static float CrossingsPerSecond(float[] d)
        {
            int c = 0;
            for (int i = 1; i < d.Length; i++) if ((d[i - 1] < 0f) != (d[i] < 0f)) c++;
            return c / (d.Length / (float)Rate);
        }

        [Test]
        public void Voice_IsLongerThanEcho_AndNeverClips()
        {
            var voice = HornSynth.Generate(HornSynth.Voice, Rate);
            var echo = HornSynth.Generate(HornSynth.Echo, Rate);
            Assert.Greater(voice.Length, echo.Length);
            Assert.LessOrEqual(Peak(voice), 1f);
            Assert.LessOrEqual(Peak(echo), 1f);
            Assert.Greater(Peak(voice), 0.4f);
        }

        [Test]
        public void Tones_AreLowAndDull()
        {
            Assert.Less(CrossingsPerSecond(HornSynth.Generate(HornSynth.Voice, Rate)), 600f);
            Assert.Less(CrossingsPerSecond(HornSynth.Generate(HornSynth.Echo, Rate)), 600f);
        }

        [Test]
        public void Tones_StartAndEndSilent_NoPop()
        {
            foreach (var s in new[] { HornSynth.Voice, HornSynth.Echo })
            {
                var d = HornSynth.Generate(s, Rate);
                Assert.Less(MathF.Abs(d[0]), 0.02f);
                Assert.Less(MathF.Abs(d[d.Length - 1]), 0.02f);
            }
        }

        [Test]
        public void Echo_DiesAway()
        {
            var s = HornSynth.Echo;
            Assert.Greater(HornSynth.Envelope(s, s.AttackSeconds), HornSynth.Envelope(s, s.DurationSeconds * 0.7f) * 3f);
        }
    }
}
