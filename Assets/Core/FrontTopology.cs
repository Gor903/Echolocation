using System;

namespace EchoLocation.Core
{
    // The geometry of where the wavefront's connected curve must break and
    // re-seed as a diffraction fan: a corner producing an arc, or an object's
    // silhouette producing a shadow the line wraps around instead of cutting.
    public static class FrontTopology
    {
        public readonly struct FanDirection
        {
            public readonly Vec2 direction;
            public readonly float u; // 0 at the lit edge, 1 at the deepest shadow edge

            public FanDirection(Vec2 direction, float u)
            {
                this.direction = direction;
                this.u = u;
            }
        }

        // Two emission-adjacent rays whose histories differ have passed on
        // opposite sides of some edge or silhouette point between them.
        public static bool IsSplit(RayPath a, RayPath b) => a.HistoryHash != b.HistoryHash;

        // fanCount directions sweeping the short way from `litDirection` to
        // `shadowDirection`, ordered lit (u=0) to shadow (u=1).
        public static FanDirection[] ProposeFanDirections(Vec2 litDirection, Vec2 shadowDirection, int fanCount)
        {
            float a0 = litDirection.Angle();
            float a1 = shadowDirection.Angle();
            float delta = NormalizeAngle(a1 - a0);

            var result = new FanDirection[fanCount];
            for (int i = 0; i < fanCount; i++)
            {
                float u = fanCount == 1 ? 0f : (float)i / (fanCount - 1);
                float angle = a0 + delta * u;
                result[i] = new FanDirection(Vec2.FromAngle(angle), u);
            }
            return result;
        }

        public static float NormalizeAngle(float a)
        {
            while (a > MathF.PI) a -= 2f * MathF.PI;
            while (a < -MathF.PI) a += 2f * MathF.PI;
            return a;
        }
    }
}
