using System;
using NUnit.Framework;
using EchoLocation.Core;

namespace EchoLocation.Tests
{
    public class EchoAudioMathTests
    {
        [Test]
        public void Cutoff_AtZeroDistanceNoBounce_IsFullBandwidth()
        {
            Assert.AreEqual(18000f, EchoAudioMath.CutoffHz(distance: 0f, life: 36f, bounces: 0), 1f);
        }

        [Test]
        public void Cutoff_FallsWithDistance()
        {
            float near = EchoAudioMath.CutoffHz(5f, 36f, 0);
            float far = EchoAudioMath.CutoffHz(30f, 36f, 0);
            Assert.Greater(near, far);
        }

        [Test]
        public void Cutoff_FallsWithBounces()
        {
            float b0 = EchoAudioMath.CutoffHz(10f, 36f, 0);
            float b2 = EchoAudioMath.CutoffHz(10f, 36f, 2);
            Assert.Greater(b0, b2);
        }

        [Test]
        public void Cutoff_ClampedAtFloor()
        {
            float cutoff = EchoAudioMath.CutoffHz(1000f, 36f, 5);
            Assert.GreaterOrEqual(cutoff, 700f);
        }

        [Test]
        public void Volume_SecondBounce_IsThirtySixPercentOfDirect()
        {
            float direct = EchoAudioMath.Volume(baseVolume: 1f, bounces: 0, travelled: 10f, life: 100f, reflectivity: 1f);
            float twice = EchoAudioMath.Volume(baseVolume: 1f, bounces: 2, travelled: 10f, life: 100f, reflectivity: 1f);
            Assert.AreEqual(0.36f, twice / direct, 1e-4f);
        }

        [Test]
        public void Volume_UsesTheConfiguredFadeStart_NotAHardcodedSixty()
        {
            // Same point in the trip (80% of life), two different fadeStart
            // configurations must give different volumes - proof fadeStart
            // is actually threaded through, not pinned at a hardcoded 0.6.
            float withZeroFadeStart = EchoAudioMath.Volume(baseVolume: 1f, bounces: 0, travelled: 80f, life: 100f, reflectivity: 1f, fadeStart: 0f);
            float withSixtyFadeStart = EchoAudioMath.Volume(baseVolume: 1f, bounces: 0, travelled: 80f, life: 100f, reflectivity: 1f, fadeStart: 0.6f);
            Assert.IsTrue(MathF.Abs(withZeroFadeStart - withSixtyFadeStart) > 1e-4f);
        }

        [Test]
        public void Volume_ScalesWithInterferenceGain()
        {
            float noGain = EchoAudioMath.Volume(baseVolume: 0.5f, bounces: 0, travelled: 10f, life: 100f, reflectivity: 1f, fadeStart: 0.6f, interferenceGain: 1f);
            float doubleGain = EchoAudioMath.Volume(baseVolume: 0.5f, bounces: 0, travelled: 10f, life: 100f, reflectivity: 1f, fadeStart: 0.6f, interferenceGain: 2f);
            Assert.AreEqual(noGain * 2f, doubleGain, 1e-4f);
        }

        [Test]
        public void Volume_IsClampedToOne_WhenConstructiveGainWouldOvershoot()
        {
            float volume = EchoAudioMath.Volume(baseVolume: 1f, bounces: 0, travelled: 0f, life: 100f, reflectivity: 1f, fadeStart: 0.6f, interferenceGain: 1.8f);
            Assert.AreEqual(1f, volume, 1e-5f);
        }

        [Test]
        public void Volume_IsExactlyProportionalToReflectivity()
        {
            // baseVolume kept low enough that neither call clamps at 1.
            float full = EchoAudioMath.Volume(baseVolume: 0.5f, bounces: 0, travelled: 10f, life: 100f, reflectivity: 1f);
            float partial = EchoAudioMath.Volume(baseVolume: 0.5f, bounces: 0, travelled: 10f, life: 100f, reflectivity: 0.4f);
            Assert.AreEqual(0.4f * full, partial, 1e-5f);
        }

        [Test]
        public void Volume_AtZeroReflectivity_IsZero()
        {
            float volume = EchoAudioMath.Volume(baseVolume: 1f, bounces: 0, travelled: 10f, life: 100f, reflectivity: 0f);
            Assert.AreEqual(0f, volume, 1e-5f);
        }
    }
}
