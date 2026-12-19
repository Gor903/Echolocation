using UnityEngine;
using UnityEngine.SceneManagement;

namespace EchoLocation.Game
{
    // The game has one scene, Game.unity. It opens on the start menu; START
    // loads the same scene again with the menu off and plays the chosen
    // level. Retry, Next and Quit to menu also just reload this scene.
    //
    // Wires the scene's systems together once they all exist. Runs first
    // (DefaultExecutionOrder) so that on the menu it can switch the room,
    // player, waves and audio off before any of them starts.
    [DefaultExecutionOrder(-1000)]
    public class GameBootstrap : MonoBehaviour
    {
        public const string SceneName = "Game";

        // What the next load of the scene shows. The app starts on the menu.
        public static bool OpenMenu = true;

        // Tests only: the walls-only heptagon (findings.txt's room) with no
        // level file and no objects, for hand-checked reveal numbers.
        public static bool WallsOnlyTestRoom;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLaunch()
        {
            // A fixed 60 FPS, and Android frame pacing (Swappy) off in Player
            // settings: with pacing on and no target, the S24 Ultra's switch
            // from 30 Hz to 120 Hz left every frame waiting ~130 ms to be
            // shown while the game itself took ~5 ms (Gor's phone, 19 Dec).
            Application.targetFrameRate = 60;
            OpenMenu = true;
            WallsOnlyTestRoom = false;
        }

        public static void ShowMenu()
        {
            Time.timeScale = 1f;
            OpenMenu = true;
            SceneManager.LoadScene(SceneName);
        }

        public static void Play()
        {
            Time.timeScale = 1f;
            OpenMenu = false;
            SceneManager.LoadScene(SceneName);
        }

        public bool MenuShown { get; private set; }

        public RoomBuilder room;
        public WaveSystem waveSystem;
        public WaveRendererGpu waveRendererGpu;
        public SurfaceMemoryGpu surfaceMemoryGpu;
        public EchoAudio echoAudio;
        public PlayerController player;
        public CameraRig cameraRig;
        public PauseOverlay pauseOverlay;
        public TouchUiSource touchUi;


        // The level being played (null if its world file failed to load:
        // then the scene's own RoomBuilder layout is used, as before levels).
        public LevelRunner Level { get; private set; }

        public void Awake()
        {
            MenuShown = OpenMenu;
            if (!MenuShown) return;
            // On the menu nothing of the game runs: room, player, waves,
            // reveal, audio and clock stay off until START reloads the scene.
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                if (root.GetComponent<RoomBuilder>() != null || root.GetComponent<PlayerController>() != null
                    || root.GetComponent<WaveSystem>() != null || root.GetComponent<WaveRendererGpu>() != null
                    || root.GetComponent<SurfaceMemoryGpu>() != null || root.GetComponent<EchoAudio>() != null
                    || root.GetComponent<EchoScheduler>() != null || root.GetComponent<ClockDriver>() != null)
                {
                    root.SetActive(false);
                }
            }
            if (touchUi != null)
            {
                if (touchUi.joystickBackground != null) touchUi.joystickBackground.gameObject.SetActive(false);
                if (touchUi.voiceButtonTrigger != null) touchUi.voiceButtonTrigger.gameObject.SetActive(false);
                if (touchUi.pauseButtonTrigger != null) touchUi.pauseButtonTrigger.gameObject.SetActive(false);
                touchUi.gameObject.SetActive(false);
            }
        }

        public void Start()
        {
            if (MenuShown)
            {
                // Ad consent (where the law asks for it) and restoring bought packs start with the menu.
                Monetization.Init();
                var parent = touchUi != null ? touchUi.transform.parent as RectTransform : null;
                StartScreen.Build(parent, pauseOverlay != null ? pauseOverlay.resumeButton : null);
                return;
            }

            if (WallsOnlyTestRoom)
            {
                room.layout = LayoutKind.SingleRoom;
                room.spawnObjects = false;
                room.playerSpawn = new Vector2(-1f, -1f);
            }
            var level = WallsOnlyTestRoom ? null : LevelSession.LoadCurrent();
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
            if (MenuShown) return;
            if (player.InputSource.PausePressedThisFrame)
            {
                pauseOverlay.Toggle();
            }
        }

        public void OnApplicationPause(bool paused)
        {
            // Per CONTRACT.md §5: backgrounding pauses and stays paused on return.
            if (paused && !MenuShown && pauseOverlay != null && !pauseOverlay.IsPaused)
            {
                pauseOverlay.Pause();
            }
        }
    }
}
