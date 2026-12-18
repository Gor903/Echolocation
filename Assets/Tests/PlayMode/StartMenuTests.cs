using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using EchoLocation.Game;

namespace EchoLocation.Tests
{
    // One scene: Game.unity opens on the start menu with the game switched
    // off, and START reloads it straight into a level.
    public class StartMenuTests
    {
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            GameBootstrap.OpenMenu = true;
            Time.timeScale = 1f;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Menu_ShowsStartScreen_AndNoGameRuns()
        {
            TestScenes.LoadMenu();
            yield return null;
            yield return null;

            Assert.IsNotNull(Object.FindFirstObjectByType<StartScreen>(), "the menu must show the start screen");
            Assert.IsNull(Object.FindFirstObjectByType<PlayerController>(), "no player on the menu");
            Assert.IsNull(Object.FindFirstObjectByType<WaveSystem>(), "no waves on the menu");
            Assert.IsNull(Object.FindFirstObjectByType<LevelRunner>(), "no level on the menu");
        }

        [UnityTest]
        public IEnumerator StartButton_PlaysALevel_InTheSameScene()
        {
            TestScenes.LoadMenu();
            yield return null;
            yield return null;

            var screen = Object.FindFirstObjectByType<StartScreen>();
            Assert.IsNotNull(screen);
            Assert.IsNotNull(screen.startButton, "START is copied from the pause menu's Resume button");
            screen.startButton.onClick.Invoke();
            yield return null;
            yield return null;

            Assert.AreEqual(GameBootstrap.SceneName, UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
            Assert.IsNull(Object.FindFirstObjectByType<StartScreen>(), "the menu is gone once a level plays");
            Assert.IsNotNull(Object.FindFirstObjectByType<PlayerController>());
            Assert.IsNotNull(Object.FindFirstObjectByType<LevelRunner>(), "START plays the chosen level");
        }
    }
}
