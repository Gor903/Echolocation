using System.Collections;
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using EchoLocation.Game;

namespace EchoLocation.Tests
{
    // Gor (17 Dec): playing level after level made the game lag more and
    // more, while replaying one level never did. These tests go through
    // the levels the way NEXT LEVEL does (change the saved level, reload
    // the scene), send waves, and check that nothing piles up from one
    // scene to the next. Each scene's numbers are logged as "[perf]" lines,
    // which the CI script prints.
    public class LevelChangeLeakTests
    {
        private int _savedIndex;

        [SetUp]
        public void SaveIndex()
        {
            _savedIndex = LevelSession.CurrentIndex;
            LevelSession.ForcedLevelId = null;
            ClockDriver.EchoClock.Manual = false;
        }

        [TearDown]
        public void RestoreIndex()
        {
            LevelSession.CurrentIndex = _savedIndex;
            ClockDriver.EchoClock.Manual = false;
            Time.timeScale = 1f;
        }

        private struct Sample
        {
            public string Level;
            public float AvgMs, MaxMs;
            public int GameObjects, Meshes, Clips, Textures, Materials, Sprites, Behaviours, AllObjects;
            public long ManagedKb;
        }

        private static IEnumerator PlayCurrentLevel(List<Sample> into, int waves)
        {
            SceneManager.LoadScene("Gameplay");
            yield return null;
            yield return null;
            var boot = Object.FindFirstObjectByType<GameBootstrap>();
            var player = Object.FindFirstObjectByType<PlayerController>();
            var fake = new FakeInputSource();
            DebugSeams.SwapInputSource(player, fake);

            float total = 0f, max = 0f;
            int frames = 0;
            for (int w = 0; w < waves; w++)
            {
                boot.waveSystem.EmitVoice(player.transform.position);
                if (boot.Level != null) boot.Level.OnWave(player.transform.position);
                // Walk around a little while the wave runs, like a player.
                for (int f = 0; f < 40; f++)
                {
                    fake.MoveAxis = new Vector2(Mathf.Cos(f * 0.2f + w), Mathf.Sin(f * 0.2f + w));
                    float start = Time.realtimeSinceStartup;
                    yield return null;
                    float ms = (Time.realtimeSinceStartup - start) * 1000f;
                    total += ms;
                    max = Mathf.Max(max, ms);
                    frames++;
                }
                // Let the next press through the voice gate.
                DebugSeams.AdvanceClock(boot.room.tuning.lifeSeconds + boot.room.tuning.voiceCooldown + 0.1f);
                ClockDriver.EchoClock.Manual = false;
            }

            System.GC.Collect();
            into.Add(new Sample
            {
                Level = boot.Level != null ? boot.Level.Level.Id : "?",
                AvgMs = total / Mathf.Max(1, frames),
                MaxMs = max,
                GameObjects = Resources.FindObjectsOfTypeAll<GameObject>().Length,
                Meshes = Resources.FindObjectsOfTypeAll<Mesh>().Length,
                Clips = Resources.FindObjectsOfTypeAll<AudioClip>().Length,
                Textures = Resources.FindObjectsOfTypeAll<Texture2D>().Length,
                Materials = Resources.FindObjectsOfTypeAll<Material>().Length,
                Sprites = Resources.FindObjectsOfTypeAll<Sprite>().Length,
                Behaviours = Resources.FindObjectsOfTypeAll<MonoBehaviour>().Length,
                AllObjects = Resources.FindObjectsOfTypeAll<Object>().Length,
                ManagedKb = System.GC.GetTotalMemory(false) / 1024,
            });
            var s = into[into.Count - 1];
            Debug.Log($"[perf] {s.Level,-22} avg {s.AvgMs,6:F2} ms  max {s.MaxMs,6:F1} ms  go {s.GameObjects}  mesh {s.Meshes}  clip {s.Clips}  tex {s.Textures}  mat {s.Materials}  sprite {s.Sprites}  mb {s.Behaviours}  all {s.AllObjects}  heap {s.ManagedKb} KB  clock {ClockDriver.EchoClock.Now:F1}");
        }

        private static string Table(List<Sample> samples)
        {
            var sb = new StringBuilder();
            foreach (var s in samples) sb.Append($"{s.Level}:{s.AllObjects}/{s.AvgMs:F1}ms ");
            return sb.ToString();
        }

        [UnityTest]
        public IEnumerator NextLevelTwiceThroughAllLevels_PilesNothingUp()
        {
            int count = LevelSession.Count;
            Assert.Greater(count, 1);
            var samples = new List<Sample>();
            for (int lap = 0; lap < 2; lap++)
            {
                for (int i = 0; i < count; i++)
                {
                    LevelSession.CurrentIndex = i;
                    yield return PlayCurrentLevel(samples, waves: 3);
                }
            }

            for (int i = 0; i < count; i++)
            {
                var first = samples[i];
                var second = samples[count + i];
                Assert.LessOrEqual(second.AllObjects, first.AllObjects + 20,
                    $"{first.Level}: {first.AllObjects} objects on lap 1, {second.AllObjects} on lap 2. {Table(samples)}");
                Assert.LessOrEqual(second.AvgMs, first.AvgMs * 2f + 4f,
                    $"{first.Level}: {first.AvgMs:F1} ms a frame on lap 1, {second.AvgMs:F1} on lap 2. {Table(samples)}");
            }
        }

        [UnityTest]
        public IEnumerator RetryOneLevel_PilesNothingUp()
        {
            var samples = new List<Sample>();
            LevelSession.CurrentIndex = LevelSession.Count - 1;
            for (int i = 0; i < 6; i++) yield return PlayCurrentLevel(samples, waves: 3);
            Assert.LessOrEqual(samples[5].AllObjects, samples[1].AllObjects + 20, Table(samples));
        }
    }
}
