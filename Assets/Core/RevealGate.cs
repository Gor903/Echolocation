using System;

namespace EchoLocation.Core
{
    // Pure reveal-gating rules shared by EchoScheduler: which hits even count
    // as a direct echo, whether a surface faces the player, and how far an
    // occlusion probe should reach without clipping the surface itself.
    public static class RevealGate
    {
        public const float SurfaceStandoff = 0.02f;
        public const float OccluderSlack = 0.05f;

        public static bool IsDirectEcho(int bounces) => bounces == 0;

        // The physical floor beneath IsDirectEcho: a direct touch alone
        // isn't enough if the echo doesn't have the travel budget left to
        // actually get back to the player (WaveMath.EchoReturnBudget - the
        // same bounceKeep cut every other reflection takes). Without this, a
        // wall just inside the one-way physical reach but whose return trip
        // exceeds the remaining budget would still "reveal" on a fixed 2d/v
        // timer, even though the sound never arrives.
        public static bool EchoReachesPlayer(float outbound, float straightReturn, float lifeDistance, float bounceKeep)
            => WaveMath.EchoReturnBudget(outbound, lifeDistance, bounceKeep) >= straightReturn;

        public static bool FacesPlayer(Vec2 normal, Vec2 sample, Vec2 player)
            => Vec2.Dot(normal, player - sample) > 0f;

        public static float OcclusionProbeLength(float sampleToPlayerDistance)
            => Math.Max(0f, sampleToPlayerDistance - SurfaceStandoff - OccluderSlack);

        // Option (b) of the interference/reveal-gating reconciliation:
        // reflections may modulate a reveal a direct path already earned
        // (gate on top of IsDirectEcho), never create one on their own. A
        // destructive interference node can suppress a reveal entirely when
        // the gain falls under this floor.
        public static bool PassesInterference(float gain, float floor) => gain >= floor;

        // A separate, independent gate from PassesInterference's gain
        // floor: this one is about a surface being (nearly) fully
        // absorbing, not about destructive interference cancelling a path.
        public static bool PassesReflectivity(float reflectivity, float epsilon = 0.01f) => reflectivity > epsilon;
    }
}
