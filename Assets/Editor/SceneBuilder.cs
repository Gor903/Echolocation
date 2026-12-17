using System.IO;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using EchoLocation.Core;
using EchoLocation.Game;

namespace EchoLocation.EditorTools
{
    // Builds Start, Gameplay and RevealGatingTest from code. The committed
    // scenes have since been edited by hand (YAML), so re-running this
    // overwrites those edits: diff the scenes before committing a rebuild.
    public static class SceneBuilder
    {
        private const string TuningAssetPath = "Assets/Settings/Tuning.asset";
        private const string SurfaceRevealMaterialPath = "Assets/Materials/SurfaceReveal.mat";
        private const string SurfaceTrailMaterialPath = "Assets/Materials/SurfaceTrail.mat";
        private const string WaveRingMaterialPath = "Assets/Materials/WaveRing.mat";

        public static void CIBuildScenes()
        {
            BuildScenes();
            EditorApplication.Exit(0);
        }

        // Same as CIBuildScenes but without the batch-mode Exit(0) - safe to
        // call into a live Editor session (e.g. via the Pipeline package's
        // script run/eval), which CIBuildScenes is not: it would quit the
        // whole Editor application, not just a build process.
        public static void BuildScenes()
        {
            var tuning = LoadOrCreateTuning();
            LoadOrCreateWaveRingMaterial();

            BuildStartScene();
            BuildGameScene(tuning, "Assets/Scenes/Gameplay.unity", room =>
            {
                // The hotel-corridor layout; playerSpawn must match
                // HotelLayout.Default.PlayerSpawn, where GameBootstrap drops
                // the player.
                room.layout = LayoutKind.HotelCorridor;
                room.playerSpawn = HotelLayout.Default.PlayerSpawn.ToUnity();
            });
            // Walls-only heptagon (findings.txt's room) that RevealGatingTests
            // and PlaytestFindingsPlayTests load by name: their hand-checked
            // numbers need a known, object-free room.
            BuildGameScene(tuning, "Assets/Scenes/RevealGatingTest.unity", room => room.spawnObjects = false);

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene("Assets/Scenes/Start.unity", true),
                new EditorBuildSettingsScene("Assets/Scenes/Gameplay.unity", true),
                // Must be enabled, not just listed: on this Unity version
                // (Build Profiles), SceneManager.LoadScene by name only
                // resolves scenes the active build profile's scene list
                // marks enabled, even inside the Editor - a disabled entry
                // fails to load exactly like a missing one (verified live).
                // It therefore does ship as an extra, otherwise-dead scene
                // in a real Player build - see BuildRevealGatingTestScene's
                // comment for why RevealGatingTests needs it loadable by name.
                new EditorBuildSettingsScene("Assets/Scenes/RevealGatingTest.unity", true),
            };

            AssetDatabase.SaveAssets();
            Debug.Log("BuildScenes complete: Start.unity, Gameplay.unity, RevealGatingTest.unity, build list set.");
        }

        private static TuningAsset LoadOrCreateTuning()
        {
            Directory.CreateDirectory("Assets/Settings");
            var existing = AssetDatabase.LoadAssetAtPath<TuningAsset>(TuningAssetPath);
            if (existing != null) return existing;

            var asset = ScriptableObject.CreateInstance<TuningAsset>();
            AssetDatabase.CreateAsset(asset, TuningAssetPath);
            return asset;
        }

        // The wave and reveal renderers build their Mesh procedurally at runtime,
        // so MeshFilter.mesh is null at edit time. Unity's default renderer
        // probe settings (BlendProbes) make the build pipeline compute a
        // probe-anchor bounding volume from the mesh - with none to measure,
        // that bakes invalid bounds into the scene's build data. These are
        // flat unlit overlays with no use for light/reflection probes anyway.
        private static void DisableProbes(MeshRenderer renderer)
        {
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }

        // Materials are committed assets, never Shader.Find at runtime: a
        // shader unreferenced by any committed asset is stripped from a
        // release build. SurfaceReveal: same shader, two materials (live
        // ring and trail), distinguished only by _TrailMode.
        private static (Material reveal, Material trail) LoadOrCreateSurfaceRevealMaterials()
        {
            Directory.CreateDirectory("Assets/Materials");
            var shader = Shader.Find("EchoLocation/SurfaceReveal");

            var reveal = AssetDatabase.LoadAssetAtPath<Material>(SurfaceRevealMaterialPath);
            if (reveal == null)
            {
                reveal = new Material(shader);
                reveal.SetFloat("_TrailMode", 0f);
                AssetDatabase.CreateAsset(reveal, SurfaceRevealMaterialPath);
            }

            var trail = AssetDatabase.LoadAssetAtPath<Material>(SurfaceTrailMaterialPath);
            if (trail == null)
            {
                trail = new Material(shader);
                trail.SetFloat("_TrailMode", 1f);
                AssetDatabase.CreateAsset(trail, SurfaceTrailMaterialPath);
            }

            return (reveal, trail);
        }

        private static Material LoadOrCreateWaveRingMaterial()
        {
            Directory.CreateDirectory("Assets/Materials");
            var existing = AssetDatabase.LoadAssetAtPath<Material>(WaveRingMaterialPath);
            if (existing != null) return existing;

            var mat = new Material(Shader.Find("EchoLocation/WaveRing"));
            AssetDatabase.CreateAsset(mat, WaveRingMaterialPath);
            return mat;
        }

        private static void BuildStartScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Camera");
            camGo.tag = "MainCamera"; // Camera.main (CaptureTool, phase 8) requires this tag - never auto-set by new GameObject()
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 9f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.transform.position = new Vector3(0, 0, -10);

            var eventSystemGo = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            // ScreenSpaceCamera, not Overlay: an Overlay canvas composites
            // straight to the display and is invisible to Camera.Render()
            // into a RenderTexture - confirmed by phase-8 screenshot capture
            // reading solid black under Overlay. Camera mode renders through
            // the camera like everything else, which is what both the
            // in-game HUD and the store screenshots need.
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 1f;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);

            var safeArea = CreateSafeArea(canvasGo.transform);

            var title = CreateText(safeArea, "Title", new Vector2(0, 150), 64);
            var headphones = CreateText(safeArea, "Headphones", new Vector2(0, 50), 32);
            var startButton = CreateButton(safeArea, "StartButton", new Vector2(0, -150), new Vector2(300, 100), Strings.Get(StringKey.StartButton));

            var startScreenGo = new GameObject("StartScreen", typeof(StartScreen));
            var startScreen = startScreenGo.GetComponent<StartScreen>();
            startScreen.titleText = title;
            startScreen.headphonesText = headphones;
            startScreen.startButton = startButton;

            Directory.CreateDirectory("Assets/Scenes");
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/Start.unity");
        }

        // The game scene (room, player, wave, reveal, audio, HUD); configureRoom
        // picks the room it plays in.
        private static void BuildGameScene(TuningAsset tuning, string path, System.Action<RoomBuilder> configureRoom)
        {
            var waveRingMat = LoadOrCreateWaveRingMaterial();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var roomGo = new GameObject("Room", typeof(RoomBuilder));
            var room = roomGo.GetComponent<RoomBuilder>();
            room.tuning = tuning;
            room.seed = 1;
            configureRoom(room);

            var playerGo = new GameObject("Player", typeof(Rigidbody2D), typeof(PlayerController));
            var player = playerGo.GetComponent<PlayerController>();
            player.tuning = tuning;
            var bumpSrc = playerGo.AddComponent<AudioSource>();
            bumpSrc.playOnAwake = false;
            bumpSrc.spatialBlend = 0f;
            player.bumpAudio = bumpSrc;

            var cameraGo = new GameObject("CameraRig", typeof(Camera), typeof(CameraRig));
            cameraGo.tag = "MainCamera"; // Camera.main (CaptureTool, phase 8) requires this tag - never auto-set by new GameObject()
            var cameraRig = cameraGo.GetComponent<CameraRig>();
            cameraRig.target = player.transform;
            cameraGo.GetComponent<Camera>().clearFlags = CameraClearFlags.SolidColor; // matches Start scene - no Skybox render/bake

            var waveSystemGo = new GameObject("WaveSystem", typeof(WaveSystem));
            var waveSystem = waveSystemGo.GetComponent<WaveSystem>();
            waveSystem.tuning = tuning;
            waveSystem.room = room;

            var waveRendererGpuGo = new GameObject("WaveRendererGpu", typeof(MeshFilter), typeof(MeshRenderer), typeof(WaveRendererGpu));
            var waveRendererGpu = waveRendererGpuGo.GetComponent<WaveRendererGpu>();
            waveRendererGpu.tuning = tuning;
            waveRendererGpu.waveSystem = waveSystem;
            waveRendererGpu.material = waveRingMat;
            DisableProbes(waveRendererGpuGo.GetComponent<MeshRenderer>());

            var (surfaceRevealMat, surfaceTrailMat) = LoadOrCreateSurfaceRevealMaterials();
            var surfaceMemoryGpuGo = new GameObject("SurfaceMemoryGpu", typeof(SurfaceMemoryGpu));
            var surfaceMemoryGpu = surfaceMemoryGpuGo.GetComponent<SurfaceMemoryGpu>();
            surfaceMemoryGpu.tuning = tuning;
            surfaceMemoryGpu.room = room;
            surfaceMemoryGpu.revealMaterial = surfaceRevealMat;
            surfaceMemoryGpu.trailMaterial = surfaceTrailMat;

            var echoAudioGo = new GameObject("EchoAudio", typeof(EchoAudio));
            var echoAudio = echoAudioGo.GetComponent<EchoAudio>();
            echoAudio.tuning = tuning;

            var schedulerGo = new GameObject("EchoScheduler", typeof(EchoScheduler));
            var scheduler = schedulerGo.GetComponent<EchoScheduler>();
            scheduler.tuning = tuning;
            scheduler.room = room;
            scheduler.waveSystem = waveSystem;
            scheduler.surfaceMemoryGpu = surfaceMemoryGpu;
            scheduler.echoAudio = echoAudio;
            scheduler.player = player.transform;

            var clockGo = new GameObject("ClockDriver", typeof(ClockDriver));

            // UI: joystick (bottom-left), voice button (bottom-right), pause icon (top corner), pause overlay.
            var eventSystemGo = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            // See BuildStartScene's comment: ScreenSpaceCamera, not Overlay,
            // so the HUD renders through the camera (store screenshots and
            // any future in-camera capture otherwise read it as invisible).
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cameraGo.GetComponent<Camera>();
            canvas.planeDistance = 1f;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);

            var safeArea = CreateSafeArea(canvasGo.transform);

            var touchUiGo = new GameObject("TouchUi", typeof(TouchUiSource));
            touchUiGo.transform.SetParent(safeArea, false);
            var touchUi = touchUiGo.GetComponent<TouchUiSource>();

            BuildJoystick(safeArea, touchUi);
            BuildVoiceButton(safeArea, touchUi);
            BuildPauseButton(safeArea, touchUi);
            var pauseOverlay = BuildPauseOverlay(safeArea);

            var bootstrapGo = new GameObject("GameBootstrap", typeof(GameBootstrap));
            var bootstrap = bootstrapGo.GetComponent<GameBootstrap>();
            bootstrap.room = room;
            bootstrap.loadLevel = !path.EndsWith("RevealGatingTest.unity");
            bootstrap.waveSystem = waveSystem;
            bootstrap.waveRendererGpu = waveRendererGpu;
            bootstrap.surfaceMemoryGpu = surfaceMemoryGpu;
            bootstrap.echoAudio = echoAudio;
            bootstrap.player = player;
            bootstrap.cameraRig = cameraRig;
            bootstrap.pauseOverlay = pauseOverlay;
            bootstrap.touchUi = touchUi; // see GameBootstrap.Start() - InputSource can't be wired at edit time

            Directory.CreateDirectory("Assets/Scenes");
            EditorSceneManager.SaveScene(scene, path);
        }

        private static Transform CreateSafeArea(Transform canvas)
        {
            var go = new GameObject("SafeArea", typeof(SafeAreaFitter));
            go.transform.SetParent(canvas, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return go.transform;
        }

        private static Text CreateText(Transform parent, string name, Vector2 anchoredPos, int fontSize)
        {
            var go = new GameObject(name, typeof(Text));
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            var rect = go.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(800, 150);
            rect.anchoredPosition = anchoredPos;
            return text;
        }

        private static Button CreateButton(Transform parent, string name, Vector2 anchoredPos, Vector2 size, string label)
        {
            var go = new GameObject(name, typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.sizeDelta = size;
            rect.anchoredPosition = anchoredPos;
            go.GetComponent<Image>().color = new Color(1, 1, 1, 0.15f);

            var text = CreateText(go.transform, "Label", Vector2.zero, 36);
            text.text = label;
            text.GetComponent<RectTransform>().sizeDelta = size;

            return go.GetComponent<Button>();
        }

        // Builds structure only (GameObjects, RectTransforms, a bare
        // EventTrigger with no entries) and wires the serialized references
        // TouchUiSource needs. The actual listeners are registered in
        // TouchUiSource.Awake() at runtime, not here: UnityEvent.AddListener
        // registers a non-persistent, in-memory-only listener, which is
        // silently dropped the instant a scene is saved - doing it here at
        // scene-build (editor) time looked like it worked but left every
        // touch control dead on the very first real load. Same root cause,
        // same fix, as GameBootstrap's player.InputSource wiring.
        private static void BuildJoystick(Transform canvas, TouchUiSource touchUi)
        {
            var bgGo = new GameObject("JoystickBackground", typeof(Image), typeof(EventTrigger));
            bgGo.transform.SetParent(canvas, false);
            var bgRect = bgGo.GetComponent<RectTransform>();
            bgRect.anchorMin = new Vector2(0, 0);
            bgRect.anchorMax = new Vector2(0, 0);
            bgRect.anchoredPosition = new Vector2(220, 220);
            bgRect.sizeDelta = new Vector2(260, 260);
            bgGo.GetComponent<Image>().color = new Color(1, 1, 1, 0.1f);

            var knobGo = new GameObject("JoystickKnob", typeof(Image));
            knobGo.transform.SetParent(bgGo.transform, false);
            var knobRect = knobGo.GetComponent<RectTransform>();
            knobRect.sizeDelta = new Vector2(100, 100);
            knobGo.GetComponent<Image>().color = new Color(1, 1, 1, 0.4f);

            touchUi.joystickBackground = bgRect;
            touchUi.joystickKnob = knobRect;
            touchUi.joystickRadius = 100f;
            touchUi.joystickTrigger = bgGo.GetComponent<EventTrigger>();
        }

        private static void BuildVoiceButton(Transform canvas, TouchUiSource touchUi)
        {
            var go = new GameObject("VoiceButton", typeof(Image), typeof(EventTrigger));
            go.transform.SetParent(canvas, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(1, 0);
            rect.anchorMax = new Vector2(1, 0);
            rect.anchoredPosition = new Vector2(-180, 180);
            rect.sizeDelta = new Vector2(220, 220);
            go.GetComponent<Image>().color = new Color(1, 1, 1, 0.25f);

            touchUi.voiceButtonTrigger = go.GetComponent<EventTrigger>();
        }

        private static void BuildPauseButton(Transform canvas, TouchUiSource touchUi)
        {
            var go = new GameObject("PauseButton", typeof(Image), typeof(EventTrigger));
            go.transform.SetParent(canvas, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(1, 1);
            rect.anchorMax = new Vector2(1, 1);
            rect.anchoredPosition = new Vector2(-60, -60);
            rect.sizeDelta = new Vector2(80, 80);
            go.GetComponent<Image>().color = new Color(1, 1, 1, 0.2f);

            touchUi.pauseButtonTrigger = go.GetComponent<EventTrigger>();
        }

        private static PauseOverlay BuildPauseOverlay(Transform canvas)
        {
            var panelGo = new GameObject("PausePanel", typeof(Image));
            panelGo.transform.SetParent(canvas, false);
            var panelRect = panelGo.GetComponent<RectTransform>();
            panelRect.anchorMin = Vector2.zero;
            panelRect.anchorMax = Vector2.one;
            panelRect.offsetMin = Vector2.zero;
            panelRect.offsetMax = Vector2.zero;
            panelGo.GetComponent<Image>().color = new Color(0, 0, 0, 0.75f);

            var resumeButton = CreateButton(panelGo.transform, "ResumeButton", new Vector2(0, 40), new Vector2(300, 90), Strings.Get(StringKey.PauseResume));
            var quitButton = CreateButton(panelGo.transform, "QuitButton", new Vector2(0, -80), new Vector2(300, 90), Strings.Get(StringKey.PauseQuit));

            var overlayGo = new GameObject("PauseOverlay", typeof(PauseOverlay));
            var overlay = overlayGo.GetComponent<PauseOverlay>();
            overlay.panel = panelGo;
            overlay.resumeButton = resumeButton;
            overlay.quitButton = quitButton;
            overlay.resumeText = resumeButton.GetComponentInChildren<Text>();
            overlay.quitText = quitButton.GetComponentInChildren<Text>();

            return overlay;
        }
    }
}
