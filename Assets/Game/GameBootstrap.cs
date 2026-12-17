using UnityEngine;

namespace EchoLocation.Game
{
    // Wires the gameplay scene's systems together once they all exist.
    public class GameBootstrap : MonoBehaviour
    {
        public RoomBuilder room;
        public WaveSystem waveSystem;
        public WaveRendererGpu waveRendererGpu;
        public SurfaceMemoryGpu surfaceMemoryGpu;
        public EchoAudio echoAudio;
        public PlayerController player;
        public CameraRig cameraRig;
        public PauseOverlay pauseOverlay;
        public TouchUiSource touchUi;

        public void Start()
        {
            room.Build();

            surfaceMemoryGpu.Initialize();

            // IInputSource is an interface, so Unity can't serialize an
            // assignment to PlayerController.InputSource made at scene-build
            // time (SceneBuilder.cs) - it's silently lost, and Awake() falls
            // back to a keyboard/gamepad source a touchscreen can never
            // drive. touchUi is a real serialized reference, so wire it here
            // instead, every time the scene actually loads.
            player.InputSource = touchUi;
            player.VoiceBlockedUntil = () => waveSystem.VoiceBlockedUntil;

            player.transform.position = room.playerSpawn;
            var star = player.GetComponent<PlayerStar>();
            if (star != null) star.ResetTrail();
            cameraRig.target = player.transform;

            player.OnVoice += () =>
            {
                echoAudio.PlayOwnVoice();
                waveSystem.EmitVoice(player.transform.position);
            };
        }

        public void Update()
        {
            if (player.InputSource.PausePressedThisFrame)
            {
                pauseOverlay.Toggle();
            }
        }

        public void OnApplicationPause(bool paused)
        {
            // Per CONTRACT.md §5: backgrounding pauses and stays paused on return.
            if (paused && pauseOverlay != null && !pauseOverlay.IsPaused)
            {
                pauseOverlay.Pause();
            }
        }
    }
}
