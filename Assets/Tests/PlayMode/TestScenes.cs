using UnityEngine.SceneManagement;
using EchoLocation.Game;

namespace EchoLocation.Tests
{
    // The game has one scene (Game.unity). Tests pick what it shows on load.
    public static class TestScenes
    {
        // A level being played, past the start menu.
        public static void LoadGame()
        {
            GameBootstrap.OpenMenu = false;
            GameBootstrap.WallsOnlyTestRoom = false;
            SceneManager.LoadScene(GameBootstrap.SceneName);
        }

        // The start menu, as the app opens.
        public static void LoadMenu()
        {
            GameBootstrap.OpenMenu = true;
            GameBootstrap.WallsOnlyTestRoom = false;
            SceneManager.LoadScene(GameBootstrap.SceneName);
        }

        // The walls-only heptagon (findings.txt's room): no level file, no
        // objects, player at (-1,-1). Hand-checked reveal numbers need it.
        public static void LoadWallsOnlyRoom()
        {
            GameBootstrap.OpenMenu = false;
            GameBootstrap.WallsOnlyTestRoom = true;
            SceneManager.LoadScene(GameBootstrap.SceneName);
        }
    }
}
