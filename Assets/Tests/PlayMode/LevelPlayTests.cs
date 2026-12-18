using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.SceneManagement;
using EchoLocation.Game;

namespace EchoLocation.Tests
{
    // A world file loaded into the real game scene: walls come from the
    // file, a wave reveals the exit, and walking onto it completes the
    // level with stars for the waves used.
    public class LevelPlayTests
    {
        private PlayerController _player;
        private GameBootstrap _boot;
        private RoomBuilder _room;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            LevelSession.ForcedLevelId = "01-first-echo";
            TestScenes.LoadGame();
            yield return null;
            yield return null;
            _player = Object.FindFirstObjectByType<PlayerController>();
            _boot = Object.FindFirstObjectByType<GameBootstrap>();
            _room = Object.FindFirstObjectByType<RoomBuilder>();
            DebugSeams.SwapInputSource(_player, new FakeInputSource());
            DebugSeams.AdvanceClock(0f);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            ClockDriver.EchoClock.Manual = false;
            LevelSession.ForcedLevelId = null;
            Time.timeScale = 1f;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Level1_BuildsTheFilesRoom_AndSpawnsThePlayerThere()
        {
            yield return null;
            Assert.IsNotNull(_boot.Level, "a LevelRunner must be running");
            Assert.AreEqual("01-first-echo", _room.Level.Id);
            Assert.AreEqual(4, _room.WallEdgeReflectivity.Count, "level 1 is a plain 4-wall room");
            Assert.AreEqual(-3f, _player.transform.position.x, 1e-3f);
            Assert.AreEqual(0f, _player.transform.position.y, 1e-3f);
        }

        [UnityTest]
        public IEnumerator AWaveFromTheSpawn_LightsTheExit_WhenItsEchoIsBack()
        {
            var exit = _boot.Level.Exit;
            Assert.AreEqual(0f, exit.Brightness, "the exit is dark before any wave");

            _boot.Level.OnWave(_player.transform.position);
            yield return null;
            Assert.IsFalse(exit.EverRevealed, "the wave hasn't reached the exit 6 m away yet");

            // Gor, 18 Dec: the exit shows only once its echo is back.
            DebugSeams.AdvanceClock(6f / _room.tuning.waveSpeed + 0.05f);
            yield return null;
            Assert.IsFalse(exit.EverRevealed, "the wave has hit the exit, but its echo isn't back yet");

            DebugSeams.AdvanceClock(6f / _room.tuning.waveSpeed);
            yield return null;
            Assert.IsTrue(exit.EverRevealed);
            Assert.Greater(exit.Brightness, 0.9f);
            Assert.AreEqual(1, _boot.Level.WavesUsed);
        }

        [UnityTest]
        public IEnumerator WalkingOntoTheExit_CompletesTheLevel_WithStars()
        {
            _boot.Level.OnWave(_player.transform.position);
            DebugSeams.ForcePlayerAt(_player, new Vector2(3f, 0f));
            yield return null;
            Assert.IsTrue(_boot.Level.Completed);
            Assert.IsFalse(_player.enabled, "the player stops once the level is complete");
            Assert.AreEqual(3, _boot.Level.Level.StarsFor(_boot.Level.WavesUsed));
            Assert.IsNotNull(GameObject.Find("LevelCompletePanel"));
        }
    }
}
