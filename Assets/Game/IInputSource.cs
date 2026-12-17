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

    // Both inputs at once: the on-screen touch controls and keyboard /
    // gamepad / Android Back (InputSystemSource). Moves add up (clamped to
    // length 1), presses from either count.
    public class CombinedInputSource : IInputSource
    {
        private readonly IInputSource _a, _b;

        public CombinedInputSource(IInputSource a, IInputSource b)
        {
            _a = a;
            _b = b;
        }

        public Vector2 MoveAxis => Vector2.ClampMagnitude(_a.MoveAxis + _b.MoveAxis, 1f);
        public bool VoicePressedThisFrame => _a.VoicePressedThisFrame || _b.VoicePressedThisFrame;
        public bool PausePressedThisFrame => _a.PausePressedThisFrame || _b.PausePressedThisFrame;
    }
}
