using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;

namespace EchoLocation.Game
{
    // Bottom-left drag joystick + bottom-right round voice button + a pause
    // icon, built as plain UGUI so there is nothing to hand-place in a scene.
    //
    // SceneBuilder.cs only builds the EventTrigger components (structure);
    // it never calls AddListener on them. UnityEvent.AddListener registers a
    // non-persistent, in-memory-only listener - calling it at scene-build
    // time (editor time) seems to work until the scene is saved, at which
    // point the listener is silently dropped, because non-persistent
    // listeners are never serialized. Every touch control would then be
    // dead on first real load (confirmed: neither a real click nor
    // EventSystem.Execute nor invoking the callback directly did anything).
    // Wiring it here in Awake() instead means it's re-attached fresh every
    // time the scene actually runs - the same fix already applied to
    // GameBootstrap.player.InputSource for the identical reason.
    public class TouchUiSource : MonoBehaviour, IInputSource
    {
        public RectTransform joystickBackground;
        public RectTransform joystickKnob;
        public float joystickRadius = 100f;
        public EventTrigger joystickTrigger;
        public EventTrigger voiceButtonTrigger;
        public EventTrigger pauseButtonTrigger;

        private Vector2 _moveAxis;
        private bool _voicePressed;
        private bool _pausePressed;

        public Vector2 MoveAxis => _moveAxis;
        public bool VoicePressedThisFrame => _voicePressed;
        public bool PausePressedThisFrame => _pausePressed;

        public void Awake()
        {
            if (joystickTrigger != null)
            {
                AddEntry(joystickTrigger, EventTriggerType.PointerDown, UpdateJoystick);
                AddEntry(joystickTrigger, EventTriggerType.Drag, UpdateJoystick);
                AddEntry(joystickTrigger, EventTriggerType.PointerUp, ResetJoystick);
            }
            if (voiceButtonTrigger != null) AddEntry(voiceButtonTrigger, EventTriggerType.PointerDown, _ => RaiseVoicePressed());
            if (pauseButtonTrigger != null) AddEntry(pauseButtonTrigger, EventTriggerType.PointerDown, _ => RaisePausePressed());
        }

        public void LateUpdate()
        {
            // Consumed once per frame, like WasPressedThisFrame on the real actions.
            _voicePressed = false;
            _pausePressed = false;
        }

        public void SetMoveAxis(Vector2 axis) => _moveAxis = Vector2.ClampMagnitude(axis, 1f);
        public void RaiseVoicePressed() => _voicePressed = true;
        public void RaisePausePressed() => _pausePressed = true;

        private void UpdateJoystick(BaseEventData data)
        {
            var eventData = (PointerEventData)data;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                joystickBackground, eventData.position, eventData.pressEventCamera, out var local);
            var clamped = Vector2.ClampMagnitude(local, joystickRadius);
            joystickKnob.anchoredPosition = clamped;
            SetMoveAxis(clamped / joystickRadius);
        }

        private void ResetJoystick(BaseEventData data)
        {
            joystickKnob.anchoredPosition = Vector2.zero;
            SetMoveAxis(Vector2.zero);
        }

        private static void AddEntry(EventTrigger trigger, EventTriggerType type, UnityAction<BaseEventData> callback)
        {
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(callback);
            trigger.triggers.Add(entry);
        }
    }
}
