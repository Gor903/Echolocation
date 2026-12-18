using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using EchoLocation.Game;

namespace EchoLocation.EditorTools
{
    // Headless frame capture: scenes are never hand-authored, so this is also
    // how phase 4/8 prove the picture matches the design, not just the tests.
    //
    // CIShotSet/CIBuildScreenshots below toggle EditorApplication.isPlaying
    // from a plain -executeMethod run. Confirmed on this machine (30 Nov
    // 2026): that toggle can hang indefinitely under -batchmode -nographics
    // with no log output and pegged CPU - no play-mode frame ever completes.
    // The PlayMode test runner (-runTests -testPlatform PlayMode) does NOT
    // have this problem, since EditMode/PlayMode tests pass reliably through
    // it (69/12 green). Assets/Tests/PlayMode/ScreenshotCapture.cs is the
    // actual phase-8 screenshot path for that reason - it reuses the proven
    // test-runner harness instead of this class's manual toggle. Left here
    // for reference/future debugging, not as a working entry point.
    public static class CaptureTool
    {
        private struct Step
        {
            public string Name;
            public Action Apply; // null for "just wait a tick and shoot"
        }

        private struct Group
        {
            public string ScenePath;
            public bool Menu;
            public Queue<Step> Steps;
        }

        private static Queue<Group> _groups;
        private static Queue<Step> _steps;
        private static int _tickInStep;
        private static int _framesWaited;
        private static PlayerController _player;
        private static WaveSystem _waveSystem;
        private static string _outDir;
        private static bool _menu;

        public static void CIShotSet() => Run(outDir: ArtifactPaths.Dir("shots"));

        // Phase 8: the same captures, written into the store art set
        // instead of shots/ - one command regenerates the whole set.
        public static void CIBuildScreenshots() => Run(outDir: ArtifactPaths.Dir("store-art", "screenshots"));

        private static void Run(string outDir)
        {
            _outDir = outDir;

            var startSteps = new Queue<Step>();
            startSteps.Enqueue(new Step { Name = "store_0_start_screen" });

            var gameplaySteps = new Queue<Step>();
            gameplaySteps.Enqueue(new Step { Name = "gameplay_1_start", Apply = () => DebugSeams.AdvanceClock(0f) });
            gameplaySteps.Enqueue(new Step
            {
                Name = "gameplay_2_wave_0.15s",
                Apply = () =>
                {
                    DebugSeams.ForceVoice(_waveSystem, _player.transform.position);
                    DebugSeams.AdvanceClock(0.15f);
                }
            });
            gameplaySteps.Enqueue(new Step { Name = "gameplay_3_wave_0.6s", Apply = () => DebugSeams.AdvanceClock(0.45f) });
            gameplaySteps.Enqueue(new Step { Name = "gameplay_4_notch_arc_1.2s", Apply = () => DebugSeams.AdvanceClock(0.6f) });
            gameplaySteps.Enqueue(new Step { Name = "gameplay_5_memory_fade_5s", Apply = () => DebugSeams.AdvanceClock(3.8f) });

            _groups = new Queue<Group>();
            // One scene: the start menu, then the same scene playing a level.
            _groups.Enqueue(new Group { ScenePath = "Assets/Scenes/Game.unity", Menu = true, Steps = startSteps });
            _groups.Enqueue(new Group { ScenePath = "Assets/Scenes/Game.unity", Menu = false, Steps = gameplaySteps });

            StartNextGroup();
        }

        private static void StartNextGroup()
        {
            if (_groups.Count == 0)
            {
                EditorApplication.delayCall += () => EditorApplication.Exit(0);
                return;
            }

            var group = _groups.Dequeue();
            _steps = group.Steps;
            _menu = group.Menu;
            _player = null;
            _waveSystem = null;
            _framesWaited = 0;
            _tickInStep = 0;

            EditorSceneManager.OpenScene(group.ScenePath);
            EditorApplication.update += OnUpdate;
            EditorApplication.isPlaying = true;
        }

        private static void OnUpdate()
        {
            if (!EditorApplication.isPlaying) return;

            // Entering Play mode always opens the menu (GameBootstrap resets
            // OpenMenu on launch); a gameplay group starts a level first.
            if (!_menu && GameBootstrap.OpenMenu)
            {
                GameBootstrap.Play();
                _framesWaited = 0;
                return;
            }

            _framesWaited++;
            if (_framesWaited < 6) return; // let Awake/Start finish wiring the scene

            if (_steps.Count == 0)
            {
                FinishGroup();
                return;
            }

            var next = _steps.Peek();
            bool needsGameplayRefs = next.Apply != null;
            if (needsGameplayRefs && _player == null)
            {
                _player = UnityEngine.Object.FindFirstObjectByType<PlayerController>();
                _waveSystem = UnityEngine.Object.FindFirstObjectByType<WaveSystem>();
                if (_player == null || _waveSystem == null)
                {
                    Debug.LogError($"CaptureTool: PlayerController or WaveSystem not found for step {next.Name}.");
                    FinishGroup();
                    return;
                }
            }

            _tickInStep++;
            if (_tickInStep == 1)
            {
                next.Apply?.Invoke();
                return; // let this frame's Update/LateUpdate pick up the change before we render
            }

            var step = _steps.Dequeue();
            Shoot(step.Name);
            _tickInStep = 0;
        }

        private static void FinishGroup()
        {
            EditorApplication.update -= OnUpdate;
            EditorApplication.isPlaying = false;
            EditorApplication.delayCall += StartNextGroup;
        }

        private static void Shoot(string name)
        {
            var cam = Camera.main;
            if (cam == null)
            {
                Debug.LogError($"CaptureTool: no main camera found for step {name}.");
                return;
            }

            var rt = new RenderTexture(960, 540, 24, RenderTextureFormat.ARGB32);
            var prevTarget = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();

            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = prevTarget;
            rt.Release();

            var bytes = tex.EncodeToPNG();
            var outPath = Path.Combine(_outDir, name + ".png");
            File.WriteAllBytes(outPath, bytes);
            Debug.Log($"CaptureTool wrote {bytes.Length} bytes to {outPath}");
        }

        public static void CIShot()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("CIShotCamera");
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = EchoLocation.Game.CameraRig.DefaultViewHalfHeight;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 100f;
            camGo.transform.position = new Vector3(0, 0, -10);

            // Something non-black in frame proves the render path, not just the clear.
            var quadGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quadGo.transform.position = Vector3.zero;
            quadGo.GetComponent<Renderer>().sharedMaterial.color = Color.white;

            var rt = new RenderTexture(640, 360, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();

            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = null;
            rt.Release();

            var bytes = tex.EncodeToPNG();
            var outPath = Path.Combine(ArtifactPaths.Dir("shots"), "shot.png");
            File.WriteAllBytes(outPath, bytes);

            Debug.Log($"CIShot wrote {bytes.Length} bytes to {outPath}");
            EditorApplication.Exit(0);
        }
    }
}
