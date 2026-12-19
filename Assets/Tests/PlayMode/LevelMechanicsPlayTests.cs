using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.SceneManagement;
using EchoLocation.Game;

namespace EchoLocation.Tests
{
    // Keys, doors, plates and deadly red, in the real game scene.
    public class LevelMechanicsPlayTests
    {
        private PlayerController _player;
        private GameBootstrap _boot;
        private RoomBuilder _room;

        private IEnumerator Load(string id)
        {
            LevelSession.ForcedLevelId = id;
            TestScenes.LoadGame();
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
            yield return Load("17-the-key");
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
            yield return Load("17-the-key");
            DebugSeams.ForcePlayerAt(_player, new Vector2(0.5f, 0f));
            yield return null;
            Assert.IsFalse(_room.IsDoorOpen(0));
        }

        [UnityTest]
        public IEnumerator Plate_OpensItsDoor_ForGood()
        {
            yield return Load("11-pressure-plate");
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
            yield return Load("23-deadly-red");
            Assert.IsTrue(_boot.Level.Level.RedKills);
            // Box at (-2.5,-1.2), 0.8 wide: its left face is x = -2.9.
            DebugSeams.ForcePlayerAt(_player, new Vector2(-2.9f - _room.tuning.playerRadius - 0.02f, -1.2f));
            yield return null;
            Assert.IsTrue(_boot.Level.Dead);
            Assert.IsFalse(_player.enabled);
        }

        [UnityTest]
        public IEnumerator RedWalls_Kill_FromTheFirstRedLevel()
        {
            // Gor (18 Dec): red hurts in 21 and 22 too, not only from 23.
            yield return Load("21-red-walls");
            DebugSeams.ForcePlayerAt(_player, new Vector2(3f - _room.tuning.playerRadius - 0.02f, 0f));
            yield return null;
            Assert.IsTrue(_boot.Level.Dead);
        }

        [UnityTest]
        public IEnumerator SoundSource_SendsItsOwnWave_WithoutCountingOne()
        {
            yield return Load("31-dripping-tap");
            var level = _boot.Level;
            Assert.AreEqual(1, level.Level.Sources.Count);
            var waves = Object.FindFirstObjectByType<WaveSystem>();
            float voiceGate = waves.VoiceBlockedUntil;
            // The drip's first beat is 1 s in.
            float until = Time.time + 1.6f;
            while (Time.time < until && level.SourceWaves == 0) yield return null;
            Assert.AreEqual(1, level.SourceWaves);
            Assert.AreEqual(0, level.WavesUsed, "a source's wave is free");
            Assert.AreEqual(voiceGate, waves.VoiceBlockedUntil, "a source's wave must not hold the player's voice");
            Assert.IsTrue(waves.ActiveVisibilityWaves.Exists(w => !w.FromPlayer));
        }

        [UnityTest]
        public IEnumerator ClockDoor_OpensOnItsBeat_AndShutsAgain()
        {
            yield return Load("33-clock-door");
            var door = _boot.Level.Level.Doors[0];
            Assert.IsTrue(door.Timed);
            Assert.IsFalse(_room.IsDoorOpen(0));
            // every 8, open 3, offset 4: open from 4 s to 7 s.
            while (_boot.Level.LevelTime < door.Offset + 0.3f) yield return null;
            Assert.IsTrue(_room.IsDoorOpen(0));
            while (_boot.Level.LevelTime < door.Offset + door.OpenSeconds + 0.3f) yield return null;
            Assert.IsFalse(_room.IsDoorOpen(0));
        }

        [UnityTest]
        public IEnumerator Exit_Twinkles_FromTheStart()
        {
            yield return Load("01-first-echo");
            var exit = _boot.Level.Exit;
            Assert.IsTrue(exit.IsGoal);
            float until = Time.time + 1.5f;
            while (Time.time < until && exit.BeaconPings == 0) yield return null;
            Assert.AreEqual(1, exit.BeaconPings, "the exit gives its first twinkle 1 s in");
            Assert.AreEqual(0f, exit.Brightness, "a twinkle alone doesn't show the exit");
        }

        // Gor, 18 Dec: each twinkle shows a small light beside the player,
        // on the exit's side.
        [UnityTest]
        public IEnumerator ExitTwinkle_ShowsAHintLight_BesideThePlayer_TowardsTheExit()
        {
            yield return Load("01-first-echo");
            var exit = _boot.Level.Exit;
            Assert.AreEqual(0f, exit.HintBrightness);
            float until = Time.time + 1.5f;
            while (Time.time < until && exit.BeaconPings == 0) yield return null;
            yield return new WaitForSeconds(0.2f);
            Assert.Greater(exit.HintBrightness, 0.5f, "the exit is in sight: a bright hint");
            Vector2 player = _player.transform.position;
            Vector2 toExit = (exit.transform.position - _player.transform.position).normalized;
            Vector2 offset = exit.HintPosition - player;
            Assert.AreEqual(FloorMarker.HintDistance, offset.magnitude, 0.02f);
            Assert.Greater(Vector2.Dot(offset.normalized, toExit), 0.99f, "the hint sits on the exit's side");
            yield return new WaitForSeconds(FloorMarker.HintSeconds);
            Assert.AreEqual(0f, exit.HintBrightness, "and fades away");
        }

        // Gor, 19 Dec: the exit sends a visible wave with each twinkle. It
        // is drawn on its own and is visual only: the player's waves and
        // the exit's own light are untouched.
        [UnityTest]
        public IEnumerator ExitTwinkle_SendsAVisibleWave_ThatRevealsNothing()
        {
            yield return Load("01-first-echo");
            var exit = _boot.Level.Exit;
            var waves = _boot.Level.ExitWaves;
            Assert.IsNotNull(waves, "the exit has its wave renderer");
            Assert.IsFalse(waves.Showing);
            float until = Time.time + 1.5f;
            while (Time.time < until && exit.BeaconPings == 0) yield return null;
            yield return null;
            Assert.AreEqual(1, waves.Waves, "one wave per twinkle");
            Assert.IsTrue(waves.Showing, "the ring is out");
            Assert.AreEqual(0, _boot.waveSystem.ActiveVisibilityWaves.Count, "not one of the player's waves");
            Assert.AreEqual(0f, exit.Brightness, "the exit's own wave doesn't light it");
            yield return new WaitForSeconds(_boot.room.tuning.lifeSeconds + 0.2f);
            Assert.IsFalse(waves.Showing, "gone once the ring's life is over");
        }

        // Gor, 19 Dec: the twinkle's sound can be switched off in settings;
        // the twinkle itself (hint light, wave) goes on.
        [UnityTest]
        public IEnumerator ExitTwinkleOff_StillTwinkles_WithHintAndWave()
        {
            bool saved = SoundSettings.ExitTwinkle;
            SoundSettings.ExitTwinkle = false;
            try
            {
                yield return Load("01-first-echo");
                var exit = _boot.Level.Exit;
                float until = Time.time + 1.5f;
                while (Time.time < until && exit.BeaconPings == 0) yield return null;
                yield return new WaitForSeconds(0.2f);
                Assert.AreEqual(1, exit.BeaconPings);
                Assert.Greater(exit.HintBrightness, 0.5f, "the hint light still shows");
                Assert.AreEqual(1, _boot.Level.ExitWaves.Waves, "and the wave still goes out");
            }
            finally
            {
                SoundSettings.ExitTwinkle = saved;
            }
        }

        // Gor, 18 Dec: a source's light shows only when its wave reaches
        // the player. In 31-dripping-tap the drip sits beyond two walls.
        [UnityTest]
        public IEnumerator SourceLight_Shows_OnlyWhenItsWaveReachesThePlayerInSight()
        {
            yield return Load("31-dripping-tap");
            var marker = Object.FindFirstObjectByType<SoundSourceMarker>();
            Assert.IsNotNull(marker);
            float until = Time.time + 3f;
            while (Time.time < until && marker.Plays == 0) yield return null;
            Assert.AreEqual(1, marker.Plays);
            yield return new WaitForSeconds(2.5f); // the sound reaches the spawn ~2 s after the drip
            Assert.AreEqual(0, marker.Flashes, "the drip is out of sight of the spawn: no light");

            // Stand next to it and wait for the next drip (every 3 s).
            var drip = _boot.Level.Level.Sources[0].Position.ToUnity();
            DebugSeams.ForcePlayerAt(_player, drip + new Vector2(-1f, -0.5f));
            until = Time.time + 4f;
            while (Time.time < until && marker.Flashes == 0) yield return null;
            Assert.AreEqual(1, marker.Flashes, "in sight and close: the light flashes");
        }
    }
}
