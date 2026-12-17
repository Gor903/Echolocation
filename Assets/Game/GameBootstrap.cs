using UnityEngine;

namespace EchoLocation.Game
{
    // Wires the gameplay scene's systems together once they all exist; built
    // by Editor/SceneBuilder.cs, never placed or wired by hand.
    public class GameBootstrap : MonoBehaviour
    {
        public TuningAsset tuning;
        public RoomBuilder room;
        public WaveSystem waveSystem;
        public WaveRenderer waveRenderer;
        public WaveRendererGpu waveRendererGpu;
        public EchoScheduler scheduler;
        public SurfaceMemory surfaceMemory;
        public SurfaceMemoryGpu surfaceMemoryGpu;
        public EchoAudio echoAudio;
        public PlayerController player;
        public CameraRig cameraRig;
        public PauseOverlay pauseOverlay;
        public TouchUiSource touchUi;

        public void Start()
        {
            room.Build();

            // SurfaceMemoryGpu is the only wall/object renderer since stage 6:
            // EchoScheduler drives its Press()/SuppressChunk() itself. The
            // CPU SurfaceMemory component is still in the code-built scenes
            // until SurfaceMemory.cs itself is deleted (the next stage 6
            // step, which needs SceneBuilder.BuildScenes() re-run) - keep it
            // switched off so its LateUpdate never runs uninitialized.
            if (surfaceMemory != null) surfaceMemory.enabled = false;
            surfaceMemoryGpu.enabled = true;
            surfaceMemoryGpu.Initialize();

            // Stage 3 (D1): WaveRendererGpu and the existing ray-fan
            // WaveRenderer are mutually exclusive, picked by one bool -
            // flipping it is the whole rollback, no code revert needed.
            // Null-safe: the hand-played EchoEquationTest scene predates
            // stage 3 and has no WaveRendererGpu (its tuning keeps the flag
            // off), so a missing renderer must not throw here.
            if (waveRenderer != null) waveRenderer.enabled = !tuning.useGpuWaveRenderer;
            if (waveRendererGpu != null) waveRendererGpu.enabled = tuning.useGpuWaveRenderer;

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
