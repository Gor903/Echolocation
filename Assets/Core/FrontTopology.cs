using System;

namespace EchoLocation.Core
{
    // The geometry of where the wavefront's connected curve must break and
    // re-seed as a diffraction fan: a corner producing an arc, or an object's
    // silhouette producing a shadow the line wraps around instead of cutting.
    public static class FrontTopology
    {
        // Two emission-adjacent rays whose histories differ have passed on
        // opposite sides of some edge or silhouette point between them.
        public static bool IsSplit(RayPath a, RayPath b) => a.HistoryHash != b.HistoryHash;

        // Signed shortest-way angular delta from litDirection to shadowDirection.
        public static float AngularSpan(Vec2 litDirection, Vec2 shadowDirection)
        {
            float a0 = litDirection.Angle();
            float a1 = shadowDirection.Angle();
            return NormalizeAngle(a1 - a0);
        }

        public static float NormalizeAngle(float a)
        {
            while (a > MathF.PI) a -= 2f * MathF.PI;
            while (a < -MathF.PI) a += 2f * MathF.PI;
            return a;
        }
    }
}
