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
            if (useGpu) surfaceMemoryGpu.Initialize();
            else surfaceMemory.Initialize();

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

            player.OnVoice += () =>
            {
                echoAudio.PlayOwnVoice();
                waveSystem.EmitVoice(player.transform.position);
                if (useGpu) surfaceMemoryGpu.Press(player.transform.position, ClockDriver.EchoClock.Now);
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
