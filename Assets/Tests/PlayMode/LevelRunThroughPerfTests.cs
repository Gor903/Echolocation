using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.TestTools;
using EchoLocation.Core;
using EchoLocation.Game;

namespace EchoLocation.Tests
{
    // Gor (18 Dec, version 8): "it starts to lag when I pass more levels".
    // Plays every level for a few real seconds the way a player does
    // (voice pressed whenever the gate allows, walking, sound sources on
    // their own beat), walks onto the exit and presses the real NEXT LEVEL
    // button. Logs per level what costs time on a phone: CPU frame time,
    // how much of the screen the blended wave geometry covers (GPU fill;
    // CI has no GPU, so it is measured from the meshes), live waves and
    // drawn reveal vertices.
    public class LevelRunThroughPerfTests
    {
        private const float SecondsPerLevel = 4f;
        private int _savedIndex;
        private int _savedFrameRate;

        [SetUp]
        public void SetUp()
        {
            _savedIndex = LevelSession.CurrentIndex;
            _savedFrameRate = Application.targetFrameRate;
            Application.targetFrameRate = 30;
            LevelSession.ForcedLevelId = null;
            ClockDriver.EchoClock.Manual = false;
        }

        [TearDown]
        public void TearDown()
        {
            LevelSession.CurrentIndex = _savedIndex;
            Application.targetFrameRate = _savedFrameRate;
            ClockDriver.EchoClock.Manual = false;
            Time.timeScale = 1f;
        }

        private static float Area(IReadOnlyList<Vec2> p)
        {
            float a = 0f;
            for (int i = 0; i < p.Count; i++)
            {
                var u = p[i];
                var v = p[(i + 1) % p.Count];
                a += u.X * v.Y - v.X * u.Y;
            }
            return Mathf.Abs(a) * 0.5f;
        }

        // Screen fraction covered by the wave meshes being drawn this frame.
        public static float WaveFill(WaveSystem waves, WaveRendererGpu renderer)
        {
            var cam = Camera.main;
            if (cam == null || renderer == null || !renderer.GetComponent<MeshRenderer>().enabled) return 0f;
            float view = (2f * cam.orthographicSize) * (2f * cam.orthographicSize * cam.aspect);
            float area = 0f;
            foreach (var w in waves.ActiveVisibilityWaves)
            {
                area += Area(w.Fan);
                foreach (var m in w.Mirrors)
                {
                    int n = Mathf.Min(m.Wall.Length, m.Fan.Length);
                    for (int i = 0; i + 1 < n; i++)
                        area += Area(new[] { m.Wall[i], m.Fan[i], m.Fan[i + 1], m.Wall[i + 1] });
                }
            }
            return area / view;
        }

        [UnityTest]
        public IEnumerator PlayEveryLevel_ThenNext_LogsTheCost()
        {
            int count = LevelSession.Count;
            LevelSession.CurrentIndex = 0;
            TestScenes.LoadGame();
            for (int level = 0; level < count; level++)
            {
                yield return null;
                yield return null;
                var boot = Object.FindFirstObjectByType<GameBootstrap>();
                var player = Object.FindFirstObjectByType<PlayerController>();
                var memory = Object.FindFirstObjectByType<SurfaceMemoryGpu>();
                var fake = new FakeInputSource();
                DebugSeams.SwapInputSource(player, fake);

                float start = Time.realtimeSinceStartup, sumMs = 0f, maxMs = 0f, sumFill = 0f, maxFill = 0f;
                int frames = 0, maxWaves = 0, maxVerts = 0;
                while (Time.realtimeSinceStartup - start < SecondsPerLevel)
                {
                    fake.VoicePressedThisFrame = true;
                    fake.MoveAxis = new Vector2(Mathf.Cos(frames * 0.05f), Mathf.Sin(frames * 0.07f));
                    yield return null;
                    float ms = Time.unscaledDeltaTime * 1000f;
                    sumMs += ms;
                    maxMs = Mathf.Max(maxMs, ms);
                    float fill = WaveFill(boot.waveSystem, boot.waveRendererGpu);
                    sumFill += fill;
                    maxFill = Mathf.Max(maxFill, fill);
                    maxWaves = Mathf.Max(maxWaves, boot.waveSystem.ActiveVisibilityWaves.Count);
                    int verts = 0;
                    for (int s = 0; s <= SurfaceMemoryGpu.TrailSlotIndex; s++) verts += memory.SlotMesh(s).vertexCount;
                    maxVerts = Mathf.Max(maxVerts, verts);
                    frames++;
                }
                fake.VoicePressedThisFrame = false;
                fake.MoveAxis = Vector2.zero;

                var lvl = boot.Level.Level;
                Debug.Log($"[perf] run {level + 1,2} {lvl.Id,-24} frame avg {sumMs / frames,5:F1} max {maxMs,5:F1} ms  " +
                          $"wave fill avg {sumFill / frames,4:F2} max {maxFill,4:F2} screens  waves max {maxWaves}  " +
                          $"reveal verts max {maxVerts}  sources {lvl.Sources.Count}  segments {boot.room.Segments.All.Count}  " +
                          $"objects {Resources.FindObjectsOfTypeAll<Object>().Length}  heap {System.GC.GetTotalMemory(false) / 1024} KB  clock {ClockDriver.EchoClock.Now:F0}");

                // Finish the level and press the real NEXT LEVEL button.
                DebugSeams.ForcePlayerAt(player, lvl.Exit.Center.ToUnity());
                yield return null;
                yield return null;
                if (level == count - 1) break;
                if (!boot.Level.Completed)
                {
                    // Walked into red on a danger level: go on as NEXT would.
                    Assert.IsTrue(boot.Level.Dead, $"{lvl.Id}: standing on the exit completes it");
                    LevelSession.CurrentIndex = level + 1;
                    TestScenes.LoadGame();
                    continue;
                }
                var panel = GameObject.Find("LevelCompletePanel");
                Assert.IsNotNull(panel);
                var next = panel.GetComponentsInChildren<Button>(true)[0];
                next.onClick.Invoke();
            }
        }
    }
}
