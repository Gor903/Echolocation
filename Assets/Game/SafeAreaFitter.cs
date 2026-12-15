using UnityEngine;

namespace EchoLocation.Game
{
    // Keeps interactive UI inside Screen.safeArea - camera cutouts and
    // gesture bars must not cover the joystick/voice button (phase 4 rule).
    [RequireComponent(typeof(RectTransform))]
    public class SafeAreaFitter : MonoBehaviour
    {
        private RectTransform _rect;
        private Rect _lastSafeArea;

        public void Awake()
        {
            _rect = GetComponent<RectTransform>();
            Apply();
        }

        public void Update()
        {
            if (Screen.safeArea != _lastSafeArea) Apply();
        }

        private void Apply()
        {
            _lastSafeArea = Screen.safeArea;
            var anchorMin = _lastSafeArea.position;
            var anchorMax = _lastSafeArea.position + _lastSafeArea.size;
            anchorMin.x /= Screen.width;
            anchorMin.y /= Screen.height;
            anchorMax.x /= Screen.width;
            anchorMax.y /= Screen.height;
            _rect.anchorMin = anchorMin;
            _rect.anchorMax = anchorMax;
        }
    }
}
