namespace EchoLocation.Core
{
    // Geometry for the small "L"-shaped corner reveal bracket (see
    // docs/design/visuals/2_empty_room_pulse.gif and
    // 3_room_with_objects.gif): two short strokes meeting at a polygon
    // corner, each running along one of the corner's two adjacent edges,
    // away from the vertex - a plain right-angle bracket hugging the
    // corner, not a single angled chevron (confirmed against both GIFs).
    public static class CornerMarkerMath
    {
        public readonly struct Tick
        {
            public readonly Vec2 StrokeAEnd;
            public readonly Vec2 StrokeBEnd;

            public Tick(Vec2 strokeAEnd, Vec2 strokeBEnd)
            {
                StrokeAEnd = strokeAEnd;
                StrokeBEnd = strokeBEnd;
            }
        }

        // incomingEdgeDir: the direction the incoming edge travels INTO the
        // corner - stroke A runs backwards along it, towards where that
        // edge came from. outgoingEdgeDir: the direction the outgoing edge
        // travels AWAY from the corner - stroke B runs forward along it.
        // Both strokes start at `corner`; neither direction needs to be
        // pre-normalized. Works identically for a convex or reflex corner -
        // it only follows the two edge directions, no angle classification.
        public static Tick BuildTick(Vec2 corner, Vec2 incomingEdgeDir, Vec2 outgoingEdgeDir, float tickLength)
        {
            var strokeA = corner - incomingEdgeDir.Normalized() * tickLength;
            var strokeB = corner + outgoingEdgeDir.Normalized() * tickLength;
            return new Tick(strokeA, strokeB);
        }
    }
}
