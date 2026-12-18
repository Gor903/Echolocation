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

        // Off only in the walls-only RevealGatingTest scene: its tests
        // check hand-worked numbers for the scene's own heptagon room, so
        // it must never be swapped for the player's saved level.
        public bool loadLevel = true;

        // The level being played (null if its world file failed to load:
        // then the scene's own RoomBuilder layout is used, as before levels).
        public LevelRunner Level { get; private set; }

        public void Start()
        {
            var level = loadLevel ? LevelSession.LoadCurrent() : null;
            room.Level = level;
            room.Build();

            surfaceMemoryGpu.Initialize();

            // IInputSource is an interface, so Unity can't serialize it: wire
            // it here every time the scene loads. PlayerController.Awake has
            // already made a keyboard/gamepad source; keep it alongside the
            // touch controls so keys, a gamepad and Android Back (Escape)
            // work too.
            player.InputSource = new CombinedInputSource(touchUi, player.InputSource ?? new InputSystemSource());
            player.VoiceBlockedUntil = () => waveSystem.VoiceBlockedUntil;
            player.Walls = () => room.Segments;
            if (touchUi != null)
            {
                SonarStyle.TouchControls(touchUi.joystickBackground, touchUi.joystickKnob,
                    touchUi.voiceButtonTrigger != null ? touchUi.voiceButtonTrigger.gameObject : null,
                    touchUi.pauseButtonTrigger != null ? touchUi.pauseButtonTrigger.gameObject : null);
            }

            player.transform.position = room.playerSpawn;
            var star = player.GetComponent<PlayerStar>();
            if (star != null) star.ResetTrail();
            cameraRig.target = player.transform;

            if (level != null)
            {
                Level = gameObject.AddComponent<LevelRunner>();
                Level.Init(level, room, player, pauseOverlay, room.tuning, waveSystem);
            }

            player.OnVoice += () =>
            {
                echoAudio.PlayOwnVoice();
                waveSystem.EmitVoice(player.transform.position);
                if (Level != null) Level.OnWave(player.transform.position);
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
