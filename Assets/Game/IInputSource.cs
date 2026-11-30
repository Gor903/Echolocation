using UnityEngine;

namespace EchoLocation.Game
{
    // Seam between "what the player pressed" and how PlayerController reacts,
    // so PlayMode tests can drive input without the real Input System devices.
    public interface IInputSource
    {
        Vector2 MoveAxis { get; }
        bool VoicePressedThisFrame { get; }
        bool PausePressedThisFrame { get; }
    }
}
