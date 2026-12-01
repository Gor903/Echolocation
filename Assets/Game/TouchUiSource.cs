using UnityEngine;

namespace EchoLocation.Game
{
    // Bottom-left drag joystick + bottom-right round voice button + a pause
    // icon, built as plain UGUI so there is nothing to hand-place in a scene.
    public class TouchUiSource : MonoBehaviour, IInputSource
    {
        private Vector2 _moveAxis;
        private bool _voicePressed;
        private bool _pausePressed;

        public Vector2 MoveAxis => _moveAxis;
        public bool VoicePressedThisFrame => _voicePressed;
        public bool PausePressedThisFrame => _pausePressed;

        public void LateUpdate()
        {
            // Consumed once per frame, like WasPressedThisFrame on the real actions.
            _voicePressed = false;
            _pausePressed = false;
        }

        public void SetMoveAxis(Vector2 axis) => _moveAxis = Vector2.ClampMagnitude(axis, 1f);
        public void RaiseVoicePressed() => _voicePressed = true;
        public void RaisePausePressed() => _pausePressed = true;
    }
}
