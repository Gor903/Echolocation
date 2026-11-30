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
    public static class CaptureTool
    {
        private struct Step
        {
            public string Name;
            public Action Apply;
        }

        private static Queue<Step> _steps;
        private static int _tickInStep;
        private static int _framesWaited;
        private static PlayerController _player;
        private static WaveSystem _waveSystem;

        public static void CIShotSet()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Gameplay.unity");

            _steps = new Queue<Step>();
            _steps.Enqueue(new Step { Name = "gameplay_0_start", Apply = () => DebugSeams.AdvanceClock(0f) });
            _steps.Enqueue(new Step
            {
                Name = "gameplay_1_wave_0.15s",
                Apply = () =>
                {
                    DebugSeams.ForceVoice(_waveSystem, _player.transform.position);
                    DebugSeams.AdvanceClock(0.15f);
                }
            });
            _steps.Enqueue(new Step { Name = "gameplay_2_wave_0.6s", Apply = () => DebugSeams.AdvanceClock(0.45f) });
            _steps.Enqueue(new Step { Name = "gameplay_3_wave_1.2s", Apply = () => DebugSeams.AdvanceClock(0.6f) });
            _steps.Enqueue(new Step { Name = "gameplay_4_memory_5s", Apply = () => DebugSeams.AdvanceClock(3.8f) });

            _framesWaited = 0;
            _tickInStep = 0;
            EditorApplication.update += OnUpdate;
            EditorApplication.isPlaying = true;
        }

        private static void OnUpdate()
        {
            if (!EditorApplication.isPlaying) return;

            _framesWaited++;
            if (_framesWaited < 6) return; // let Awake/Start finish wiring the scene

            if (_player == null)
            {
                _player = UnityEngine.Object.FindFirstObjectByType<PlayerController>();
                _waveSystem = UnityEngine.Object.FindFirstObjectByType<WaveSystem>();
                if (_player == null || _waveSystem == null)
                {
                    Debug.LogError("CIShotSet: PlayerController or WaveSystem not found in Gameplay scene.");
                    Finish();
                    return;
                }
            }

            if (_steps.Count == 0)
            {
                Finish();
                return;
            }

            _tickInStep++;
            if (_tickInStep == 1)
            {
                _steps.Peek().Apply();
                return; // let this frame's Update/LateUpdate pick up the change before we render
            }

            var step = _steps.Dequeue();
            Shoot(step.Name);
            _tickInStep = 0;
        }

        private static void Finish()
        {
            EditorApplication.update -= OnUpdate;
            EditorApplication.isPlaying = false;
            EditorApplication.delayCall += () => EditorApplication.Exit(0);
        }

        private static void Shoot(string name)
        {
            var cam = Camera.main;
            if (cam == null)
            {
                Debug.LogError($"CIShotSet: no main camera found for step {name}.");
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
            var outDir = Path.Combine(Application.dataPath, "..", "Logs", "shots");
            Directory.CreateDirectory(outDir);
            var outPath = Path.Combine(outDir, name + ".png");
            File.WriteAllBytes(outPath, bytes);
            Debug.Log($"CIShotSet wrote {bytes.Length} bytes to {outPath}");
        }

        public static void CIShot()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("CIShotCamera");
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 9f;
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
            var outDir = Path.Combine(Application.dataPath, "..", "Logs");
            Directory.CreateDirectory(outDir);
            var outPath = Path.Combine(outDir, "shot.png");
            File.WriteAllBytes(outPath, bytes);

            Debug.Log($"CIShot wrote {bytes.Length} bytes to {outPath}");
            EditorApplication.Exit(0);
        }
    }
}
