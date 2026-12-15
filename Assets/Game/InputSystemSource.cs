using UnityEngine;
using UnityEngine.InputSystem;

namespace EchoLocation.Game
{
    // Keyboard/gamepad via the real Input System, actions built in code so no
    // .inputactions asset has to be hand-authored or kept in sync.
    public class InputSystemSource : IInputSource
    {
        private readonly InputAction _move;
        private readonly InputAction _voice;
        private readonly InputAction _pause;

        public InputSystemSource()
        {
            _move = new InputAction("Move", InputActionType.Value, expectedControlType: "Vector2");
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Up", "<Keyboard>/upArrow")
                .With("Down", "<Keyboard>/s").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/a").With("Left", "<Keyboard>/leftArrow")
                .With("Right", "<Keyboard>/d").With("Right", "<Keyboard>/rightArrow");
            _move.AddBinding("<Gamepad>/leftStick");

            _voice = new InputAction("Voice", InputActionType.Button);
            _voice.AddBinding("<Keyboard>/space");
            _voice.AddBinding("<Gamepad>/buttonSouth");

            _pause = new InputAction("Pause", InputActionType.Button);
            _pause.AddBinding("<Keyboard>/escape");
            _pause.AddBinding("<Gamepad>/start");

            _move.Enable();
            _voice.Enable();
            _pause.Enable();
        }

        public Vector2 MoveAxis => _move.ReadValue<Vector2>();
        public bool VoicePressedThisFrame => _voice.WasPressedThisFrame();
        public bool PausePressedThisFrame => _pause.WasPressedThisFrame();

        public void Dispose()
        {
            _move.Disable();
            _voice.Disable();
            _pause.Disable();
        }
    }
}
