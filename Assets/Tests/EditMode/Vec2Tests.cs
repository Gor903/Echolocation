using NUnit.Framework;
using EchoLocation.Core;

namespace EchoLocation.Tests
{
    public class Vec2Tests
    {
        [Test]
        public void Reflect_OffAxisAlignedNormal_MirrorsTheComponent()
        {
            var d = new Vec2(1, -1);
            var n = new Vec2(0, 1);
            var r = Vec2.Reflect(d, n);
            Assert.AreEqual(1f, r.X, 1e-5f);
            Assert.AreEqual(1f, r.Y, 1e-5f);
        }

        [Test]
        public void Perp_IsRotatedNinetyDegrees()
        {
            var v = new Vec2(1, 0);
            var p = v.Perp();
            Assert.AreEqual(0f, p.X, 1e-5f);
            Assert.AreEqual(1f, p.Y, 1e-5f);
        }

        [Test]
        public void Normalized_OfZero_ReturnsZero_NotNaN()
        {
            var z = new Vec2(0, 0).Normalized();
            Assert.AreEqual(0f, z.X);
            Assert.AreEqual(0f, z.Y);
            Assert.IsFalse(float.IsNaN(z.X));
        }

        [Test]
        public void Distance_IsSymmetric()
        {
            var a = new Vec2(0, 0);
            var b = new Vec2(3, 4);
            Assert.AreEqual(5f, Vec2.Distance(a, b), 1e-5f);
            Assert.AreEqual(5f, Vec2.Distance(b, a), 1e-5f);
        }

        [Test]
        public void Dot_OfPerpendicularVectors_IsZero()
        {
            var a = new Vec2(1, 0);
            var b = new Vec2(0, 1);
            Assert.AreEqual(0f, Vec2.Dot(a, b), 1e-5f);
        }
    }
}
