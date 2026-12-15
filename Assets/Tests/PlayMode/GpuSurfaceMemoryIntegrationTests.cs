using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.SceneManagement;
using EchoLocation.Game;

namespace EchoLocation.Tests
{
    // Regression test for a real bug this stage introduced: EchoScheduler
    // still unconditionally calls surfaceMemory.Reveal() directly (its own
    // gating rewrite is Stage 4, not this one) - disabling SurfaceMemory
    // without still Initialize()-ing it left _timers null and crashed the
    // very first echo. Exercises the real Gameplay scene end to end with
    // the flag on, the one path none of SurfaceMemoryGpuTests's hand-built
    // fixtures goes through.
    public class GpuSurfaceMemoryIntegrationTests
    {
        private TuningAsset _tuning;
        private bool _originalFlag;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            SceneManager.LoadScene("Gameplay");
            _tuning = Object.FindFirstObjectByType<RoomBuilder>().tuning;
            _originalFlag = _tuning.useGpuSurfaceMemory;
            _tuning.useGpuSurfaceMemory = true; // set before Start() runs, on the next yield

            yield return null;
            yield return null; // let Awake/Start finish wiring the scene

            DebugSeams.AdvanceClock(0f); // engage manual clock mode for deterministic timing
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            _tuning.useGpuSurfaceMemory = _originalFlag;
            ClockDriver.EchoClock.Manual = false;
            // This fixture sorts immediately before ReflectivityRevealTests,
            // which builds its own room straight into the active scene rather
            // than loading one - so the Gameplay scene loaded above would
            // leave a second set of wall colliders for its raycasts to hit.
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                Object.Destroy(go);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator VoicePress_WithGpuSurfaceMemoryOn_RebuildsAMesh_AndLogsNoException()
        {
            var player = Object.FindFirstObjectByType<PlayerController>();
            var waveSystem = Object.FindFirstObjectByType<WaveSystem>();
            var surfaceMemoryGpu = Object.FindFirstObjectByType<SurfaceMemoryGpu>();
            Assert.IsNotNull(player);
            Assert.IsNotNull(waveSystem);
            Assert.IsNotNull(surfaceMemoryGpu);
            Assert.IsTrue(surfaceMemoryGpu.enabled, "SurfaceMemoryGpu must be the enabled half of the pair when the flag is on");

            // player.OnVoice (not DebugSeams.ForceVoice, which only drives
            // WaveSystem directly) is GameBootstrap's own wiring point for
            // SurfaceMemoryGpu.Press - fire it the same way the real voice
            // button does.
            player.OnVoice?.Invoke();
            yield return null;

            LogAssert.NoUnexpectedReceived();
            Assert.Greater(surfaceMemoryGpu.MeshRebuildCount, 0,
                "a voice press must have reached SurfaceMemoryGpu.Press via GameBootstrap's own wiring");
        }
    }
}
