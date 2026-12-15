using NUnit.Framework;
using EchoLocation.Core;

namespace EchoLocation.Tests
{
    public class InterferenceTests
    {
        private static Vec2[] RoomPoints() => new[]
        {
            new Vec2(-12, -8), new Vec2(12, -8), new Vec2(12, 0),
            new Vec2(5, 0), new Vec2(5, 6), new Vec2(-6, 8), new Vec2(-12, 4),
        };

        [Test]
        public void MirrorSource_AcrossAnAxisAlignedWall_ReflectsThePerpendicularComponentOnly()
        {
            var source = new Vec2(2, 3);
            var edgePoint = new Vec2(0, 0);
            var normal = new Vec2(0, 1);

            var mirror = Interference.MirrorSource(source, edgePoint, normal);

            Assert.AreEqual(source.X, mirror.X, 1e-4f, "the component parallel to the wall must be unchanged");
            Assert.AreEqual(-source.Y, mirror.Y, 1e-4f, "the perpendicular component must flip across the wall");
        }

        [Test]
        public void MirrorSource_PathLength_EqualsIncidentPlusReflected()
        {
            // Symmetric setup on a y=0 wall: source S above, target X on the
            // same side, both at height 3, 4 apart horizontally. The
            // straight line from the mirror image to X crosses the wall at
            // the true specular reflection point; the mirror-image theorem
            // says |mirror - X| must equal the real bounced path length
            // |S - P| + |P - X|.
            var source = new Vec2(0, 3);
            var edgePoint = new Vec2(0, 0);
            var normal = new Vec2(0, 1);
            var target = new Vec2(4, 3);

            var mirror = Interference.MirrorSource(source, edgePoint, normal);

            // Find where segment (mirror -> target) crosses the wall line y=0.
            float t = (0f - mirror.Y) / (target.Y - mirror.Y);
            var specular = Vec2.Lerp(mirror, target, t);

            float bouncedPath = Vec2.Distance(source, specular) + Vec2.Distance(specular, target);
            float mirrorPath = Vec2.Distance(mirror, target);

            Assert.AreEqual(mirrorPath, bouncedPath, 1e-3f);
        }

        [Test]
        public void Superpose_TwoEqualPathsInPhase_DoublesTheAmplitude()
        {
            const float wavelength = 1f;
            var paths = new[]
            {
                new Interference.PathContribution(0f, 1f),
                new Interference.PathContribution(wavelength, 1f), // exactly one full cycle later - in phase
            };

            var (amplitude, strongest) = Interference.Superpose(paths, wavelength);

            Assert.AreEqual(2f, amplitude, 1e-3f);
            Assert.AreEqual(1f, strongest, 1e-5f);
        }

        [Test]
        public void Superpose_TwoEqualPathsHalfWavelengthApart_Cancels()
        {
            const float wavelength = 1f;
            var paths = new[]
            {
                new Interference.PathContribution(0f, 1f),
                new Interference.PathContribution(wavelength * 0.5f, 1f), // half a cycle later - out of phase
            };

            var (amplitude, _) = Interference.Superpose(paths, wavelength);

            Assert.AreEqual(0f, amplitude, 1e-3f);
        }

        [Test]
        public void Superpose_IsPeriodicInPathDifference_WithTheConfiguredWavelength()
        {
            const float wavelength = 0.8f;
            var a = Interference.Superpose(new[]
            {
                new Interference.PathContribution(0f, 1f),
                new Interference.PathContribution(0.3f, 0.7f),
            }, wavelength);
            var b = Interference.Superpose(new[]
            {
                new Interference.PathContribution(0f, 1f),
                new Interference.PathContribution(0.3f + wavelength, 0.7f),
            }, wavelength);

            Assert.AreEqual(a.amplitude, b.amplitude, 1e-3f);
        }

        [Test]
        public void Gain_DepthZero_IsExactlyOne_FeatureDisabled()
        {
            float gain = Interference.Gain(amplitude: 5f, strongest: 1f, depth: 0f, minGain: 0f, maxGain: 10f);
            Assert.AreEqual(1f, gain, 1e-5f);
        }

        [Test]
        public void Gain_RespectsMinAndMax()
        {
            // Strongly constructive (amplitude >> strongest) at full depth must clamp to maxGain.
            float constructive = Interference.Gain(amplitude: 10f, strongest: 1f, depth: 1f, minGain: 0f, maxGain: 1.8f);
            Assert.AreEqual(1.8f, constructive, 1e-5f);

            // Strongly destructive (amplitude near 0) at full depth must clamp to minGain.
            float destructive = Interference.Gain(amplitude: 0f, strongest: 1f, depth: 1f, minGain: 0.2f, maxGain: 1.8f);
            Assert.AreEqual(0.2f, destructive, 1e-5f);
        }

        [Test]
        public void Gain_TwoEqualPaths_FullyConstructive_IsTwo_FullyDestructive_IsZero()
        {
            // Documents the plan's own worked example: baseline is the
            // strongest single path, not the incoherent sum, so two equal
            // paths in phase give gain 2.0, and out of phase give gain 0.0.
            const float wavelength = 1f;
            var inPhase = Interference.Superpose(new[]
            {
                new Interference.PathContribution(0f, 1f),
                new Interference.PathContribution(wavelength, 1f),
            }, wavelength);
            var outOfPhase = Interference.Superpose(new[]
            {
                new Interference.PathContribution(0f, 1f),
                new Interference.PathContribution(wavelength * 0.5f, 1f),
            }, wavelength);

            Assert.AreEqual(2f, Interference.Gain(inPhase.amplitude, inPhase.strongest, depth: 1f, minGain: 0f, maxGain: 10f), 1e-3f);
            Assert.AreEqual(0f, Interference.Gain(outOfPhase.amplitude, outOfPhase.strongest, depth: 1f, minGain: 0f, maxGain: 10f), 1e-3f);
        }

        [Test]
        public void MirrorAmplitude_AtFullReflectivity_MatchesTheOldHardcodedFormula()
        {
            const float bounceKeep = 0.6f, pathLength = 3f, lifeDistance = 10f, fadeStart = 0.5f;
            float expected = bounceKeep * 1f * WaveMath.DistanceFalloff(pathLength, lifeDistance, fadeStart);
            float actual = Interference.MirrorAmplitude(bounceKeep, reflectivity: 1f, pathLength, lifeDistance, fadeStart);
            Assert.AreEqual(expected, actual, 1e-6f);
        }

        [Test]
        public void MirrorAmplitude_IsLinearInReflectivity()
        {
            float full = Interference.MirrorAmplitude(0.6f, 1f, 3f, 10f, 0.5f);
            float partial = Interference.MirrorAmplitude(0.6f, 0.4f, 3f, 10f, 0.5f);
            Assert.AreEqual(0.4f * full, partial, 1e-6f);
        }

        [Test]
        public void MirrorAmplitude_AtZeroReflectivity_IsZero()
        {
            Assert.AreEqual(0f, Interference.MirrorAmplitude(0.6f, 0f, 3f, 10f, 0.5f), 1e-6f);
        }

        [Test]
        public void IsConcaveVertex_RoomPolygon_OnlyTheReflexCornerIsNotANotch()
        {
            // D (5,0), index 3, is the room's one reflex vertex (the notch's
            // outer apex - PolygonTests.RoomPolygon_HasAtLeastOneReflexVertex).
            // Physically that is a convex protrusion as seen from inside the
            // room (sound bounces away from it, no acoustic pocket) - the
            // plan's "concave corner" (an acoustic niche, interior angle <
            // 180) is every OTHER room corner, where two walls meet like the
            // inside of a box.
            var poly = new Polygon(RoomPoints());
            for (int i = 0; i < poly.Count; i++)
            {
                bool expectedConcave = i != 3;
                Assert.AreEqual(expectedConcave, Interference.IsConcaveVertex(poly, i), $"vertex {i}");
            }
        }
    }
}
