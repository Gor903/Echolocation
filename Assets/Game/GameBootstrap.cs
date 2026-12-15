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

            // D1: side-by-side, picked by one bool. EchoScheduler still
            // unconditionally drives surfaceMemory.Reveal() directly (its
            // own gating rewrite is Stage 4, not this stage), so surfaceMemory
            // is always initialized - disabling it here only stops its own
            // LateUpdate from ever rebuilding (so nothing it holds is ever
            // drawn) while useGpu's visible result is SurfaceMemoryGpu alone.
            bool useGpu = tuning.useGpuSurfaceMemory;
            surfaceMemory.enabled = !useGpu;
            surfaceMemoryGpu.enabled = useGpu;
            // Initialize surfaceMemory either way: `enabled = false` stops its
            // own LateUpdate, but EchoScheduler calls Reveal() directly and a
            // direct call does not care that the component is disabled - an
            // uninitialized one throws on every echo.
            surfaceMemory.Initialize();
            if (useGpu) surfaceMemoryGpu.Initialize();

            // Stage 3 (D1): WaveRendererGpu and the existing ray-fan
            // WaveRenderer are mutually exclusive, picked by one bool -
            // flipping it is the whole rollback, no code revert needed.
            waveRenderer.enabled = !tuning.useGpuWaveRenderer;
            waveRendererGpu.enabled = tuning.useGpuWaveRenderer;

            // IInputSource is an interface, so Unity can't serialize an
            // assignment to PlayerController.InputSource made at scene-build
            // time (SceneBuilder.cs) - it's silently lost, and Awake() falls
            // back to a keyboard/gamepad source a touchscreen can never
            // drive. touchUi is a real serialized reference, so wire it here
            // instead, every time the scene actually loads.
            player.InputSource = touchUi;
            player.VoiceBlockedUntil = () => waveSystem.VoiceBlockedUntil;

            player.transform.position = room.playerSpawn;
            cameraRig.target = player.transform;

            // Hang the GPU reveal off the wave's own event, not off this input
            // callback: tests and the screenshot capture emit a voice straight
            // through DebugSeams.ForceVoice -> WaveSystem.EmitVoice, so a press
            // wired here alone would never reach it and the wall would stay
            // dark everywhere except under a real finger. EchoScheduler
            // subscribes to the same event for the same reason.
            // Stage 4 (useVisibilityGating): EchoScheduler's own gated path
            // drives surfaceMemoryGpu.Press() itself, so it can read back
            // exactly which mesh vertices each reveal chunk owns - wiring it
            // here too would press twice per voice.
            if (useGpu && !tuning.useVisibilityGating)
            {
                waveSystem.OnVoiceEmitted += (origin, _) =>
                    surfaceMemoryGpu.Press(origin, ClockDriver.EchoClock.Now);
            }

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
