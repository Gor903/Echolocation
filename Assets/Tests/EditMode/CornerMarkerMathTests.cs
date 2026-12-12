using NUnit.Framework;
using EchoLocation.Core;

namespace EchoLocation.Tests
{
    public class CornerMarkerMathTests
    {
        [Test]
        public void BuildTick_ConvexCorner_StrokesRunBackAlongIncoming_AndForwardAlongOutgoing()
        {
            var corner = new Vec2(2f, 3f);
            var incomingEdgeDir = new Vec2(1f, 0f); // edge arrives travelling +X
            var outgoingEdgeDir = new Vec2(0f, 1f); // edge leaves travelling +Y
            float tickLength = 0.5f;

            var tick = CornerMarkerMath.BuildTick(corner, incomingEdgeDir, outgoingEdgeDir, tickLength);

            // Stroke A runs backwards along the incoming edge (away from the
            // corner, towards where that edge came from).
            Assert.AreEqual(tickLength, Vec2.Distance(corner, tick.StrokeAEnd), 1e-5f);
            Assert.AreEqual(1.5f, tick.StrokeAEnd.X, 1e-5f);
            Assert.AreEqual(3f, tick.StrokeAEnd.Y, 1e-5f);

            // Stroke B runs forward along the outgoing edge (away from the
            // corner, in the direction the next edge continues).
            Assert.AreEqual(tickLength, Vec2.Distance(corner, tick.StrokeBEnd), 1e-5f);
            Assert.AreEqual(2f, tick.StrokeBEnd.X, 1e-5f);
            Assert.AreEqual(3.5f, tick.StrokeBEnd.Y, 1e-5f);
        }

        [Test]
        public void BuildTick_ReflexCorner_SameFormula_NoSpecialCasing()
        {
            // A reflex (concave) corner: the two edges barely turn, almost
            // continuing straight through. BuildTick must not need to know
            // convex vs reflex - it only follows the two edge directions.
            var corner = Vec2.Zero;
            var incomingEdgeDir = new Vec2(1f, 0f);
            var outgoingEdgeDir = new Vec2(0.95f, 0.1f).Normalized();
            float tickLength = 0.3f;

            var tick = CornerMarkerMath.BuildTick(corner, incomingEdgeDir, outgoingEdgeDir, tickLength);

            var expectedA = corner - incomingEdgeDir.Normalized() * tickLength;
            var expectedB = corner + outgoingEdgeDir.Normalized() * tickLength;
            Assert.AreEqual(expectedA.X, tick.StrokeAEnd.X, 1e-5f);
            Assert.AreEqual(expectedA.Y, tick.StrokeAEnd.Y, 1e-5f);
            Assert.AreEqual(expectedB.X, tick.StrokeBEnd.X, 1e-5f);
            Assert.AreEqual(expectedB.Y, tick.StrokeBEnd.Y, 1e-5f);
        }

        [Test]
        public void BuildTick_NonUnitEdgeDirections_AreNormalizedBeforeScalingByTickLength()
        {
            var corner = new Vec2(1f, 1f);
            var incomingEdgeDir = new Vec2(4f, 0f); // length 4, not a unit vector
            var outgoingEdgeDir = new Vec2(0f, 2f); // length 2, not a unit vector
            float tickLength = 1f;

            var tick = CornerMarkerMath.BuildTick(corner, incomingEdgeDir, outgoingEdgeDir, tickLength);

            Assert.AreEqual(tickLength, Vec2.Distance(corner, tick.StrokeAEnd), 1e-5f);
            Assert.AreEqual(tickLength, Vec2.Distance(corner, tick.StrokeBEnd), 1e-5f);
        }
    }
}
