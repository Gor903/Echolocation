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

        // Half the screen height in metres. Was 9; Gor (18 Dec) found the
        // rooms small on the phone, so 6.5 shows everything ~40% bigger.
        // Lit walls only reach ~2.8 m from the player (EchoReach), so they
        // stay well on screen; the camera follows the player, so big levels
        // scroll as before.
        public const float DefaultViewHalfHeight = 6.5f;
        public float viewHalfHeight = DefaultViewHalfHeight;

        // World units per screen pixel through the main camera, for every
        // "...Px" tuning value (stripe width, ring width and spacing).
        public static float WorldPerPixel()
        {
            var cam = Camera.main;
            return cam != null ? (2f * cam.orthographicSize / Screen.height) : 0.01f;
        }

        private Camera _camera;

        public void Awake()
        {
            if (!CompareTag("MainCamera")) tag = "MainCamera"; // Camera.main requires this; never set by default object creation
            _camera = GetComponent<Camera>();
            if (_camera == null) _camera = gameObject.AddComponent<Camera>();
            _camera.orthographic = true;
            _camera.orthographicSize = viewHalfHeight > 0f ? viewHalfHeight : DefaultViewHalfHeight;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = Color.black;
            transform.position = new Vector3(0, 0, -10);
            transform.rotation = Quaternion.identity;

            var listenerGo = new GameObject("AudioListenerRig");
            listenerGo.transform.SetParent(transform, false);
            // Cancel the camera's -10 Z offset: every echo source sits at
            // Z=0 (the room's own plane), so without this every source is
            // at least 10 units away in 3D regardless of its real in-room
            // distance - at or past EchoAudio's maxDistance, Linear rolloff
            // floors that to 0 volume. This is what actually keeps the
            // listener on the room's plane, not just in XY.
            listenerGo.transform.localPosition = new Vector3(0f, 0f, 10f);
            listenerGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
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
