using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.SceneManagement;
using EchoLocation.Game;

namespace EchoLocation.Tests
{
    // Regression test for a real stage 2 bug: a voice press in the real
    // Gameplay scene crashed the first echo (an uninitialized SurfaceMemory
    // was still being driven). Exercises the scene end to end through the
    // real voice button wiring, the one path none of SurfaceMemoryGpuTests's
    // hand-built fixtures goes through. Since stage 6 there is no flag to
    // set: SurfaceMemoryGpu is the only renderer, and the CPU SurfaceMemory
    // left in the scene must stay switched off.
    public class GpuSurfaceMemoryIntegrationTests
    {

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            SceneManager.LoadScene("Gameplay");
            yield return null;
            yield return null; // let Awake/Start finish wiring the scene

            DebugSeams.AdvanceClock(0f); // engage manual clock mode for deterministic timing
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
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
            Assert.IsTrue(surfaceMemoryGpu.enabled, "SurfaceMemoryGpu must be enabled");
            var cpuMemory = Object.FindFirstObjectByType<SurfaceMemory>();
            if (cpuMemory != null)
                Assert.IsFalse(cpuMemory.enabled, "the legacy CPU SurfaceMemory must stay switched off");

            // player.OnVoice is the real voice button's own entry point:
            // GameBootstrap -> WaveSystem.EmitVoice -> EchoScheduler ->
            // SurfaceMemoryGpu.Press.
            player.OnVoice?.Invoke();
            yield return null;

            LogAssert.NoUnexpectedReceived();
            Assert.Greater(surfaceMemoryGpu.MeshRebuildCount, 0,
                "a voice press must have reached SurfaceMemoryGpu.Press through the real voice wiring");
        }
    }
}
