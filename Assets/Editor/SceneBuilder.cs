using System.IO;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using EchoLocation.Game;

namespace EchoLocation.EditorTools
{
    // Both shipping scenes, built entirely from code (tooling.md: "scenes and
    // prefabs come from code"). Re-running this is how the scenes are
    // regenerated, not hand-editing them in an editor that must stay closed.
    public static class SceneBuilder
    {
        private const string TuningAssetPath = "Assets/Settings/Tuning.asset";
        private const string VertexColorMaterialPath = "Assets/Materials/VertexColorUnlit.mat";

        public static void CIBuildScenes()
        {
            var tuning = LoadOrCreateTuning();
            LoadOrCreateVertexColorMaterial();

            BuildStartScene();
            BuildGameplayScene(tuning);

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene("Assets/Scenes/Start.unity", true),
                new EditorBuildSettingsScene("Assets/Scenes/Gameplay.unity", true),
            };

            AssetDatabase.SaveAssets();
            Debug.Log("CIBuildScenes complete: Start.unity, Gameplay.unity, build list set.");
            EditorApplication.Exit(0);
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

        // A real asset, not a runtime Shader.Find: a shader unreferenced by
        // any serialized asset is stripped from a release build, and
        // Shader.Find then returns null on device even though it works in
        // the Editor. WaveRenderer and SurfaceMemory both take this material
        // instead of constructing their own at Awake().
        // WaveRenderer/SurfaceMemory build their Mesh procedurally at runtime,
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

        private static Material LoadOrCreateVertexColorMaterial()
        {
            Directory.CreateDirectory("Assets/Materials");
            var existing = AssetDatabase.LoadAssetAtPath<Material>(VertexColorMaterialPath);
            if (existing != null) return existing;

            var mat = new Material(Shader.Find("Sprites/Default"));
            AssetDatabase.CreateAsset(mat, VertexColorMaterialPath);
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

        private static void BuildGameplayScene(TuningAsset tuning)
        {
            var vertexColorMat = LoadOrCreateVertexColorMaterial();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var roomGo = new GameObject("Room", typeof(RoomBuilder));
            var room = roomGo.GetComponent<RoomBuilder>();
            room.tuning = tuning;
            room.seed = 1;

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

            var waveRendererGo = new GameObject("WaveRenderer", typeof(MeshFilter), typeof(MeshRenderer), typeof(WaveRenderer));
            var waveRenderer = waveRendererGo.GetComponent<WaveRenderer>();
            waveRenderer.tuning = tuning;
            waveRenderer.waveSystem = waveSystem;
            waveRenderer.room = room;
            waveRenderer.material = vertexColorMat;
            DisableProbes(waveRendererGo.GetComponent<MeshRenderer>());

            var surfaceMemoryGo = new GameObject("SurfaceMemory", typeof(MeshFilter), typeof(MeshRenderer), typeof(SurfaceMemory));
            var surfaceMemory = surfaceMemoryGo.GetComponent<SurfaceMemory>();
            surfaceMemory.tuning = tuning;
            surfaceMemory.room = room;
            surfaceMemory.material = vertexColorMat;
            DisableProbes(surfaceMemoryGo.GetComponent<MeshRenderer>());

            var echoAudioGo = new GameObject("EchoAudio", typeof(EchoAudio));
            var echoAudio = echoAudioGo.GetComponent<EchoAudio>();
            echoAudio.tuning = tuning;
            echoAudio.room = room;

            var schedulerGo = new GameObject("EchoScheduler", typeof(EchoScheduler));
            var scheduler = schedulerGo.GetComponent<EchoScheduler>();
            scheduler.tuning = tuning;
            scheduler.room = room;
            scheduler.waveSystem = waveSystem;
            scheduler.surfaceMemory = surfaceMemory;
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

            player.InputSource = touchUi;

            var bootstrapGo = new GameObject("GameBootstrap", typeof(GameBootstrap));
            var bootstrap = bootstrapGo.GetComponent<GameBootstrap>();
            bootstrap.tuning = tuning;
            bootstrap.room = room;
            bootstrap.waveSystem = waveSystem;
            bootstrap.waveRenderer = waveRenderer;
            bootstrap.scheduler = scheduler;
            bootstrap.surfaceMemory = surfaceMemory;
            bootstrap.echoAudio = echoAudio;
            bootstrap.player = player;
            bootstrap.cameraRig = cameraRig;
            bootstrap.pauseOverlay = pauseOverlay;

            Directory.CreateDirectory("Assets/Scenes");
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/Gameplay.unity");
        }

        // Full-stretch child of the canvas; SafeAreaFitter pulls its anchors
        // in to Screen.safeArea every frame it changes, so every interactive
        // element parented under it stays clear of cutouts/gesture bars
        // without any of them needing their own safe-area logic.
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

        private static void BuildJoystick(Transform canvas, TouchUiSource touchUi)
        {
            var bgGo = new GameObject("JoystickBackground", typeof(Image));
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

            const float radius = 100f;
            void UpdateKnob(BaseEventData data)
            {
                var eventData = (PointerEventData)data;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    bgRect, eventData.position, eventData.pressEventCamera, out var local);
                var clamped = Vector2.ClampMagnitude(local, radius);
                knobRect.anchoredPosition = clamped;
                touchUi.SetMoveAxis(clamped / radius);
            }
            void ResetKnob(BaseEventData data)
            {
                knobRect.anchoredPosition = Vector2.zero;
                touchUi.SetMoveAxis(Vector2.zero);
            }

            var trigger = bgGo.AddComponent<EventTrigger>();
            AddEntry(trigger, EventTriggerType.PointerDown, UpdateKnob);
            AddEntry(trigger, EventTriggerType.Drag, UpdateKnob);
            AddEntry(trigger, EventTriggerType.PointerUp, ResetKnob);
        }

        private static void BuildVoiceButton(Transform canvas, TouchUiSource touchUi)
        {
            var go = new GameObject("VoiceButton", typeof(Image));
            go.transform.SetParent(canvas, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(1, 0);
            rect.anchorMax = new Vector2(1, 0);
            rect.anchoredPosition = new Vector2(-180, 180);
            rect.sizeDelta = new Vector2(220, 220);
            go.GetComponent<Image>().color = new Color(1, 1, 1, 0.25f);

            AddPointerDownTrigger(go, touchUi.RaiseVoicePressed);
        }

        private static void BuildPauseButton(Transform canvas, TouchUiSource touchUi)
        {
            var go = new GameObject("PauseButton", typeof(Image));
            go.transform.SetParent(canvas, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(1, 1);
            rect.anchorMax = new Vector2(1, 1);
            rect.anchoredPosition = new Vector2(-60, -60);
            rect.sizeDelta = new Vector2(80, 80);
            go.GetComponent<Image>().color = new Color(1, 1, 1, 0.2f);

            AddPointerDownTrigger(go, touchUi.RaisePausePressed);
        }

        // Routes every touch interaction through Unity's own EventTrigger
        // rather than a project-defined class implementing IPointerDownHandler/
        // IDragHandler/IPointerUpHandler: a release IL2CPP build corrupts the
        // Gameplay scene's data on load (SIGTRAP, "Position out of bounds")
        // the instant ANY such custom class exists in the build, with
        // managed/engine code stripping enabled - confirmed on a real device
        // by bisecting down to a single class, not yet filed upstream.
        // EventTrigger is Unity's own type and isn't affected.
        private static void AddPointerDownTrigger(GameObject go, UnityEngine.Events.UnityAction onPointerDown)
        {
            AddEntry(go.AddComponent<EventTrigger>(), EventTriggerType.PointerDown, _ => onPointerDown());
        }

        private static void AddEntry(EventTrigger trigger, EventTriggerType type, UnityEngine.Events.UnityAction<BaseEventData> callback)
        {
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(callback);
            trigger.triggers.Add(entry);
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
