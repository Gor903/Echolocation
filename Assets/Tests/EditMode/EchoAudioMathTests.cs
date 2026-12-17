using System;
using NUnit.Framework;
using EchoLocation.Core;

namespace EchoLocation.Tests
{
    public class EchoAudioMathTests
    {
        [Test]
        public void Cutoff_AtZeroDistance_IsFullBandwidth()
        {
            Assert.AreEqual(18000f, EchoAudioMath.CutoffHz(distance: 0f, life: 36f), 1f);
        }

        [Test]
        public void Cutoff_FallsWithDistance()
        {
            float near = EchoAudioMath.CutoffHz(5f, 36f);
            float far = EchoAudioMath.CutoffHz(30f, 36f);
            Assert.Greater(near, far);
        }

        [Test]
        public void Cutoff_ClampedAtFloor()
        {
            float cutoff = EchoAudioMath.CutoffHz(1000f, 36f);
            Assert.GreaterOrEqual(cutoff, 700f);
        }

        [Test]
        public void Volume_UsesTheConfiguredFadeStart_NotAHardcodedSixty()
        {
            // Same point in the trip (80% of life), two different fadeStart
            // configurations must give different volumes - proof fadeStart
            // is actually threaded through, not pinned at a hardcoded 0.6.
            float withZeroFadeStart = EchoAudioMath.Volume(travelled: 80f, life: 100f, reflectivity: 1f, fadeStart: 0f);
            float withSixtyFadeStart = EchoAudioMath.Volume(travelled: 80f, life: 100f, reflectivity: 1f, fadeStart: 0.6f);
            Assert.IsTrue(MathF.Abs(withZeroFadeStart - withSixtyFadeStart) > 1e-4f);
        }

        [Test]
        public void ClipVariant_PicksTheNearestBakedCutoff()
        {
            // Baked cutoffs: 18000, 8000, 3000, 900 Hz (indices 0..3) -
            // 8200 Hz sits closest to the 8000 Hz variant (index 1).
            Assert.AreEqual(1, EchoAudioMath.ClipVariant(cutoffHz: 8200f, variantCount: 4));
        }

        [Test]
        public void ClipVariant_IsClampedToTheVariantRange()
        {
            // With only the top two variants (18000, 8000) in play, a
            // cutoff that would otherwise pick the lowest baked variant
            // (900 Hz) must clamp to the nearest one actually considered.
            Assert.AreEqual(1, EchoAudioMath.ClipVariant(cutoffHz: 900f, variantCount: 2));
        }

        [Test]
        public void Volume_IsExactlyProportionalToReflectivity()
        {
            float full = EchoAudioMath.Volume(travelled: 10f, life: 100f, reflectivity: 1f, fadeStart: 0.6f);
            float partial = EchoAudioMath.Volume(travelled: 10f, life: 100f, reflectivity: 0.4f, fadeStart: 0.6f);
            Assert.AreEqual(0.4f * full, partial, 1e-5f);
        }

        [Test]
        public void Volume_AtZeroReflectivity_IsZero()
        {
            float volume = EchoAudioMath.Volume(travelled: 10f, life: 100f, reflectivity: 0f, fadeStart: 0.6f);
            Assert.AreEqual(0f, volume, 1e-5f);
        }
    }
}
