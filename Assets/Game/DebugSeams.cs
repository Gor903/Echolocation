#if UNITY_EDITOR || UNITY_INCLUDE_TESTS || ECHO_DEBUG_SEAMS
using UnityEngine;

namespace EchoLocation.Game
{
    // Automation hooks for PlayMode tests and phase-8 screenshots. Compiled
    // out of every real build by the #if above.
    public static class DebugSeams
    {
        public static void ForceSeed(RoomBuilder room, int seed) => room.seed = seed;

        public static void ForcePlayerAt(PlayerController player, Vector2 position)
        {
            player.GetComponent<Rigidbody2D>().position = position;
            player.transform.position = position;
            var star = player.GetComponent<PlayerStar>();
            if (star != null) star.ResetTrail();
        }

        public static void ForceVoice(WaveSystem waveSystem, Vector2 origin) => waveSystem.EmitVoice(origin);

        public static void AdvanceClock(float seconds)
        {
            ClockDriver.EchoClock.Manual = true;
            ClockDriver.EchoClock.Tick(seconds);
        }

        public static void SwapInputSource(PlayerController player, IInputSource source) => player.InputSource = source;
    }
}
#endif
