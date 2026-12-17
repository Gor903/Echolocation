using System;
using NUnit.Framework;
using EchoLocation.Core;

namespace EchoLocation.Tests
{
    public class EchoSoundsTests
    {
        private const int Rate = 44100;

        private static readonly EchoSound[] All = { EchoSound.WaterDrop, EchoSound.Sonar, EchoSound.GlassBell };

        [Test]
        public void Default_IsWaterDrop()
        {
            Assert.AreEqual(EchoSound.WaterDrop, EchoSounds.Default);
            Assert.AreEqual(EchoSound.WaterDrop, EchoSounds.FromSaved(-1));
            Assert.AreEqual(EchoSound.WaterDrop, EchoSounds.FromSaved(99));
            Assert.AreEqual(EchoSound.GlassBell, EchoSounds.FromSaved(2));
        }

        [Test]
        public void Next_CyclesThroughEverySoundAndWraps()
        {
            var s = EchoSounds.Default;
            for (int i = 0; i < EchoSounds.Count; i++) s = EchoSounds.Next(s);
            Assert.AreEqual(EchoSounds.Default, s);
            Assert.AreEqual(EchoSound.Sonar, EchoSounds.Next(EchoSound.WaterDrop));
        }

        [Test]
        public void EveryClip_IsAudible_NeverClips_AndHasNoPops()
        {
            foreach (var s in All)
            {
                foreach (var d in new[] { EchoSounds.Call(s, Rate), EchoSounds.Echo(s, Rate) })
                {
                    float peak = EchoSounds.Peak(d);
                    Assert.LessOrEqual(peak, 1f, s.ToString());
                    Assert.Greater(peak, 0.5f, s.ToString());
                    Assert.Less(MathF.Abs(d[0]), 0.01f, s + " starts with a pop");
                    Assert.Less(MathF.Abs(d[d.Length - 1]), 0.01f, s + " ends with a pop");
                    foreach (var x in d) Assert.IsFalse(float.IsNaN(x), s.ToString());
                }
            }
        }

        [Test]
        public void ClipsStayShortEnough_ForSixteenEchoVoices()
        {
            foreach (var s in All)
            {
                Assert.Less(EchoSounds.Echo(s, Rate).Length, Rate * 2.5f, s.ToString());
            }
        }

        [Test]
        public void WaterDrop_HasACaveTail_LongerThanTheDropItself()
        {
            Assert.Greater(EchoSounds.Call(EchoSound.WaterDrop, Rate).Length, Rate * 0.25f * 2f);
        }
    }
}
