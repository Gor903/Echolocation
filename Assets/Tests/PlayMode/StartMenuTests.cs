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

        [UnityTest]
        public IEnumerator LevelButton_OpensLevelSelect_WithPassedOpenAndLockedTiles()
        {
            TestScenes.LoadMenu();
            yield return null;
            yield return null;

            var screen = Object.FindFirstObjectByType<StartScreen>();
            Assert.IsNotNull(screen);
            Assert.IsNotNull(screen.levelButton, "the start menu has a LEVEL button");
            screen.levelButton.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            yield return null;

            var select = Object.FindFirstObjectByType<LevelSelect>();
            Assert.IsNotNull(select, "LEVEL opens the level select");
            Assert.AreEqual(LevelSession.Count, select.tiles.Length, "one tile per level");
            for (int i = 0; i < select.tiles.Length; i++)
            {
                bool locked = LevelSession.StateOf(i) == EchoLocation.Core.LevelState.Locked;
                Assert.AreEqual(!locked, select.tiles[i].interactable, $"level {i + 1}: only locked tiles are not tappable");
            }
            Assert.IsTrue(select.tiles[0].interactable, "level 1 is always open");

            select.backButton.onClick.Invoke();
            yield return null;
            Assert.IsNull(Object.FindFirstObjectByType<LevelSelect>(), "BACK closes the level select");
            Assert.IsNotNull(Object.FindFirstObjectByType<StartScreen>(), "and the start menu is still there");
        }
        // Gor, 19 Dec: SETTINGS on the start menu: the sound choice and the
        // exit twinkle switch, then BACK.
        [UnityTest]
        public IEnumerator SettingsButton_OpensSettings_SoundAndExitTwinkle()
        {
            var savedSound = SoundSettings.Current;
            bool savedTwinkle = SoundSettings.ExitTwinkle;
            try
            {
                TestScenes.LoadMenu();
                yield return null;
                yield return null;

                var screen = Object.FindFirstObjectByType<StartScreen>();
                Assert.IsNotNull(screen.settingsButton, "the start menu has a SETTINGS button");
                screen.settingsButton.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                yield return null;

                var settings = Object.FindFirstObjectByType<SettingsScreen>();
                Assert.IsNotNull(settings, "SETTINGS opens the settings screen");
                Assert.IsNotNull(settings.soundButton);
                Assert.IsNotNull(settings.exitTwinkleButton);

                settings.soundButton.onClick.Invoke();
                Assert.AreEqual(EchoLocation.Core.EchoSounds.Next(savedSound), SoundSettings.Current, "SOUND moves to the next sound");

                settings.exitTwinkleButton.onClick.Invoke();
                Assert.AreEqual(!savedTwinkle, SoundSettings.ExitTwinkle, "EXIT TWINKLE switches");
                settings.exitTwinkleButton.onClick.Invoke();
                Assert.AreEqual(savedTwinkle, SoundSettings.ExitTwinkle, "and back");

                settings.backButton.onClick.Invoke();
                yield return null;
                Assert.IsNull(Object.FindFirstObjectByType<SettingsScreen>(), "BACK closes settings");
                Assert.IsNotNull(Object.FindFirstObjectByType<StartScreen>(), "and the start menu is still there");
            }
            finally
            {
                SoundSettings.Set(savedSound);
                SoundSettings.ExitTwinkle = savedTwinkle;
            }
        }
    }
}
