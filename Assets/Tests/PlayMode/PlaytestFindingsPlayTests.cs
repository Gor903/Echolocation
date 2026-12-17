using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.SceneManagement;
using EchoLocation.Core;
using EchoLocation.Game;

namespace EchoLocation.Tests
{
    // findings.txt (Gor's 12 Dec playtest notes) checked in the running
    // game with Tuning.asset's flags as shipped (useGpuSurfaceMemory,
    // useGpuWaveRenderer, useVisibilityGating all on). RevealGatingTest is
    // the walls-only heptagon the notes were written in: A(-3,-3) B(3,-3)
    // C(3,1) D(1,1) E(1,3) F(-1,3) G(-3,1). The engine-free geometry behind
    // these lives in EditMode/PlaytestFindingsTests.cs.
    public class PlaytestFindingsPlayTests
    {
        private const string ShotDir = "docs/playtest-findings";

        private PlayerController _player;
        private WaveSystem _waveSystem;
        private SurfaceMemoryGpu _memory;
        private TuningAsset _tuning;
        private FakeInputSource _input;

        private static readonly Vector2 InCornerC = new Vector2(2.7f, 0.7f);
        private static readonly Vector2 OnCdNearD = new Vector2(1.3f, 0.7f);
        private static readonly Vector2 E = new Vector2(1, 3);
        private static readonly Vector2 F = new Vector2(-1, 3);

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            SceneManager.LoadScene("RevealGatingTest");
            yield return null;
            yield return null;

            _player = Object.FindFirstObjectByType<PlayerController>();
            _waveSystem = Object.FindFirstObjectByType<WaveSystem>();
            _memory = Object.FindFirstObjectByType<SurfaceMemoryGpu>();
            _tuning = _waveSystem.tuning;
            _input = new FakeInputSource();
            DebugSeams.SwapInputSource(_player, _input);
            DebugSeams.AdvanceClock(0f);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            ClockDriver.EchoClock.Manual = false;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Precondition_FlagsUnderTestAreOn()
        {
            yield return null;
            Assert.IsTrue(_tuning.useGpuWaveRenderer, "Tuning.asset useGpuWaveRenderer");
            Assert.IsTrue(_tuning.useGpuSurfaceMemory, "Tuning.asset useGpuSurfaceMemory");
            Assert.IsTrue(_tuning.useVisibilityGating, "Tuning.asset useVisibilityGating");
            Assert.IsNotNull(_memory, "RevealGatingTest must carry SurfaceMemoryGpu");
        }

        // A real press, through PlayerController's own gate - not
        // DebugSeams.ForceVoice, which goes around it.
        private IEnumerator PressVoice()
        {
            _input.VoicePressedThisFrame = true;
            yield return null;
            _input.VoicePressedThisFrame = false;
            yield return null;
        }

        // "if one wave is running, second one can't be started, it will
        // have duration between one and next waves"
        [UnityTest]
        public IEnumerator SecondPress_WhileAWaveRuns_StartsNoSecondWave()
        {
            DebugSeams.ForcePlayerAt(_player, InCornerC);
            yield return null;

            int before = _waveSystem.VisibilityWaveVersion;
            yield return PressVoice();
            Assert.AreEqual(before + 1, _waveSystem.VisibilityWaveVersion, "first press starts a wave");

            float life = _tuning.lifeSeconds;
            float elapsed = 0f; // manual clock: PressVoice's frames don't advance it
            foreach (float t in new[] { 0.2f, life * 0.5f, life * 0.95f, life + _tuning.voiceCooldown * 0.5f })
            {
                DebugSeams.AdvanceClock(t - elapsed);
                elapsed = t;
                yield return PressVoice();
                Assert.AreEqual(before + 1, _waveSystem.VisibilityWaveVersion, $"a second wave started {t:F2}s after the first");
                Assert.LessOrEqual(_waveSystem.ActiveVisibilityWaves.Count, 1);
            }

            DebugSeams.AdvanceClock(10f);
            yield return null;
            yield return PressVoice();
            Assert.AreEqual(before + 2, _waveSystem.VisibilityWaveVersion, "a press after the wave and the gap must start the next wave");
        }

        // Finding 1: from corner C, EF must never light - not while the echo
        // is due, not in hold, not in the fading trail.
        [UnityTest]
        public IEnumerator Finding1_FromCornerC_WallEF_NeverLights()
        {
            DebugSeams.ForcePlayerAt(_player, InCornerC);
            yield return null;
            DebugSeams.ForceVoice(_waveSystem, InCornerC);
            yield return null;

            var efMid = (E + F) * 0.5f + new Vector2(0f, -0.01f);
            float end = _tuning.lifeSeconds * 2f + _tuning.holdSeconds + _tuning.fadeSeconds + 1f;
            for (float t = 0f; t < end; t += 0.25f)
            {
                DebugSeams.AdvanceClock(0.25f);
                yield return null;
                for (int k = 0; k <= 8; k++)
                {
                    var p = Vector2.Lerp(E, F, k / 8f) + new Vector2(0f, -0.01f);
                    Assert.AreEqual(MemoryState.Forgotten, _memory.StateAt(p), $"EF lit at {p} after {t:F2}s");
                }
            }
            Assert.AreEqual(MemoryState.Forgotten, _memory.StateAt(efMid));
        }

        // Finding 2 (EF half): from CD near D, EF stays dark.
        [UnityTest]
        public IEnumerator Finding2_FromCdNearD_WallEF_NeverLights()
        {
            DebugSeams.ForcePlayerAt(_player, OnCdNearD);
            yield return null;
            DebugSeams.ForceVoice(_waveSystem, OnCdNearD);
            yield return null;

            float end = _tuning.lifeSeconds * 2f + _tuning.holdSeconds + _tuning.fadeSeconds + 1f;
            for (float t = 0f; t < end; t += 0.25f)
            {
                DebugSeams.AdvanceClock(0.25f);
                yield return null;
                for (int k = 0; k <= 8; k++)
                {
                    var p = Vector2.Lerp(E, F, k / 8f) + new Vector2(0f, -0.01f);
                    Assert.AreEqual(MemoryState.Forgotten, _memory.StateAt(p), $"EF lit at {p} after {t:F2}s");
                }
            }
        }

        // Screenshot check for Gor (not an automatic pass/fail on looks):
        // the two playtest spots, the ring through its life, then the trail.
        // Files land in docs/playtest-findings/.
        [UnityTest]
        public IEnumerator CapturePlaytestSpots()
        {
            foreach (var (name, at) in new[] { ("cornerC", InCornerC), ("cdNearD", OnCdNearD) })
            {
                DebugSeams.AdvanceClock(20f); // clear any earlier wave and trail
                yield return null;
                DebugSeams.ForcePlayerAt(_player, at);
                yield return null;
                DebugSeams.ForceVoice(_waveSystem, at);
                yield return null;

                float elapsed = 0f;
                foreach (float t in new[] { 0.1f, 0.4f, 0.8f, 1.2f, 1.45f, 3.0f, 6.0f })
                {
                    DebugSeams.AdvanceClock(t - elapsed);
                    elapsed = t;
                    yield return null;
                    Shoot($"{name}_{t:0.00}s");
                }
            }
        }

        private static void Shoot(string name)
        {
            var cam = Camera.main;
            Assert.IsNotNull(cam, $"no main camera for {name}");

            var rt = new RenderTexture(1080, 1080, 24, RenderTextureFormat.ARGB32);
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

            Directory.CreateDirectory(ShotDir);
            string path = Path.Combine(ShotDir, name + ".png");
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.Destroy(tex);
            TestContext.WriteLine($"wrote {path}");
        }
    }
}
