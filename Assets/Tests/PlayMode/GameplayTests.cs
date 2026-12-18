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
        private SurfaceMemoryGpu _gpu;
        private RoomBuilder _room;
        private EchoScheduler _scheduler;
        private FakeInputSource _fakeInput;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            // These tests were written against the hotel corridor, now the
            // 05-hotel world file; play it whatever level is saved.
            LevelSession.ForcedLevelId = "22-hotel";
            SceneManager.LoadScene("Gameplay");
            yield return null;
            yield return null; // let Awake/Start finish wiring the scene

            _player = Object.FindFirstObjectByType<PlayerController>();
            _waveSystem = Object.FindFirstObjectByType<WaveSystem>();
            _gpu = Object.FindFirstObjectByType<SurfaceMemoryGpu>();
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
            LevelSession.ForcedLevelId = null;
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
        public IEnumerator WaveAndRevealRenderers_HaveAnAssetBackedMaterial()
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
            var waveRendererGpu = Object.FindFirstObjectByType<WaveRendererGpu>();
            Assert.IsNotNull(waveRendererGpu, "WaveRendererGpu must be in the Gameplay scene");
            Assert.IsTrue(waveRendererGpu.enabled, "WaveRendererGpu draws the wave and must be enabled");
            Assert.IsNotNull(waveRendererGpu.material, "WaveRendererGpu.material is not assigned");
            Assert.IsTrue(waveRendererGpu.material.shader.isSupported, "WaveRing must be supported on this platform");
#if UNITY_EDITOR
            Assert.IsTrue(UnityEditor.AssetDatabase.Contains(waveRendererGpu.material),
                "material must be a saved asset, not a Material constructed at runtime");
#endif

            // Stage 2 (D8): SurfaceMemoryGpu's two materials (same shader,
            // live ring vs trail) must be just as asset-backed, and the
            // shader itself must actually be supported on this platform -
            // the belt-and-braces half of the shader-stripping risk the
            // committed .mat assets alone cannot verify.
            var surfaceMemoryGpu = Object.FindFirstObjectByType<SurfaceMemoryGpu>();
            Assert.IsNotNull(surfaceMemoryGpu, "SurfaceMemoryGpu must be wired into the Gameplay scene (D1)");
            Assert.IsNotNull(surfaceMemoryGpu.revealMaterial, "SurfaceMemoryGpu.revealMaterial was not assigned by SceneBuilder");
            Assert.IsNotNull(surfaceMemoryGpu.trailMaterial, "SurfaceMemoryGpu.trailMaterial was not assigned by SceneBuilder");
            Assert.IsNotNull(surfaceMemoryGpu.revealMaterial.shader);
            Assert.IsNotNull(surfaceMemoryGpu.trailMaterial.shader);
            Assert.IsTrue(surfaceMemoryGpu.revealMaterial.shader.isSupported, "SurfaceReveal must be supported on this platform");
            Assert.IsTrue(surfaceMemoryGpu.trailMaterial.shader.isSupported, "SurfaceReveal must be supported on this platform");
#if UNITY_EDITOR
            Assert.IsTrue(UnityEditor.AssetDatabase.Contains(surfaceMemoryGpu.revealMaterial),
                "revealMaterial must be a saved asset, not Shader.Find at runtime");
            Assert.IsTrue(UnityEditor.AssetDatabase.Contains(surfaceMemoryGpu.trailMaterial),
                "trailMaterial must be a saved asset, not Shader.Find at runtime");
#endif
        }

        [UnityTest]
        public IEnumerator AudioListener_SharesThePlane_WithEveryEchoSource()
        {
            // Regression test for a real silent-echo bug: the listener used
            // to inherit the camera rig's -10 Z offset (CameraRig tracks the
            // player at Z=-10 for orthographic rendering), while every echo
            // source sits at Z=0 (the room's own plane). With spatialBlend=1
            // and maxDistance=10 (EchoAudio.Awake), any source is then at
            // least 10 units away in true 3D regardless of its real in-room
            // distance - at or past maxDistance, Linear rolloff floors that
            // to 0 volume, so every echo played but was inaudible. The
            // player's own voice click (spatialBlend=0, unaffected by
            // listener position) stayed audible throughout, which is what
            // made this easy to miss.
            yield return null;
            var listener = Object.FindFirstObjectByType<AudioListener>();
            Assert.IsNotNull(listener, "no AudioListener found in the Gameplay scene");
            Assert.AreEqual(0f, listener.transform.position.z, 0.001f,
                "AudioListener must sit on the room's own Z=0 plane, matching every echo source's position");
        }

        [UnityTest]
        public IEnumerator Room_SpawnsObjects_PerContractSection2()
        {
            // Gameplay now spawns objects by default (CONTRACT.md §2:
            // 5-8 per run) - the walls-only build RevealGatingTests.cs needs
            // is its own dedicated scene (RevealGatingTest.unity) instead of
            // a toggle on this one.
            yield return null;
            Debug.Log($"Room_SpawnsObjects_PerContractSection2: SpawnedObjects.Count={_room.SpawnedObjects.Count}");
            Assert.GreaterOrEqual(_room.SpawnedObjects.Count, 1);
            Assert.LessOrEqual(_room.SpawnedObjects.Count, _room.tuning.objectCountMax);
            Assert.Greater(_room.Segments.All.Count, 0);
        }

        [UnityTest]
        public IEnumerator SpawnedObjects_HaveNoSpriteRenderer_OnlySurfaceMemoryDrawsThem()
        {
            // The single-style goal: nothing but SurfaceMemoryGpu's gradient
            // strip may draw a wall or object. RoomBuilder used to also
            // attach an always-invisible SpriteRenderer per object
            // (RoomBuilder.AddSprite, removed) - lock in that it's gone.
            yield return null;
            Assert.Greater(_room.SpawnedObjects.Count, 0, "vacuity guard: nothing to check if no objects spawned");
            foreach (var go in _room.SpawnedObjects)
            {
                Assert.IsNull(go.GetComponent<SpriteRenderer>(),
                    $"{go.name} must have no SpriteRenderer - SurfaceMemoryGpu is the only wall/object visual");
            }
        }

        [UnityTest]
        public IEnumerator VoicePress_FromRoomCentre_RevealsAtLeastOneObjectSample()
        {
            // Force the player into room 0's own centre (same point
            // ReflectedRay_EndsAtItsTruncatedBudget_NotAtFullLifeDistance
            // and ChangingBounceKeep_MovesAReflectedRaysEndDistance already
            // use) rather than relying on wherever default spawn + seed=1
            // happen to place the nearest object. Before the door-zone
            // footprint fix (RoomBuilder.IsInsideAnyDoorZone), this test
            // only passed because seed=1 illegally dropped a pillar in the
            // corridor doorway close to spawn; with that bug fixed, every
            // legitimately-placed seed=1 object sits well outside the one-
            // way lifeDistance (waveSpeed*lifeSeconds=2) of default spawn -
            // confirmed by dumping seed=1's real object positions, whose
            // nearest (the shelf at (-0.61,-2.71)) is ~0.8 units from this
            // room-0 centre, comfortably within reveal range regardless of
            // seed/RNG side effects.
            DebugSeams.ForcePlayerAt(_player, new Vector2(0f, -3.25f));
            yield return null;
            DebugSeams.ForceVoice(_waveSystem, _player.transform.position);
            yield return null;
            DebugSeams.AdvanceClock(3f);
            for (int i = 0; i < 5; i++) yield return null;

            Assert.IsTrue(RevealProbe.AnyObjectLit(_gpu, _room),
                "expected at least one object point revealed after a voice press from the room centre - objects must reveal through the same SurfaceMemoryGpu pipeline as walls");
        }

        [UnityTest]
        public IEnumerator RoomBuilder_SpawnObjectsTrue_StillSpawnsObjects_BetweenMinAndMax()
        {
            // The contract's object-placement feature (CONTRACT.md §2:
            // 5-8 per run) must still work when the toggle is on - it is not
            // deleted, only made conditional. Built on a separate RoomBuilder
            // so it doesn't depend on (or conflict with) the loaded scene's
            // own Room, which has the toggle off.
            var go = new GameObject("ToggleTestRoom_On", typeof(RoomBuilder));
            var room = go.GetComponent<RoomBuilder>();
            room.tuning = _room.tuning;
            room.seed = 7;
            room.spawnObjects = true;
            room.Build();
            yield return null;

            int count = room.SpawnedObjects.Count;
            Assert.GreaterOrEqual(count, 1);
            Assert.LessOrEqual(count, room.tuning.objectCountMax);

            Object.Destroy(go);
        }

        [UnityTest]
        public IEnumerator RoomBuilder_SpawnObjectsFalse_SpawnsNoObjects_ButWallsStillExist()
        {
            var go = new GameObject("ToggleTestRoom_Off", typeof(RoomBuilder));
            var room = go.GetComponent<RoomBuilder>();
            room.tuning = _room.tuning;
            room.seed = 7;
            room.spawnObjects = false;
            room.Build();
            yield return null;

            Assert.AreEqual(0, room.SpawnedObjects.Count);
            Assert.Greater(room.Segments.All.Count, 0); // walls are built regardless of the toggle

            Object.Destroy(go);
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
        public IEnumerator Player_IsDrawnAsPulsingStar_WithTailOfLight_AndNoBodySprite()
        {
            var star = _player.GetComponent<PlayerStar>();
            Assert.IsNotNull(star, "player must be drawn by PlayerStar");
            Assert.IsNull(_player.GetComponent<SpriteRenderer>(),
                "the old head-and-shoulders sprite must be gone from the player root");
            var trail = _player.GetComponent<TrailRenderer>();
            Assert.IsNotNull(trail, "moving must leave a tail of light");
            Assert.IsTrue(trail.emitting);
            Assert.IsNotNull(trail.sharedMaterial, "trail needs a material or it renders magenta");

            var glow = _player.transform.Find("Glow");
            Assert.IsNotNull(glow);
            float a = glow.localScale.x;
            // Sample across more than one pulse period; the halo must change size.
            float min = a, max = a;
            for (int i = 0; i < 30; i++)
            {
                yield return new WaitForSeconds(0.1f);
                float s = glow.localScale.x;
                if (s < min) min = s;
                if (s > max) max = s;
            }
            Assert.Greater(max - min, 0.05f, "the star must visibly pulse");
        }

        [UnityTest]
        public IEnumerator Voice_RespectsCooldown_SecondPressWithinHalfSecondCreatesNoSecondWave()
        {
            _fakeInput.VoicePressedThisFrame = true;
            yield return null;
            int afterFirst = _waveSystem.ActiveVisibilityWaves.Count;
            Assert.AreEqual(1, afterFirst);

            _fakeInput.VoicePressedThisFrame = true; // still within the 0.5s cooldown (clock is manual, frozen)
            yield return null;
            Assert.AreEqual(afterFirst, _waveSystem.ActiveVisibilityWaves.Count);
        }

        [UnityTest]
        public IEnumerator VoicePress_ProducesAtLeastOneVisualReveal()
        {
            DebugSeams.ForceVoice(_waveSystem, _player.transform.position);
            yield return null;

            // Nearest wall sample is a few metres away; give the echo time to return.
            DebugSeams.AdvanceClock(3f);
            for (int i = 0; i < 5; i++) yield return null; // let EchoScheduler.Update drain due reveals

            Assert.Greater(RevealProbe.CountLit(_gpu, _room), 0,
                "expected at least one point revealed after a voice press and enough time for its echo to return");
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
        public IEnumerator EchoAudio_Pool_HasNoAudioLowPassFilter_AndSixteenVoices()
        {
            // Stage 4: a per-voice AudioLowPassFilter is replaced by
            // tuning.clipVariantCount pre-filtered clip variants selected at
            // trigger time (EchoAudioMath.ClipVariant) - cheaper than a live
            // DSP filter per echo, and the voice pool itself shrinks from 24
            // to 16 (the one audible change of this stage).
            yield return null;
            var echoAudio = Object.FindFirstObjectByType<EchoAudio>();
            Assert.IsNotNull(echoAudio);
            Assert.AreEqual(16, _room.tuning.audioVoiceCap);

            var voices = echoAudio.GetComponentsInChildren<AudioSource>(true);
            // +1 for the OwnVoice source, which never carried a low-pass filter either.
            Assert.AreEqual(17, voices.Length, "expected 16 pooled echo voices plus the own-voice source");
            foreach (var src in voices)
            {
                Assert.IsNull(src.GetComponent<AudioLowPassFilter>(),
                    $"{src.name} must have no AudioLowPassFilter - Stage 4 replaced it with baked clip variants");
            }
        }

        [UnityTest]
        public IEnumerator VoicePress_SchedulesWallEcho_ForAtLeastOneObjectEdge()
        {
            // Objects must produce echo audio too, not just walls
            // (EchoScheduler used to only walk room.RoomPolygon) - reflect
            // into the private audio queue, same technique as
            // Wave_VisualLifeDistance_CoversTheSlowestPendingReveal, since
            // asserting on actual audio playback is unreliable without a
            // device (see VoicePress_ProducesAtLeastOneAudioEvent above).
            // Pressed from room 0's centre, where the nearest object sits
            // ~0.8 m away (see VoicePress_FromRoomCentre_RevealsAtLeastOneObjectSample):
            // only visible intervals within echo reach get an audio candidate.
            DebugSeams.ForcePlayerAt(_player, new Vector2(0f, -3.25f));
            yield return null;
            DebugSeams.ForceVoice(_waveSystem, _player.transform.position);
            yield return null;

            var pendingField = typeof(EchoScheduler).GetField("_audioEvents",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var pending = (System.Collections.IList)pendingField.GetValue(_scheduler);
            Assert.Greater(pending.Count, 0, "vacuity guard: a voice press from the room centre must schedule some wall/object echo");

            var pendingType = pendingField.FieldType.GetGenericArguments()[0];
            var materialIdField = pendingType.GetField("MaterialId", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);

            bool anyObjectMaterial = false;
            foreach (var item in pending)
            {
                if ((int)materialIdField.GetValue(item) != 0) { anyObjectMaterial = true; break; } // 0 = wall (BuildWalls' fixed materialId)
            }
            Assert.IsTrue(anyObjectMaterial,
                "expected at least one scheduled echo-audio candidate from an object edge, not only walls");
        }

        [UnityTest]
        public IEnumerator RevealedPoint_IsForgotten_AfterHoldPlusFade()
        {
            DebugSeams.ForceVoice(_waveSystem, _player.transform.position);
            yield return null;
            DebugSeams.AdvanceClock(3f);
            for (int i = 0; i < 5; i++) yield return null;

            int revealedBefore = RevealProbe.CountLit(_gpu, _room);
            Assume.That(revealedBefore, Is.GreaterThan(0));

            DebugSeams.AdvanceClock(_room.tuning.holdSeconds + _room.tuning.fadeSeconds + 0.5f);
            yield return null;

            Assert.AreEqual(0, RevealProbe.CountLit(_gpu, _room),
                "every revealed point should have faded to Forgotten by hold+fade seconds later");
        }

        [UnityTest]
        public IEnumerator Player_StopsAtWall_AndDoesNotTunnelThrough()
        {
            // Drive the player hard toward the corridor's own bottom wall
            // (y=-CorridorHalfWidth=-1.25) - x=-2 sits inside the corridor,
            // left of room 0's doorway (x in [-0.8,0.8]), so this never
            // drifts into a door opening.
            DebugSeams.ForcePlayerAt(_player, new Vector2(-2f, -0.75f));
            _fakeInput.MoveAxis = Vector2.down;

            for (int i = 0; i < 60; i++)
            {
                yield return new WaitForFixedUpdate();
            }

            Assert.Greater(_player.transform.position.y, -1.25f,
                "the player must not tunnel past the corridor's bottom wall");
        }

        [UnityTest]
        public IEnumerator Voice_CannotStartASecondWave_WhileTheFirstIsStillRunning()
        {
            _fakeInput.VoicePressedThisFrame = true;
            yield return null;
            Assert.AreEqual(1, _waveSystem.ActiveVisibilityWaves.Count);
            float startTime = _waveSystem.ActiveVisibilityWaves[0].StartTime;

            DebugSeams.AdvanceClock(1f); // mid-wave: well short of visual end + gap
            yield return null;

            Assert.AreEqual(1, _waveSystem.ActiveVisibilityWaves.Count,
                "a press while the wave is still running must not start a second wave");
            Assert.AreEqual(startTime, _waveSystem.ActiveVisibilityWaves[0].StartTime);
        }

        [UnityTest]
        public IEnumerator Voice_IsAllowedAgain_AfterTheWaveFadesPlusTheGap()
        {
            _fakeInput.VoicePressedThisFrame = true;
            yield return null;
            var wave = _waveSystem.ActiveVisibilityWaves[_waveSystem.ActiveVisibilityWaves.Count - 1];
            float startTime = wave.StartTime;

            float waitSeconds = _room.tuning.lifeSeconds + _room.tuning.voiceCooldown + 0.1f;
            DebugSeams.AdvanceClock(waitSeconds);
            yield return null;

            Assert.AreEqual(1, _waveSystem.ActiveVisibilityWaves.Count, "the faded wave must be pruned and a new one started");
            Assert.AreNotEqual(startTime, _waveSystem.ActiveVisibilityWaves[0].StartTime,
                "a press after the wave has fully faded plus the cooldown gap must start a new wave");
        }

        [UnityTest]
        public IEnumerator Voice_StaysBlocked_DuringTheGapAfterTheWaveEnds()
        {
            // findings.txt rule 6: a gap between waves. The gate used to
            // lapse the moment the old wave was pruned, so the gap never
            // applied; it must hold until life + voiceCooldown.
            Assume.That(_room.tuning.voiceCooldown, Is.GreaterThan(0.2f));
            _fakeInput.VoicePressedThisFrame = true;
            yield return null;
            _fakeInput.VoicePressedThisFrame = false;
            float startTime = _waveSystem.ActiveVisibilityWaves[0].StartTime;

            DebugSeams.AdvanceClock(_room.tuning.lifeSeconds + 0.1f);
            yield return null; // the wave is pruned here
            Assert.AreEqual(0, _waveSystem.ActiveVisibilityWaves.Count, "vacuity guard: the first wave is over");

            _fakeInput.VoicePressedThisFrame = true; // inside the gap
            yield return null;
            Assert.AreEqual(0, _waveSystem.ActiveVisibilityWaves.Count, "a press inside the gap must not start a wave");
            _fakeInput.VoicePressedThisFrame = false;
            Assert.Greater(_waveSystem.VoiceBlockedUntil, startTime + _room.tuning.lifeSeconds);
        }

        [UnityTest]
        public IEnumerator CombinedInput_TakesPressesAndMovesFromEitherSource()
        {
            var touch = new FakeInputSource();
            var keys = new FakeInputSource { VoicePressedThisFrame = true, MoveAxis = new Vector2(1f, 0f) };
            touch.MoveAxis = new Vector2(0f, 1f);
            var both = new CombinedInputSource(touch, keys);
            Assert.IsTrue(both.VoicePressedThisFrame);
            Assert.IsFalse(both.PausePressedThisFrame);
            Assert.AreEqual(1f, both.MoveAxis.magnitude, 1e-4f, "summed moves are clamped to length 1");
            touch.PausePressedThisFrame = true;
            Assert.IsTrue(both.PausePressedThisFrame);
            yield return null;
        }

        [UnityTest]
        public IEnumerator GameplayScene_PlayerInput_IsTouchPlusKeyboard()
        {
            // SetUp swapped in a fake; reload to see what GameBootstrap wires.
            SceneManager.LoadScene("Gameplay");
            yield return null;
            yield return null;
            var player = Object.FindFirstObjectByType<PlayerController>();
            Assert.IsInstanceOf<CombinedInputSource>(player.InputSource,
                "touch controls and keyboard/gamepad/Back must both drive the player");
        }

        [UnityTest]
        public IEnumerator ExpiredWave_IsPruned_FromActiveVisibilityWaves()
        {
            _fakeInput.VoicePressedThisFrame = true;
            yield return null;
            // FakeInputSource is a plain holder - nothing clears it, despite
            // the "ThisFrame" name. Leaving it set means PlayerController
            // emits a fresh wave the moment the cooldown lapses below, so the
            // count never reaches zero and the test passes or fails purely on
            // whether PlayerController.Update runs before WaveSystem.Update.
            _fakeInput.VoicePressedThisFrame = false;

            var wave = _waveSystem.ActiveVisibilityWaves[_waveSystem.ActiveVisibilityWaves.Count - 1];

            float waitSeconds = _room.tuning.lifeSeconds + 0.1f;
            DebugSeams.AdvanceClock(waitSeconds);
            yield return null; // let WaveSystem.Update() prune it

            Assert.AreEqual(0, _waveSystem.ActiveVisibilityWaves.Count);
        }

        [UnityTest]
        public IEnumerator RoomBuilder_HotelLayout_ExposesSixFeatureEdges_MatchingTheLayout()
        {
            // The hotel is now a world file (05-hotel.json) loaded by
            // GameBootstrap - this is the end-to-end check that the file
            // builds the same walls the old hard-coded layout did.
            yield return null;
            Assert.IsNotNull(_room.Level, "Gameplay must build the room from a world file");
            Assert.AreEqual("22-hotel", _room.Level.Id);

            var layout = HotelLayout.Default;
            Assert.AreEqual(6, layout.FeatureEdge.Length);
            Assert.AreEqual(6, new System.Collections.Generic.HashSet<int>(layout.FeatureEdge).Count,
                "feature edges must be distinct");

            float[] expected = { 1.0f, 0.8f, 0.6f, 0.4f, 0.2f, 0.0f };
            for (int i = 0; i < 6; i++)
            {
                int edge = layout.FeatureEdge[i];
                Assert.AreEqual(expected[i], _room.WallEdgeReflectivity[edge], 1e-5f,
                    $"room {i}'s feature edge reflectivity, read off the live scene's RoomBuilder");
            }
        }

        [UnityTest]
        public IEnumerator Player_CanWalkThroughADoorway_IntoARoom()
        {
            // Clear this run's randomly-placed furniture first: this test's
            // intent is purely "is the doorway itself wide enough to walk
            // through", and seed=1 happens to drop a pillar in the corridor
            // en route to room 0's door (0.18, -1.12) - an unrelated, flaky
            // confound for a test about door geometry, not furniture layout
            // (that is RoomBuilder_SpawnObjectsTrue_StillSpawnsObjects_BetweenMinAndMax's job).
            foreach (var go in _room.SpawnedObjects) Object.Destroy(go);
            yield return null;

            // Room 0's doorway (cx=0, DoorWidth=1.6) sits directly ahead of
            // HotelLayout.Default.PlayerSpawn. Walk right into the doorway,
            // then down through the throat and into the room itself.
            DebugSeams.ForcePlayerAt(_player, HotelLayout.Default.PlayerSpawn.ToUnity());
            yield return null;

            _fakeInput.MoveAxis = new Vector2(1f, 0f);
            for (int i = 0; i < 40; i++) yield return new WaitForFixedUpdate();

            _fakeInput.MoveAxis = new Vector2(0f, -1f);
            for (int i = 0; i < 80; i++) yield return new WaitForFixedUpdate();

            var pos = _player.transform.position;
            Assert.Less(pos.y, -1.75f,
                "expected the player to walk down through room 0's doorway, past the throat (y=-1.75), into the room itself");
            Assert.Greater(pos.x, -2.5f);
            Assert.Less(pos.x, 2.5f);
        }

        [UnityTest]
        public IEnumerator ZeroReflectivityWall_NeverReveals_FromInsideItsOwnRoom()
        {
            // Top room index 2 (cx=13.75) carries HotelLayout.Default's 0%
            // feature wall - see HotelLayout.Build's room/top reflectivity
            // assignment order. Runs against the live Gameplay.unity scene
            // (not an isolated in-test room) to prove the end-to-end wiring:
            // the far wall must never reveal, while this same room's own
            // (reflectivity 1.0) side wall still does - proving the far
            // wall's silence is about its reflectivity, not unreachability.
            DebugSeams.ForcePlayerAt(_player, new Vector2(13.75f, 3.25f));
            yield return null;
            DebugSeams.ForceVoice(_waveSystem, _player.transform.position);
            yield return null;
            DebugSeams.AdvanceClock(6f);
            for (int i = 0; i < 60; i++) yield return null;

            var zeroWallProbes = RevealProbe.PointsOn(new Vector2(11.75f, 4.75f), new Vector2(15.75f, 4.75f));
            Assert.Greater(zeroWallProbes.Count, 0, "vacuity guard: expected probe points on the zero-reflectivity far wall");
            foreach (var p in zeroWallProbes)
            {
                Assert.AreEqual(MemoryState.Forgotten, _gpu.StateAt(p),
                    $"the live scene's 0%-reflective far wall must never reveal (point {p})");
            }

            var sideWallProbes = RevealProbe.PointsOn(new Vector2(11.75f, 1.75f), new Vector2(11.75f, 4.75f));
            Assert.Greater(sideWallProbes.Count, 0, "vacuity guard: expected probe points on the room's own (full-reflectivity) side wall");
            bool anySideRevealed = false;
            foreach (var p in sideWallProbes)
            {
                if (_gpu.StateAt(p) != MemoryState.Forgotten) { anySideRevealed = true; break; }
            }
            Assert.IsTrue(anySideRevealed,
                "the room's own side wall (reflectivity 1.0) must still reveal - proves the far wall's silence is about reflectivity, not room reachability");
        }
    }
}
