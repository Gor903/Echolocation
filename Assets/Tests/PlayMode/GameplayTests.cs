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
            Assert.Greater(_room.Samples.Count, 0);
        }

        [UnityTest]
        public IEnumerator SpawnedObjects_HaveNoSpriteRenderer_OnlySurfaceMemoryDrawsThem()
        {
            // The single-style goal: nothing but SurfaceMemory's gradient
            // strip may draw a wall or object. RoomBuilder used to also
            // attach an always-invisible SpriteRenderer per object
            // (RoomBuilder.AddSprite, removed) - lock in that it's gone.
            yield return null;
            Assert.Greater(_room.SpawnedObjects.Count, 0, "vacuity guard: nothing to check if no objects spawned");
            foreach (var go in _room.SpawnedObjects)
            {
                Assert.IsNull(go.GetComponent<SpriteRenderer>(),
                    $"{go.name} must have no SpriteRenderer - SurfaceMemory is the only wall/object visual");
            }
        }

        [UnityTest]
        public IEnumerator VoicePress_FromRoomCentre_RevealsAtLeastOneObjectSample()
        {
            DebugSeams.ForceVoice(_waveSystem, _player.transform.position);
            yield return null;
            DebugSeams.AdvanceClock(3f);
            for (int i = 0; i < 5; i++) yield return null;

            bool anyObjectRevealed = false;
            for (int i = 0; i < _room.Samples.Count; i++)
            {
                var owner = _room.Samples.Owner[i];
                if (owner == null || owner.gameObject.layer != Layers.Objects) continue;
                if (_surfaceMemory.StateOf(i) != MemoryState.Forgotten) { anyObjectRevealed = true; break; }
            }
            Assert.IsTrue(anyObjectRevealed,
                "expected at least one object sample revealed after a voice press from the room centre - objects must reveal through the same SurfaceMemory pipeline as walls");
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
            Assert.Greater(room.Samples.Count, 0); // walls are built regardless of the toggle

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
        public IEnumerator VoicePress_SchedulesWallEcho_ForAtLeastOneObjectEdge()
        {
            // Objects must produce echo audio too, not just walls
            // (EchoScheduler used to only walk room.RoomPolygon) - reflect
            // into the private pending queue, same technique as
            // Wave_VisualLifeDistance_CoversTheSlowestPendingReveal, since
            // asserting on actual audio playback is unreliable without a
            // device (see VoicePress_ProducesAtLeastOneAudioEvent above).
            DebugSeams.ForceVoice(_waveSystem, _player.transform.position);
            yield return null;

            var pendingField = typeof(EchoScheduler).GetField("_pendingWallEcho",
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

            int revealedBefore = _surfaceMemory.RevealedCount;
            Assume.That(revealedBefore, Is.GreaterThan(0));

            DebugSeams.AdvanceClock(_room.tuning.holdSeconds + _room.tuning.fadeSeconds + 0.5f);
            yield return null;

            Assert.AreEqual(0, _surfaceMemory.RevealedCount,
                "every revealed point should have faded to Forgotten by hold+fade seconds later");
        }

        [UnityTest]
        public IEnumerator ReflectedRay_EndsAtItsTruncatedBudget_NotAtFullLifeDistance()
        {
            // Inverted from PrimaryRay_ThatBouncesToTheDrawnCap_StillReachesFullLifeDistance:
            // that test locked in the old "invisible life-extension tail"
            // hack (docs/ECHO-WAVE-LIFECYCLE.md phase 1 explicitly removes
            // it). A once-reflected ray now keeps only bounceKeep of its
            // remaining budget at the moment it bounces - it must end
            // strictly short of the wave's full life distance, at exactly
            // WaveMath.ReflectedEndDistance(hitDistance, life, bounceKeep).
            //
            // Forced near wall CD, close to corner D: verified live that
            // every primary ray from here reflects at least once in this
            // compact room, so a reflected ray is guaranteed to exist.
            DebugSeams.ForcePlayerAt(_player, new Vector2(1.3f, 0.85f));
            yield return null;
            DebugSeams.ForceVoice(_waveSystem, _player.transform.position);
            yield return null;

            float lifeDistance = WaveMath.LifeDistance(_room.tuning.waveSpeed, _room.tuning.lifeSeconds);
            var wave = _waveSystem.ActiveWaves[_waveSystem.ActiveWaves.Count - 1];

            bool foundReflectedRay = false;
            foreach (var path in wave.Paths)
            {
                // A real reflection: origin, first touch, second point (either a further touch or an escape).
                if (path.BaseBounces != 0 || path.Points.Length != 3) continue;
                float hitDistance = path.CumulativeDistance[1];
                float expectedMax = WaveMath.ReflectedEndDistance(hitDistance, lifeDistance, _room.tuning.bounceKeep);

                foundReflectedRay = true;
                Assert.Less(path.EndDistance, lifeDistance - 1e-3f,
                    "a reflected ray must end strictly short of the full life distance - no invisible life-extension tail");
                Assert.LessOrEqual(path.EndDistance, expectedMax + 1e-3f,
                    "a reflected ray's end must never exceed hitDistance + bounceKeep*(life-hitDistance)");
            }
            Assert.IsTrue(foundReflectedRay, "expected at least one real-room primary ray to reflect once for this test to be meaningful");
        }

        [UnityTest]
        public IEnumerator ChangingBounceKeep_MovesAReflectedRaysEndDistance()
        {
            // docs/ECHO-WAVE-LIFECYCLE.md "Заметки": bounceKeep used to be
            // dead - changing it in the tuning asset had no effect, because
            // the reflection budget cut and the drawn alpha attenuation both
            // used a hardcoded 60% instead. Step 2/5 wire it live: the same
            // primary ray (same index, same first touch) must end at a
            // different distance when bounceKeep changes.
            float originalKeep = _room.tuning.bounceKeep;
            try
            {
                DebugSeams.ForcePlayerAt(_player, new Vector2(1.3f, 0.85f));
                yield return null;

                _room.tuning.bounceKeep = 0.6f;
                DebugSeams.ForceVoice(_waveSystem, _player.transform.position);
                yield return null;
                var pathsAtSixty = _waveSystem.ActiveWaves[_waveSystem.ActiveWaves.Count - 1].Paths;

                int reflectedIndex = -1;
                for (int i = 0; i < pathsAtSixty.Length; i++)
                {
                    if (pathsAtSixty[i].BaseBounces == 0 && pathsAtSixty[i].Points.Length == 3)
                    {
                        reflectedIndex = i;
                        break;
                    }
                }
                Assert.GreaterOrEqual(reflectedIndex, 0, "expected at least one reflected primary ray for this test to be meaningful");
                float endAtSixty = pathsAtSixty[reflectedIndex].EndDistance;

                _room.tuning.bounceKeep = 0.2f;
                DebugSeams.ForceVoice(_waveSystem, _player.transform.position);
                yield return null;
                var pathsAtTwenty = _waveSystem.ActiveWaves[_waveSystem.ActiveWaves.Count - 1].Paths;
                float endAtTwenty = pathsAtTwenty[reflectedIndex].EndDistance;

                Assert.AreNotEqual(endAtSixty, endAtTwenty,
                    "the same primary ray must end at a different distance once bounceKeep actually changes its reflected budget");
                Assert.Less(endAtTwenty, endAtSixty,
                    "a smaller bounceKeep must keep less of the reflected budget, ending the ray sooner");
            }
            finally
            {
                _room.tuning.bounceKeep = originalKeep;
            }
        }

        [UnityTest]
        public IEnumerator Reflections_AreNeverSecondOrder()
        {
            // docs/ECHO-WAVE-LIFECYCLE.md phase 1 rule Б: only the first,
            // not-yet-reflected segment may ever reflect. No path in the
            // real room may carry more than one bounce / more than 3 points
            // (origin, first touch, second point).
            DebugSeams.ForceVoice(_waveSystem, _player.transform.position);
            yield return null;

            var wave = _waveSystem.ActiveWaves[_waveSystem.ActiveWaves.Count - 1];
            foreach (var path in wave.Paths)
            {
                Assert.LessOrEqual(path.Points.Length, 3,
                    "no path may have more than one bounce (origin + 2 segment endpoints)");
            }
        }

        [Test]
        public void TuningAsset_ToCore_ClampsMaxDrawnBounces_ToAtMostOne()
        {
            var asset = ScriptableObject.CreateInstance<TuningAsset>();
            asset.maxDrawnBounces = 5;
            var core = asset.ToCore();
            Assert.LessOrEqual(core.MaxDrawnBounces, 1,
                "only two values are meaningful now - a direct echo (0) or a single reflection (1)");
            Object.DestroyImmediate(asset);
        }

        [Test]
        public void TuningAsset_ToCore_ClampsMaxDrawnBounces_NeverBelowZero()
        {
            var asset = ScriptableObject.CreateInstance<TuningAsset>();
            asset.maxDrawnBounces = -3;
            var core = asset.ToCore();
            Assert.GreaterOrEqual(core.MaxDrawnBounces, 0);
            Object.DestroyImmediate(asset);
        }

        [UnityTest]
        public IEnumerator Split_IsLeftAsAHardCutoff_NoFanRaysSeeded()
        {
            // docs/ECHO-WAVE-LIFECYCLE.md phase 1 "corner" section: once the
            // exact corner edge is found by bisection, that's it - no fan of
            // extra rays is seeded into the shadow side, and no ray is ever
            // cast from a corner vertex with a non-zero prefix distance
            // (that "virtual origin partway along the path" shape is now
            // reserved for step 4's mirror-image sources, cast from the
            // player's own mirror position, not from a room vertex).
            DebugSeams.ForceVoice(_waveSystem, _player.transform.position);
            yield return null;

            var wave = _waveSystem.ActiveWaves[_waveSystem.ActiveWaves.Count - 1];
            foreach (var path in wave.Paths)
            {
                Assert.AreEqual(0f, path.CumulativeDistance[0], 1e-4f,
                    "no path may originate partway along its own length (a seeded fan vertex) - every ray starts at distance 0 from its own origin");
            }
        }

        [UnityTest]
        public IEnumerator Wave_VisualLifeDistance_CoversTheSlowestPendingReveal()
        {
            // The wave's visual presence (WaveRenderer) must stay on screen,
            // fading, until the round trip for everything it touched has had
            // time to complete - not hard-cut at the one-way lifeDistance
            // while reveals for surfaces past the room's midpoint are still
            // pending. See docs/CONTRACT.md's reveal formula and the task's
            // measured root cause (lifeDistance/waveSpeed is routinely
            // shorter than (outbound + straightReturn)/waveSpeed).
            DebugSeams.ForceVoice(_waveSystem, _player.transform.position);
            yield return null;

            float lifeDistance = WaveMath.LifeDistance(_room.tuning.waveSpeed, _room.tuning.lifeSeconds);
            var wave = _waveSystem.ActiveWaves[_waveSystem.ActiveWaves.Count - 1];

            Assert.GreaterOrEqual(wave.VisualLifeDistance, lifeDistance - 1e-3f,
                "visual life distance must never be shorter than the physical one-way life distance");

            // Reflect into EchoScheduler's private pending list (same
            // technique as the live diagnostic) to find the real worst-case
            // round-trip distance this press actually scheduled, and confirm
            // VisualLifeDistance covers it.
            var pendingField = typeof(EchoScheduler).GetField("_pending",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var pending = (System.Collections.IList)pendingField.GetValue(_scheduler);
            Assert.Greater(pending.Count, 0, "expected at least one pending reveal after a voice press");

            var pendingType = pendingField.FieldType.GetGenericArguments()[0];
            var sampleIndexField = pendingType.GetField("SampleIndex", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
            var outboundField = pendingType.GetField("Outbound", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);

            float maxRoundTrip = 0f;
            var playerPos = (Vector2)_player.transform.position;
            foreach (var item in pending)
            {
                int sampleIndex = (int)sampleIndexField.GetValue(item);
                float outbound = (float)outboundField.GetValue(item);
                var samplePos = _room.Samples.Positions[sampleIndex];
                float roundTrip = outbound + Vector2.Distance(samplePos, playerPos);
                if (roundTrip > maxRoundTrip) maxRoundTrip = roundTrip;
            }

            Assert.GreaterOrEqual(wave.VisualLifeDistance, maxRoundTrip - 1e-2f,
                "VisualLifeDistance must cover the worst-case round trip (outbound + straight return) among this wave's reduced sample hits");
        }

        [UnityTest]
        public IEnumerator Player_StopsAtWall_AndDoesNotTunnelThrough()
        {
            // Drive the player hard toward the known bottom wall at y=-3.
            DebugSeams.ForcePlayerAt(_player, new Vector2(-1, -2.5f));
            _fakeInput.MoveAxis = Vector2.down;

            for (int i = 0; i < 60; i++)
            {
                yield return new WaitForFixedUpdate();
            }

            Assert.Greater(_player.transform.position.y, -3f,
                "the player must not tunnel past the room's bottom wall");
        }

        [UnityTest]
        public IEnumerator Voice_CannotStartASecondWave_WhileTheFirstIsStillRunning()
        {
            _fakeInput.VoicePressedThisFrame = true;
            yield return null;
            Assert.AreEqual(1, _waveSystem.ActiveWaves.Count);
            float startTime = _waveSystem.ActiveWaves[0].StartTime;

            DebugSeams.AdvanceClock(1f); // mid-wave: well short of visual end + gap
            yield return null;

            Assert.AreEqual(1, _waveSystem.ActiveWaves.Count,
                "a press while the wave is still running must not start a second wave");
            Assert.AreEqual(startTime, _waveSystem.ActiveWaves[0].StartTime);
        }

        [UnityTest]
        public IEnumerator Voice_IsAllowedAgain_AfterTheWaveFadesPlusTheGap()
        {
            _fakeInput.VoicePressedThisFrame = true;
            yield return null;
            var wave = _waveSystem.ActiveWaves[_waveSystem.ActiveWaves.Count - 1];
            float startTime = wave.StartTime;

            float waitSeconds = WaveMath.VisualEndDistance(wave.VisualLifeDistance)
                / _room.tuning.waveSpeed + _room.tuning.voiceCooldown + 0.1f;
            DebugSeams.AdvanceClock(waitSeconds);
            yield return null;

            Assert.AreEqual(1, _waveSystem.ActiveWaves.Count, "the faded wave must be pruned and a new one started");
            Assert.AreNotEqual(startTime, _waveSystem.ActiveWaves[0].StartTime,
                "a press after the wave has fully faded plus the cooldown gap must start a new wave");
        }

        [UnityTest]
        public IEnumerator ExpiredWave_IsPruned_FromActiveWaves()
        {
            _fakeInput.VoicePressedThisFrame = true;
            yield return null;
            var wave = _waveSystem.ActiveWaves[_waveSystem.ActiveWaves.Count - 1];

            float waitSeconds = WaveMath.VisualEndDistance(wave.VisualLifeDistance)
                / _room.tuning.waveSpeed + 0.1f;
            DebugSeams.AdvanceClock(waitSeconds);
            yield return null; // let WaveSystem.Update() prune it

            Assert.AreEqual(0, _waveSystem.ActiveWaves.Count);
        }

        [UnityTest]
        public IEnumerator Wave_IsNeverEvictedWhileStillVisible()
        {
            Assert.AreEqual(1, _room.tuning.maxConcurrentWaves,
                "findings.txt rule 6 requires one wave at a time");

            DebugSeams.ForceVoice(_waveSystem, _player.transform.position);
            yield return null;
            Assert.AreEqual(1, _waveSystem.ActiveWaves.Count);

            DebugSeams.AdvanceClock(0.5f);
            yield return null;

            Assert.LessOrEqual(_waveSystem.ActiveWaves.Count, 1);
        }

        [UnityTest]
        public IEnumerator ConcaveCorner_ProducesBothConstructiveAndDestructiveSamples()
        {
            // Real notch coordinates found by scanning the live room:
            // standing near room corner A(-3,-3) (an ordinary, acoustically
            // concave 90-degree room corner per Interference.IsConcaveVertex
            // - see docs/ECHO-WAVE-LIFECYCLE.md phase 1 "the reverse case")
            // produces both gain > 1 (constructive) and gain < 1
            // (destructive) samples on the two walls meeting there.
            DebugSeams.ForcePlayerAt(_player, new Vector2(-2.5f, -1.5f));
            yield return null;

            WaveSystem.SampleHit[] captured = null;
            void Capture(Vector2 origin, WaveSystem.SampleHit[] hits) => captured = hits;
            _waveSystem.OnVoiceEmitted += Capture;
            try
            {
                DebugSeams.ForceVoice(_waveSystem, _player.transform.position);
                yield return null;
            }
            finally
            {
                _waveSystem.OnVoiceEmitted -= Capture;
            }

            Assert.IsNotNull(captured);
            Assert.IsTrue(System.Array.Exists(captured, h => h.InterferenceGain > 1.01f),
                "expected at least one clearly constructive (gain > 1) sample near the concave corner");
            Assert.IsTrue(System.Array.Exists(captured, h => h.InterferenceGain < 0.99f),
                "expected at least one clearly destructive (gain < 1) sample near the concave corner");
        }

        [UnityTest]
        public IEnumerator VoicePress_WallEchoAudio_CarriesNonTrivialInterferenceGain()
        {
            // Audio must stay coupled to interference the same way the
            // visual reveal is (SurfaceMemory.cs's own comment: interference
            // strength is "what makes the constructive/destructive fringes
            // visible, not just audible") - the per-edge wall/object
            // echo-audio candidate derives its gain from the nearest actual
            // sample this wave touched (same scenario/position as
            // ConcaveCorner_ProducesBothConstructiveAndDestructiveSamples,
            // which already proves this position produces samples with
            // gain far from 1.0 on both sides), not a hardcoded 1f.
            DebugSeams.ForcePlayerAt(_player, new Vector2(-2.5f, -1.5f));
            yield return null;
            DebugSeams.ForceVoice(_waveSystem, _player.transform.position);
            yield return null;

            var pendingField = typeof(EchoScheduler).GetField("_pendingWallEcho",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var pending = (System.Collections.IList)pendingField.GetValue(_scheduler);
            Assert.Greater(pending.Count, 0, "vacuity guard: expected some wall/object echo-audio candidates near the concave corner");

            var pendingType = pendingField.FieldType.GetGenericArguments()[0];
            var gainField = pendingType.GetField("InterferenceGain", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
            Assert.IsNotNull(gainField, "PendingWallEcho must carry an InterferenceGain field");

            bool anyNonTrivialGain = false;
            foreach (var item in pending)
            {
                float gain = (float)gainField.GetValue(item);
                if (gain < 0.99f || gain > 1.01f) { anyNonTrivialGain = true; break; }
            }
            Assert.IsTrue(anyNonTrivialGain,
                "expected at least one wall/object echo-audio candidate near the concave corner to carry a non-trivial (not ~1.0) interference gain");
        }
    }
}
