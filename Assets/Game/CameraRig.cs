using UnityEngine;

namespace EchoLocation.Game
{
    // Fixed top-down, north-up camera. The AudioListener sits on a child
    // rotated so the game's XY plane maps onto the listener's horizontal
    // plane (world +Y -> listener forward), matching the design doc's "room
    // maps onto the horizontal plane for audio".
    public class CameraRig : MonoBehaviour
    {
        public Transform target;

        private Camera _camera;

        public void Awake()
        {
            if (!CompareTag("MainCamera")) tag = "MainCamera"; // Camera.main requires this; never set by default object creation
            _camera = GetComponent<Camera>();
            if (_camera == null) _camera = gameObject.AddComponent<Camera>();
            _camera.orthographic = true;
            _camera.orthographicSize = 9f;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = Color.black;
            transform.position = new Vector3(0, 0, -10);
            transform.rotation = Quaternion.identity;

            var listenerGo = new GameObject("AudioListenerRig");
            listenerGo.transform.SetParent(transform, false);
            listenerGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            listenerGo.AddComponent<AudioListener>();
        }

        public void LateUpdate()
        {
            if (target == null) return;
            var p = target.position;
            transform.position = new Vector3(p.x, p.y, -10);
        }
    }
}
