using System;

namespace EchoLocation.Core
{
    // Pure reveal-gating rules: whether an echo gets back to the player at
    // all, and whether a surface reflects anything.
    public static class RevealGate
    {
        // A direct touch isn't enough if the echo doesn't have the travel budget left to
        // actually get back to the player (WaveMath.EchoReturnBudget - the
        // same bounceKeep cut every other reflection takes). Without this, a
        // wall just inside the one-way physical reach but whose return trip
        // exceeds the remaining budget would still "reveal" on a fixed 2d/v
        // timer, even though the sound never arrives.
        public static bool EchoReachesPlayer(float outbound, float straightReturn, float lifeDistance, float bounceKeep)
            => WaveMath.EchoReturnBudget(outbound, lifeDistance, bounceKeep) >= straightReturn;

        // A (nearly) fully absorbing surface never reveals or echoes.
        public static bool PassesReflectivity(float reflectivity, float epsilon = 0.01f) => reflectivity > epsilon;
    }
}
