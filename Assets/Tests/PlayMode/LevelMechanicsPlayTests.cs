using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.SceneManagement;
using EchoLocation.Game;

namespace EchoLocation.Tests
{
    // Keys, doors, plates and deadly red, in the real Gameplay scene.
    public class LevelMechanicsPlayTests
    {
        private PlayerController _player;
        private GameBootstrap _boot;
        private RoomBuilder _room;

        private IEnumerator Load(string id)
        {
            LevelSession.ForcedLevelId = id;
            SceneManager.LoadScene("Gameplay");
            yield return null;
            yield return null;
            _player = Object.FindFirstObjectByType<PlayerController>();
            _boot = Object.FindFirstObjectByType<GameBootstrap>();
            _room = Object.FindFirstObjectByType<RoomBuilder>();
            DebugSeams.SwapInputSource(_player, new FakeInputSource());
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            LevelSession.ForcedLevelId = null;
            Time.timeScale = 1f;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Key_PickedUp_ThenWalkingToTheDoor_OpensIt()
        {
            yield return Load("06-the-key");
            Assert.AreEqual(1, _room.Doors.Count);
            Assert.IsFalse(_room.IsDoorOpen(0));
            int segments = _room.Segments.All.Count;

            DebugSeams.ForcePlayerAt(_player, _boot.Level.Level.Keys[0].Position.ToUnity());
            yield return null;
            Assert.AreEqual(1, _boot.Level.KeysHeld);

            // Door's left face is x = 0.92; stand within reach of it.
            DebugSeams.ForcePlayerAt(_player, new Vector2(0.92f - _room.tuning.playerRadius - 0.1f, 0f));
            yield return null;
            Assert.IsTrue(_room.IsDoorOpen(0));
            Assert.IsFalse(_room.Doors[0].GetComponent<Collider2D>().enabled);
            Assert.AreEqual(segments, _room.Segments.All.Count, "opening a door must not renumber segments");
        }

        [UnityTest]
        public IEnumerator Door_StaysShut_WithoutTheKey()
        {
            yield return Load("06-the-key");
            DebugSeams.ForcePlayerAt(_player, new Vector2(0.5f, 0f));
            yield return null;
            Assert.IsFalse(_room.IsDoorOpen(0));
        }

        [UnityTest]
        public IEnumerator Plate_OpensItsDoor_ForGood()
        {
            yield return Load("07-pressure-plate");
            DebugSeams.ForcePlayerAt(_player, _boot.Level.Level.Plates[0].Center.ToUnity());
            yield return null;
            Assert.IsTrue(_room.IsDoorOpen(0));
            DebugSeams.ForcePlayerAt(_player, new Vector2(-4f, 0f));
            yield return null;
            Assert.IsTrue(_room.IsDoorOpen(0), "a plate with no seconds latches");
        }

        [UnityTest]
        public IEnumerator TouchingRed_KillsThePlayer_OnDangerLevels()
        {
            yield return Load("09-deadly-red");
            Assert.IsTrue(_boot.Level.Level.RedKills);
            // Box at (-2.5,-1.2), 0.8 wide: its left face is x = -2.9.
            DebugSeams.ForcePlayerAt(_player, new Vector2(-2.9f - _room.tuning.playerRadius - 0.02f, -1.2f));
            yield return null;
            Assert.IsTrue(_boot.Level.Dead);
            Assert.IsFalse(_player.enabled);
        }

        [UnityTest]
        public IEnumerator RedWalls_AreHarmless_BeforeTheDangerStage()
        {
            yield return Load("04-red-walls");
            DebugSeams.ForcePlayerAt(_player, new Vector2(3f - _room.tuning.playerRadius - 0.02f, 0f));
            yield return null;
            Assert.IsFalse(_boot.Level.Dead);
        }
    }
}
