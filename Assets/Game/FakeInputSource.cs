using UnityEngine;

namespace EchoLocation.Game
{
    // Test-driven input: a PlayMode test sets these fields directly instead
    // of simulating real device events.
    public class FakeInputSource : IInputSource
    {
        public Vector2 MoveAxis { get; set; }
        public bool VoicePressedThisFrame { get; set; }
        public bool PausePressedThisFrame { get; set; }
    }
}
