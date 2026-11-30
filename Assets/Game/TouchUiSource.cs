using UnityEngine;
using UnityEngine.EventSystems;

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

        public class JoystickHandle : MonoBehaviour, IDragHandler, IPointerDownHandler, IPointerUpHandler
        {
            public TouchUiSource source;
            public RectTransform background;
            public RectTransform knob;
            public float radius = 100f;

            public void OnPointerDown(PointerEventData eventData) => OnDrag(eventData);

            public void OnDrag(PointerEventData eventData)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    background, eventData.position, eventData.pressEventCamera, out var local);
                var clamped = Vector2.ClampMagnitude(local, radius);
                knob.anchoredPosition = clamped;
                source.SetMoveAxis(clamped / radius);
            }

            public void OnPointerUp(PointerEventData eventData)
            {
                knob.anchoredPosition = Vector2.zero;
                source.SetMoveAxis(Vector2.zero);
            }
        }

        public class VoiceButtonHandle : MonoBehaviour, IPointerDownHandler
        {
            public TouchUiSource source;
            public void OnPointerDown(PointerEventData eventData) => source.RaiseVoicePressed();
        }

        public class PauseButtonHandle : MonoBehaviour, IPointerDownHandler
        {
            public TouchUiSource source;
            public void OnPointerDown(PointerEventData eventData) => source.RaisePausePressed();
        }
    }
}
