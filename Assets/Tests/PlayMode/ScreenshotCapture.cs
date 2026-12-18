using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.SceneManagement;
using EchoLocation.Game;

namespace EchoLocation.Tests
{
    // Phase 8 store screenshots. Not a correctness test - a utility that
    // reuses the PlayMode harness because it is the one play-mode path
    // confirmed to actually complete under -batchmode on this machine (see
    // the comment on Editor/CaptureTool.cs). Two capture methods were tried
    // and rejected before this one, both confirmed on this machine:
    //  - Camera.Render() into a RenderTexture under -nographics segfaults
    //    (no real graphics device to render with).
    //  - ScreenCapture.CaptureScreenshotAsTexture + WaitForEndOfFrame hangs
    //    indefinitely under -batchmode (a known Unity limitation - batch
    //    mode does not run the frame pump WaitForEndOfFrame waits on).
    // What works: Camera.Render() into a RenderTexture, run WITHOUT
    // -nographics (a real DISPLAY, confirmed present on this machine) so a
    // real graphics device exists. That path originally missed the UI
    // because Canvases were Screen Space - Overlay, which composites
    // straight to the display rather than through the camera - fixed by
    // switching both scenes to Screen Space - Camera in SceneBuilder.
    public class ScreenshotCapture
    {
        private static string OutDir => ArtifactPaths.Dir("store-art", "screenshots");

        // Camera.Render under -nographics (CI) has no graphics device and
        // segfaults the editor (seen again 18 Dec, once the exit became a
        // star sprite): only capture where there is a real device.
        [SetUp]
        public void NeedsAGraphicsDevice()
        {
            Assume.That(SystemInfo.graphicsDeviceType, Is.Not.EqualTo(UnityEngine.Rendering.GraphicsDeviceType.Null),
                "screenshots need a graphics device (not -nographics)");
        }

        [TearDown]
        public void TearDown()
        {
            ClockDriver.EchoClock.Manual = false;
            LevelSession.ForcedLevelId = null;
        }

        [UnityTest]
        public IEnumerator CaptureStartScreen()
        {
            SceneManager.LoadScene("Start");
            yield return null;
            yield return null; // let Awake finish wiring the scene

            Shoot("store_0_start_screen");
        }

        [UnityTest]
        public IEnumerator CaptureGameplaySequence()
        {
            LevelSession.ForcedLevelId = "22-hotel";
            SceneManager.LoadScene("Gameplay");
            yield return null;
            yield return null;

            var player = Object.FindFirstObjectByType<PlayerController>();
            var waveSystem = Object.FindFirstObjectByType<WaveSystem>();
            Assume.That(player, Is.Not.Null);
            Assume.That(waveSystem, Is.Not.Null);

            DebugSeams.AdvanceClock(0f); // engage manual clock mode for deterministic timing
            yield return null;
            Shoot("gameplay_1_start");

            DebugSeams.ForceVoice(waveSystem, player.transform.position);
            yield return null;
            DebugSeams.AdvanceClock(0.15f);
            yield return null;
            Shoot("gameplay_2_wave_0.15s");

            DebugSeams.AdvanceClock(0.45f);
            yield return null;
            Shoot("gameplay_3_wave_0.6s");

            DebugSeams.AdvanceClock(0.6f);
            yield return null;
            Shoot("gameplay_4_notch_arc_1.2s");

            DebugSeams.AdvanceClock(3.8f);
            yield return null;
            Shoot("gameplay_5_memory_fade_5s");
        }

        private static void Shoot(string name)
        {
            var cam = Camera.main;
            Assert.IsNotNull(cam, $"no main camera found for step {name}");

            var rt = new RenderTexture(960, 540, 24, RenderTextureFormat.ARGB32);
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();

            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = prev;
            rt.Release();

            Directory.CreateDirectory(OutDir);
            string path = Path.Combine(OutDir, name + ".png");
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.Destroy(tex);

            TestContext.WriteLine($"ScreenshotCapture wrote {path}");
            Assert.IsTrue(File.Exists(path), $"{path} was not written");
        }
    }
}
