using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.SceneManagement;
using EchoLocation.Core;
using EchoLocation.Game;

namespace EchoLocation.Tests
{
    public class GameplayTests
    {
        private PlayerController _player;
        private WaveSystem _waveSystem;
        private SurfaceMemory _surfaceMemory;
        private RoomBuilder _room;
        private EchoScheduler _scheduler;
        private FakeInputSource _fakeInput;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            SceneManager.LoadScene("Gameplay");
            yield return null;
            yield return null; // let Awake/Start finish wiring the scene

            _player = Object.FindFirstObjectByType<PlayerController>();
            _waveSystem = Object.FindFirstObjectByType<WaveSystem>();
            _surfaceMemory = Object.FindFirstObjectByType<SurfaceMemory>();
            _room = Object.FindFirstObjectByType<RoomBuilder>();
            _scheduler = Object.FindFirstObjectByType<EchoScheduler>();

            _fakeInput = new FakeInputSource();
            DebugSeams.SwapInputSource(_player, _fakeInput);

            DebugSeams.AdvanceClock(0f); // engage manual clock mode for deterministic timing
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            ClockDriver.EchoClock.Manual = false;
            yield return null;
        }

        [UnityTest]
        public IEnumerator GameplayScene_Loads_WithNoExceptions()
        {
            LogAssert.NoUnexpectedReceived();
            Assert.IsNotNull(_player);
            Assert.IsNotNull(_waveSystem);
            Assert.IsNotNull(_room);
            yield return null;
        }

        [UnityTest]
        public IEnumerator WaveRendererAndSurfaceMemory_HaveAnAssetBackedMaterial()
        {
            // Regression test for a real device crash: both renderers used
            // to build their material via Shader.Find("Sprites/Default") in
            // Awake(). That shader is never referenced by any serialized
            // asset, so a release build strips it and Shader.Find returns
            // null on device - crashing the instant Gameplay loaded - even
            // though Shader.Find always succeeds in the Editor, since the
            // Editor never strips shaders. That gap means this test cannot
            // reproduce the original crash; it only locks in the structural
            // fix (a real material asset assigned by SceneBuilder, which
            // Unity's build pipeline always keeps reachable).
            yield return null;
            var waveRenderer = Object.FindFirstObjectByType<WaveRenderer>();
            var surfaceMemory = _surfaceMemory;

            Assert.IsNotNull(waveRenderer.material, "WaveRenderer.material was not assigned by SceneBuilder");
            Assert.IsNotNull(surfaceMemory.material, "SurfaceMemory.material was not assigned by SceneBuilder");
            Assert.IsNotNull(waveRenderer.GetComponent<MeshRenderer>().sharedMaterial);
            Assert.IsNotNull(surfaceMemory.GetComponent<MeshRenderer>().sharedMaterial);
#if UNITY_EDITOR
            Assert.IsTrue(UnityEditor.AssetDatabase.Contains(waveRenderer.material),
                "material must be a saved asset, not a Material constructed at runtime");
#endif
        }

        [UnityTest]
        public IEnumerator Room_ObjectsSpawned_BetweenMinAndMax()
        {
            yield return null;
            int count = _room.SpawnedObjects.Count;
            Assert.GreaterOrEqual(count, 1);
            Assert.LessOrEqual(count, _room.tuning.objectCountMax);
        }

        [UnityTest]
        public IEnumerator Spatializer_IsNone_AsTheContractAssumed()
        {
            yield return null;
            Assert.IsTrue(string.IsNullOrEmpty(AudioSettings.GetSpatializerPluginName()));
        }

        [UnityTest]
        public IEnumerator Player_MovesRight_WhenInputSourceReportsRightStick()
        {
            var start = _player.transform.position;
            _fakeInput.MoveAxis = Vector2.right;

            for (int i = 0; i < 10; i++)
            {
                yield return new WaitForFixedUpdate();
            }

            Assert.Greater(_player.transform.position.x, start.x);
        }

        [UnityTest]
        public IEnumerator Voice_RespectsCooldown_SecondPressWithinHalfSecondCreatesNoSecondWave()
        {
            _fakeInput.VoicePressedThisFrame = true;
            yield return null;
            int afterFirst = _waveSystem.ActiveWaves.Count;
            Assert.AreEqual(1, afterFirst);

            _fakeInput.VoicePressedThisFrame = true; // still within the 0.5s cooldown (clock is manual, frozen)
            yield return null;
            Assert.AreEqual(afterFirst, _waveSystem.ActiveWaves.Count);
        }

        [UnityTest]
        public IEnumerator VoicePress_ProducesAtLeastOneVisualReveal()
        {
            DebugSeams.ForceVoice(_waveSystem, _player.transform.position);
            yield return null;

            // Nearest wall sample is a few metres away; give the echo time to return.
            DebugSeams.AdvanceClock(3f);
            for (int i = 0; i < 5; i++) yield return null; // let EchoScheduler.Update drain due reveals

            Assert.Greater(_surfaceMemory.RevealedCount, 0,
                "expected at least one sample point revealed after a voice press and enough time for its echo to return");
        }

        [UnityTest]
        public IEnumerator VoicePress_ProducesAtLeastOneAudioEvent()
        {
            var echoAudio = Object.FindFirstObjectByType<EchoAudio>();
            DebugSeams.ForceVoice(_waveSystem, _player.transform.position);
            yield return null;
            DebugSeams.AdvanceClock(3f);
            for (int i = 0; i < 5; i++) yield return null;

            if (AudioSettings.outputSampleRate <= 0)
            {
                Assert.Ignore("no audio device in this batch-mode run; scheduling is covered by the reveal-count assertion instead");
                yield break;
            }
            Assert.Greater(echoAudio.EventsPlayed, 0);
        }

        [UnityTest]
        public IEnumerator RevealedPoint_IsForgotten_AfterHoldPlusFade()
        {
            DebugSeams.ForceVoice(_waveSystem, _player.transform.position);
            yield return null;
            DebugSeams.AdvanceClock(3f);
            for (int i = 0; i < 5; i++) yield return null;

            int revealedBefore = _surfaceMemory.RevealedCount;
            Assume.That(revealedBefore, Is.GreaterThan(0));

            DebugSeams.AdvanceClock(_room.tuning.holdSeconds + _room.tuning.fadeSeconds + 0.5f);
            yield return null;

            Assert.AreEqual(0, _surfaceMemory.RevealedCount,
                "every revealed point should have faded to Forgotten by hold+fade seconds later");
        }

        [UnityTest]
        public IEnumerator Player_StopsAtWall_AndDoesNotTunnelThrough()
        {
            // Drive the player hard toward the known bottom wall at y=-8.
            DebugSeams.ForcePlayerAt(_player, new Vector2(-4, -7.5f));
            _fakeInput.MoveAxis = Vector2.down;

            for (int i = 0; i < 60; i++)
            {
                yield return new WaitForFixedUpdate();
            }

            Assert.Greater(_player.transform.position.y, -8f,
                "the player must not tunnel past the room's bottom wall");
        }
    }
}
