using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using EchoLocation.Core;

namespace EchoLocation.Game
{
    // Runs one level from a world file: the exit marker, the wave counter,
    // the level title at the start, and the level-complete screen with
    // stars when the player walks onto the exit. All UI is built at
    // runtime (cloning the pause menu's buttons for their look), so the
    // Gameplay scene needs no edits.
    public class LevelRunner : MonoBehaviour
    {
        private const float TitleSeconds = 4f;
        private const float TitleFadeSeconds = 1f;

        private LevelData _level;
        private PlayerController _player;
        private PauseOverlay _pause;
        private FloorMarker _exit;
        private RoomBuilder _room;
        private TuningAsset _tuning;
        private readonly System.Collections.Generic.List<FloorMarker> _keyMarkers = new System.Collections.Generic.List<FloorMarker>();
        private readonly System.Collections.Generic.List<FloorMarker> _plateMarkers = new System.Collections.Generic.List<FloorMarker>();
        private readonly System.Collections.Generic.HashSet<string> _keysHeld = new System.Collections.Generic.HashSet<string>();
        private bool[] _keyTaken;
        // Per plate: pressed for good (latching plate), and when a timed
        // plate's doors close again (+inf while it is held down).
        private bool[] _plateLatched;
        private float[] _plateOpenUntil;
        private AudioSource _sfx;
        private Text _keyCounter;
        private Image _deathFlash;
        private float _diedAt = -1f;
        private bool _gameOverShown;
        // The red flash plays this long before the game-over screen shows.
        private const float DeathFlashSeconds = 0.5f;
        // Without menu buttons to copy (tests), restart on our own after this.
        private const float DeathRestartSeconds = 1.6f;
        // Player centre within this of a red edge = touching it (the
        // collider stops the player about one frame's step from a wall).
        private const float TouchMargin = 0.06f;
        // ...and within this of a door, holding its key, opens it.
        private const float DoorReach = 0.15f;
        private RectTransform _uiRoot;
        private WaveSystem _waves;
        // Seconds into the level (stops while paused or dead): sources and
        // timed doors keep their beat from this.
        private float _levelTime;
        private readonly System.Collections.Generic.List<SoundSourceMarker> _sourceMarkers = new System.Collections.Generic.List<SoundSourceMarker>();
        private int[] _sourceCounts;
        // Per door: its bell (timed doors only), and the last tick played.
        private SoundSourceMarker[] _doorBells;
        private int[] _doorTicks;

        private Text _waveCounter;
        private Text _hudLevel;
        private Text _title;
        private Text _hint;
        private float _startedAt;

        public int WavesUsed { get; private set; }
        public bool Completed { get; private set; }
        public bool Dead => _diedAt >= 0f;
        public int KeysHeld => _keysHeld.Count;
        public LevelData Level => _level;
        public FloorMarker Exit => _exit;
        public ExitWaves ExitWaves { get; private set; }
        public float LevelTime => _levelTime;
        public int SourceWaves { get; private set; }

        public void Init(LevelData level, RoomBuilder room, PlayerController player, PauseOverlay pause, TuningAsset tuning, WaveSystem waves = null)
        {
            _level = level;
            _player = player;
            _pause = pause;
            _room = room;
            _tuning = tuning;
            _waves = waves;
            var listener = player != null ? player.transform : null;
            _exit = FloorMarker.CreateGoal(room.transform, level.Exit.Center, level.Exit.Size, tuning, room, listener);
            // A faint warm ring from the exit with each twinkle (drawn with
            // the player's wave material; none in scenes without one).
            var boot = GetComponent<GameBootstrap>();
            ExitWaves = ExitWaves.Attach(_exit, tuning, boot != null ? boot.waveRendererGpu : null);
            for (int i = 0; i < level.Sources.Count; i++)
                _sourceMarkers.Add(SoundSourceMarker.Create($"Source_{i + 1}_{level.Sources[i].Sound}", room.transform,
                    level.Sources[i].Position, level.Sources[i].Sound, room, tuning, listener));
            _sourceCounts = new int[level.Sources.Count];
            _doorBells = new SoundSourceMarker[level.Doors.Count];
            _doorTicks = new int[level.Doors.Count];
            for (int d = 0; d < level.Doors.Count; d++)
            {
                if (!level.Doors[d].Timed) continue;
                _doorBells[d] = SoundSourceMarker.Create($"DoorBell_{d + 1}", room.transform, Centroid(level.Doors[d].Points),
                    SourceSound.Bell, room, tuning, listener);
                _doorTicks[d] = -1;
            }
            for (int i = 0; i < level.Keys.Count; i++)
                _keyMarkers.Add(FloorMarker.Create($"Key_{level.Keys[i].Id}", room.transform, level.Keys[i].Position, 0.4f,
                    EchoAudio.DoorColor, diamond: true, chimePitch: 1.25f, tuning, room));
            for (int i = 0; i < level.Plates.Count; i++)
                _plateMarkers.Add(FloorMarker.Create($"Plate_{level.Plates[i].Id}", room.transform, level.Plates[i].Center, level.Plates[i].Size,
                    FloorMarker.PlateColour, diamond: false, chimePitch: 0.75f, tuning, room));
            _keyTaken = new bool[level.Keys.Count];
            _plateLatched = new bool[level.Plates.Count];
            _plateOpenUntil = new float[level.Plates.Count];
            for (int i = 0; i < _plateOpenUntil.Length; i++) _plateOpenUntil[i] = float.NegativeInfinity;
            _sfx = gameObject.AddComponent<AudioSource>();
            _sfx.playOnAwake = false;
            _sfx.spatialBlend = 0f;
            _startedAt = Time.unscaledTime;

            _uiRoot = pause != null && pause.panel != null ? pause.panel.transform.parent as RectTransform : null;
            if (_uiRoot == null) return; // no UI in this scene (tests)

            // HUD: level top-left, keys under it, waves top-centre. The big
            // title and the hint show at the start and fade out.
            int number = LevelSession.ForcedLevelId == null ? LevelSession.CurrentIndex + 1 : 0;
            _hudLevel = SonarStyle.MakeText(_uiRoot, "HudLevel", new Vector2(0f, 1f), new Vector2(50f, -50f), new Vector2(1000f, 50f), TextAnchor.MiddleLeft);
            SonarStyle.Label(_hudLevel, SonarStyle.LabelFontSize, SonarStyle.Ink);
            _hudLevel.text = SonarStyle.Caps(number > 0 ? Strings.Format(StringKey.HudLevel, number, level.Name) : level.Name);
            PerfReadout.Attach(_hudLevel, _uiRoot);
            _waveCounter = SonarStyle.MakeText(_uiRoot, "WaveCounter", new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(500f, 50f));
            SonarStyle.Label(_waveCounter, SonarStyle.LabelFontSize, SonarStyle.Echo);
            _title = SonarStyle.MakeText(_uiRoot, "LevelTitle", new Vector2(0.5f, 1f), new Vector2(0f, -190f), new Vector2(1600f, 90f));
            SonarStyle.Title(_title, 56, SonarStyle.Ink, 0.3f);
            _title.text = SonarStyle.Caps(number > 0 ? Strings.Format(StringKey.LevelTitle, number, level.Name) : level.Name);
            _hint = SonarStyle.MakeText(_uiRoot, "LevelHint", new Vector2(0.5f, 1f), new Vector2(0f, -265f), new Vector2(1600f, 60f));
            SonarStyle.Label(_hint, 30, SonarStyle.Muted, 0f);
            _hint.text = level.Hint;
            if (level.Keys.Count > 0)
            {
                _keyCounter = SonarStyle.MakeText(_uiRoot, "KeyCounter", new Vector2(0f, 1f), new Vector2(50f, -100f), new Vector2(600f, 50f), TextAnchor.MiddleLeft);
                SonarStyle.Label(_keyCounter, SonarStyle.LabelFontSize, SonarStyle.Gold);
            }
            _deathFlash = new GameObject("DeathFlash", typeof(RectTransform)).AddComponent<Image>();
            var flashRect = _deathFlash.rectTransform;
            flashRect.SetParent(_uiRoot, false);
            flashRect.anchorMin = Vector2.zero;
            flashRect.anchorMax = Vector2.one;
            flashRect.offsetMin = Vector2.zero;
            flashRect.offsetMax = Vector2.zero;
            _deathFlash.sprite = ProceduralSprites.White();
            _deathFlash.color = new Color(SonarStyle.Red.r, SonarStyle.Red.g, SonarStyle.Red.b, 0f);
            _deathFlash.raycastTarget = false;
            // Keep the HUD under the pause panel so pausing covers it.
            int panelIndex = pause.panel.transform.GetSiblingIndex();
            foreach (var t in new Graphic[] { _hint, _title, _hudLevel, _waveCounter, _keyCounter, _deathFlash })
                if (t != null) t.transform.SetSiblingIndex(panelIndex);
            RefreshCounter();

            if (pause.resumeButton != null)
            {
                var restart = CloneButton(pause.resumeButton, pause.resumeButton.transform.parent);
                restart.onClick.AddListener(() =>
                {
                    pause.Resume();
                    Reload();
                });
                pause.AddRestart(restart);
            }
        }

        // One per voice press, counted when the wave actually goes out.
        public void OnWave(Vector2 origin)
        {
            if (Completed) return;
            WavesUsed++;
            RefreshCounter();
            RevealMarkers(origin);
        }

        // Exit, keys and plates answer any wave, the player's or a source's.
        private void RevealMarkers(Vector2 origin)
        {
            _exit.OnWave(origin);
            for (int i = 0; i < _keyMarkers.Count; i++) if (!_keyTaken[i]) _keyMarkers[i].OnWave(origin);
            foreach (var m in _plateMarkers) m.OnWave(origin);
        }

        public void Update()
        {
            if (_title != null)
            {
                float t = Time.unscaledTime - _startedAt;
                float a = 1f - Mathf.Clamp01((t - TitleSeconds) / TitleFadeSeconds);
                SetAlpha(_title, a);
                SetAlpha(_hint, 0.8f * a);
            }

            if (Dead)
            {
                float t = Time.unscaledTime - _diedAt;
                if (_deathFlash != null) _deathFlash.color = new Color(SonarStyle.Red.r, SonarStyle.Red.g, SonarStyle.Red.b, 0.5f * Mathf.Clamp01(1f - t / DeathFlashSeconds));
                bool canShowPanel = _uiRoot != null && _pause != null && _pause.resumeButton != null;
                if (canShowPanel && !_gameOverShown && t >= DeathFlashSeconds)
                {
                    _gameOverShown = true;
                    ShowGameOverPanel();
                }
                if (!canShowPanel && t >= DeathRestartSeconds) Reload();
                return;
            }
            if (Completed || _player == null) return;

            var pos = ((Vector2)_player.transform.position).ToCore();
            _levelTime += Time.deltaTime;
            UpdateSources();
            UpdateKeys(pos);
            UpdatePlates(pos);
            UpdateTimedDoors(pos);
            if (_level.RedKills && TouchingRed(pos))
            {
                Die();
                return;
            }
            if (_level.Exit.Contains(pos)) Complete();
        }

        private void UpdateKeys(Vec2 pos)
        {
            for (int i = 0; i < _level.Keys.Count; i++)
            {
                if (_keyTaken[i] || Vec2.Distance(pos, _level.Keys[i].Position) > LevelCheck.KeyPickupRadius) continue;
                _keyTaken[i] = true;
                _keysHeld.Add(_level.Keys[i].Id);
                _keyMarkers[i].gameObject.SetActive(false);
                Play(Sfx.Pickup);
                RefreshCounter();
            }

            for (int d = 0; d < _level.Doors.Count; d++)
            {
                var door = _level.Doors[d];
                if (door.Key == null || _room.IsDoorOpen(d) || !_keysHeld.Contains(door.Key)) continue;
                if (DistanceToLoop(door.Points, pos) <= _tuning.playerRadius + DoorReach) OpenDoor(d, true);
            }
        }

        private void UpdatePlates(Vec2 pos)
        {
            float now = Time.time;
            for (int i = 0; i < _level.Plates.Count; i++)
            {
                var plate = _level.Plates[i];
                bool on = plate.Contains(pos);
                if (on && !_plateLatched[i] && _plateOpenUntil[i] < now) Play(Sfx.Click);
                if (on)
                {
                    if (plate.Seconds <= 0f) _plateLatched[i] = true;
                    else _plateOpenUntil[i] = now + plate.Seconds;
                }
                _plateMarkers[i].ForceLit = _plateLatched[i] || _plateOpenUntil[i] >= now;
            }

            for (int d = 0; d < _level.Doors.Count; d++)
            {
                var door = _level.Doors[d];
                if (door.Plate == null) continue;
                int p = _level.Plates.FindIndex(pl => pl.Id == door.Plate);
                bool shouldOpen = _plateLatched[p] || _plateOpenUntil[p] >= now;
                // Never shut a door on the player standing in it.
                if (!shouldOpen && _room.IsDoorOpen(d) && DistanceToLoop(door.Points, pos) <= _tuning.playerRadius + 0.02f) continue;
                if (!shouldOpen && _room.IsDoorOpen(d) && new Polygon(door.Points).Contains(pos)) continue;
                OpenDoor(d, shouldOpen);
            }
        }

        // Each source sounds on its own beat: its sound, a flash, and a wave
        // from where it is that lights walls like the player's would.
        private void UpdateSources()
        {
            for (int i = 0; i < _level.Sources.Count; i++)
            {
                var source = _level.Sources[i];
                int count = source.CountAt(_levelTime);
                if (count <= _sourceCounts[i]) continue;
                _sourceCounts[i] = count;
                _sourceMarkers[i].Sound(source.Sound);
                var at = source.Position.ToUnity();
                if (_waves != null) _waves.EmitSource(at);
                RevealMarkers(at);
                SourceWaves++;
            }
        }

        // A timed door ticks three times before it opens, rings its bell
        // as it opens, and shuts again after "open" seconds (never on the
        // player standing in it).
        private void UpdateTimedDoors(Vec2 pos)
        {
            for (int d = 0; d < _level.Doors.Count; d++)
            {
                var door = _level.Doors[d];
                if (!door.Timed) continue;
                bool shouldOpen = door.OpenAt(_levelTime);

                // Seconds until the next opening (ticks at 3, 2, 1).
                float until = NextOpening(door, _levelTime) - _levelTime;
                int tick = Mathf.CeilToInt(until);
                if (!shouldOpen && tick >= 1 && tick <= 3 && tick != _doorTicks[d])
                {
                    _doorTicks[d] = tick;
                    _doorBells[d].Sound(SourceSound.Tick, 0.8f, flash: false);
                }

                if (shouldOpen && !_room.IsDoorOpen(d))
                {
                    _doorTicks[d] = -1;
                    _doorBells[d].Sound(SourceSound.Bell);
                    OpenDoor(d, true);
                    continue;
                }
                if (!shouldOpen && _room.IsDoorOpen(d))
                {
                    if (DistanceToLoop(door.Points, pos) <= _tuning.playerRadius + 0.02f) continue;
                    if (new Polygon(door.Points).Contains(pos)) continue;
                    OpenDoor(d, false);
                }
            }
        }

        // When a timed door next opens (beats so far = the next one's index).
        private static float NextOpening(LevelDoor door, float now) =>
            door.Offset + door.Every * Schedule.Count(now, door.Every, door.Offset);

        private static Vec2 Centroid(Vec2[] pts)
        {
            var sum = Vec2.Zero;
            foreach (var p in pts) sum = sum + p;
            return sum * (1f / pts.Length);
        }

        private void OpenDoor(int d, bool open)
        {
            if (_room.IsDoorOpen(d) == open) return;
            _room.SetDoorOpen(d, open);
            Play(open ? Sfx.DoorOpen : Sfx.DoorClose);
        }

        private bool TouchingRed(Vec2 pos)
        {
            float reach = _tuning.playerRadius + TouchMargin;
            foreach (var seg in _room.Segments.All)
            {
                if (RevealGate.PassesReflectivity(seg.Reflectivity)) continue;
                if (LevelCheck.DistanceToSegment(pos, seg.A, seg.B) <= reach) return true;
            }
            return false;
        }

        private void Die()
        {
            _diedAt = Time.unscaledTime;
            _player.enabled = false;
            Play(Sfx.Death);
            Debug.Log($"Level {_level.Id}: touched red");
        }

        private static float DistanceToLoop(Vec2[] loop, Vec2 p)
        {
            float best = float.MaxValue;
            for (int i = 0; i < loop.Length; i++)
                best = Mathf.Min(best, LevelCheck.DistanceToSegment(p, loop[i], loop[(i + 1) % loop.Length]));
            return best;
        }

        private enum Sfx { Pickup, Click, DoorOpen, DoorClose, Death }

        private static readonly System.Collections.Generic.Dictionary<Sfx, AudioClip> Clips = new System.Collections.Generic.Dictionary<Sfx, AudioClip>();

        private void Play(Sfx which)
        {
            if (_sfx == null) return;
            if (!Clips.TryGetValue(which, out var clip) || clip == null)
            {
                clip = BuildSfx(which);
                Clips[which] = clip;
            }
            _sfx.PlayOneShot(clip, which == Sfx.Death ? 0.7f : 0.5f);
        }

        // Small synthesized cues, so no audio files are needed.
        private static AudioClip BuildSfx(Sfx which)
        {
            const int rate = 44100;
            float seconds = which == Sfx.Death ? 0.9f : which == Sfx.Click ? 0.08f : 0.45f;
            int n = (int)(rate * seconds);
            var data = new float[n];
            var rng = new System.Random(7);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float attack = Mathf.Clamp01(t * 300f);
                float v;
                switch (which)
                {
                    case Sfx.Pickup: // rising two-note sparkle
                        v = Mathf.Sin(2f * Mathf.PI * (t < 0.12f ? 1046.5f : 1568f) * t) * Mathf.Exp(-t * 7f);
                        break;
                    case Sfx.Click: // short tick
                        v = (float)(rng.NextDouble() * 2 - 1) * Mathf.Exp(-t * 80f);
                        break;
                    case Sfx.DoorOpen: // low slide going up
                        v = Mathf.Sin(2f * Mathf.PI * (110f + 220f * t) * t) * Mathf.Exp(-t * 4f);
                        break;
                    case Sfx.DoorClose: // low slide going down
                        v = Mathf.Sin(2f * Mathf.PI * (220f - 180f * t) * t) * Mathf.Exp(-t * 4f);
                        break;
                    default: // death: low buzzing fall
                        float f = 160f - 100f * t;
                        v = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * f * t)) * 0.5f * Mathf.Exp(-t * 2.5f);
                        break;
                }
                data[i] = attack * v;
            }
            var clip = AudioClip.Create("Sfx" + which, n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void Complete()
        {
            Completed = true;
            _exit.BeaconOn = false;
            _player.enabled = false;
            int stars = _level.StarsFor(WavesUsed);
            LevelSession.RecordStars(_level.Id, stars);
            Debug.Log($"Level {_level.Id} complete: {WavesUsed} waves, {stars} stars");
            if (_uiRoot != null) ShowCompletePanel(stars);
        }

        // Game over (touched red): SIGNAL LOST / RED IS DEADLY over a dark
        // red panel, with TRY AGAIN and QUIT TO MENU.
        private void ShowGameOverPanel()
        {
            var panel = SonarStyle.MakePanel(_uiRoot, "GameOverPanel", SonarStyle.RedGround);
            var label = SonarStyle.MakeText(panel, "SignalLost", new Vector2(0.5f, 0.5f), new Vector2(0f, 140f), new Vector2(1200f, 50f));
            SonarStyle.Label(label, 30, SonarStyle.Red);
            label.text = SonarStyle.Caps(Strings.Get(StringKey.SignalLost));
            var title = SonarStyle.MakeText(panel, "Title", new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(1600f, 110f));
            SonarStyle.Title(title, 70, SonarStyle.Red);
            title.text = SonarStyle.Caps(Strings.Get(StringKey.RedIsDeadly));
            int number = LevelSession.ForcedLevelId == null ? LevelSession.CurrentIndex + 1 : 0;
            var detail = SonarStyle.MakeText(panel, "Detail", new Vector2(0.5f, 0.5f), new Vector2(0f, -25f), new Vector2(1600f, 50f));
            SonarStyle.Label(detail, SonarStyle.LabelFontSize, SonarStyle.Muted);
            detail.text = SonarStyle.Caps(number > 0 ? Strings.Format(StringKey.TouchedRedOnLevel, number) : Strings.Get(StringKey.TouchedRed));

            var retry = CloneButton(_pause.resumeButton, panel);
            SonarStyle.StyleButton(retry, SonarStyle.Kind.Danger, Strings.Get(StringKey.TryAgain), 455f, new Vector2(-211f, -160f));
            retry.onClick.AddListener(Reload);
            var menu = CloneButton(_pause.resumeButton, panel);
            SonarStyle.StyleButton(menu, SonarStyle.Kind.Secondary, Strings.Get(StringKey.PauseQuit), 455f, new Vector2(276f, -160f));
            menu.onClick.AddListener(ToMenu);
        }

        // Level complete: level name, LEVEL COMPLETE, stars, waves used and
        // the three-star target, then NEXT LEVEL / RETRY / MENU.
        private void ShowCompletePanel(int stars)
        {
            var rect = SonarStyle.MakePanel(_uiRoot, "LevelCompletePanel", SonarStyle.Overlay);
            bool last = LevelSession.IsLast;
            int number = LevelSession.ForcedLevelId == null ? LevelSession.CurrentIndex + 1 : 0;

            var name = SonarStyle.MakeText(rect, "LevelName", new Vector2(0.5f, 0.5f), new Vector2(0f, 200f), new Vector2(1600f, 50f));
            SonarStyle.Label(name, SonarStyle.LabelFontSize, SonarStyle.Muted);
            name.text = SonarStyle.Caps(number > 0 ? Strings.Format(StringKey.HudLevel, number, _level.Name) : _level.Name);
            var title = SonarStyle.MakeText(rect, "Title", new Vector2(0.5f, 0.5f), new Vector2(0f, 120f), new Vector2(1700f, 110f));
            SonarStyle.Title(title, 64, SonarStyle.Ink);
            title.text = SonarStyle.Caps(Strings.Get(last ? StringKey.AllLevelsComplete : StringKey.LevelComplete));

            SonarStyle.Stars(rect, new Vector2(0f, 20f), stars, 92f, 132f);

            var waves = SonarStyle.MakeText(rect, "Waves", new Vector2(0.5f, 0.5f), new Vector2(-30f, -75f), new Vector2(700f, 50f), TextAnchor.MiddleRight);
            SonarStyle.Label(waves, SonarStyle.LabelFontSize, SonarStyle.Ink);
            waves.text = SonarStyle.Caps(Strings.Format(StringKey.WavesUsed, WavesUsed));
            var target = SonarStyle.MakeText(rect, "ThreeStarTarget", new Vector2(0.5f, 0.5f), new Vector2(30f, -75f), new Vector2(700f, 50f), TextAnchor.MiddleLeft);
            SonarStyle.Label(target, SonarStyle.LabelFontSize, SonarStyle.Muted);
            target.text = SonarStyle.Caps(Strings.Format(StringKey.ThreeStarsAt, _level.ThreeStarWaves));

            if (_pause == null || _pause.resumeButton == null) return;
            const float y = -190f;
            var next = CloneButton(_pause.resumeButton, rect);
            // After the last level the player has: MORE LEVELS downloads the
            // next pack (CloudLevels) and plays its first level.
            bool offerMore = last && LevelSession.ForcedLevelId == null;
            SonarStyle.StyleButton(next, SonarStyle.Kind.Primary, Strings.Get(offerMore ? StringKey.MoreLevels : StringKey.NextLevel), 455f, new Vector2(-282f, y));
            next.onClick.AddListener(() =>
            {
                if (offerMore)
                {
                    LoadMoreLevels(next, rect);
                    return;
                }
                if (LevelSession.ForcedLevelId == null) LevelSession.CurrentIndex = last ? 0 : LevelSession.CurrentIndex + 1;
                Reload();
            });
            var retry = CloneButton(_pause.resumeButton, rect);
            SonarStyle.StyleButton(retry, SonarStyle.Kind.Secondary, Strings.Get(StringKey.Retry), 300f, new Vector2(128f, y));
            retry.onClick.AddListener(Reload);
            var menu = CloneButton(_pause.resumeButton, rect);
            SonarStyle.StyleButton(menu, SonarStyle.Kind.Plain, Strings.Get(StringKey.Menu), 200f, new Vector2(410f, y));
            menu.onClick.AddListener(ToMenu);
        }

        private void LoadMoreLevels(Button button, RectTransform panel)
        {
            if (CloudLevels.Busy) return;
            var label = button.GetComponentInChildren<Text>(true);
            if (!ConnectionPrompt.HasInternet)
            {
                ConnectionPrompt.Show(panel, button, () => LoadMoreLevels(button, panel));
                return;
            }
            if (label != null) label.text = SonarStyle.Caps(Strings.Get(StringKey.LoadingLevels));
            int firstNew = LevelSession.Count;
            CloudLevels.Fetch(true, (outcome, added) =>
            {
                // Left the panel while loading (MENU): the pack is still
                // saved; just don't jump into it.
                if (button == null) return;
                if (outcome == CloudLevels.Outcome.Added)
                {
                    LevelSession.CurrentIndex = firstNew;
                    Reload();
                    return;
                }
                if (outcome == CloudLevels.Outcome.Offline)
                {
                    if (label != null) label.text = SonarStyle.Caps(Strings.Get(StringKey.MoreLevels));
                    ConnectionPrompt.Show(panel, button, () => LoadMoreLevels(button, panel));
                    return;
                }
                if (outcome == CloudLevels.Outcome.Locked)
                {
                    if (label != null) label.text = SonarStyle.Caps(Strings.Get(StringKey.MoreLevels));
                    PackOfferPanel.Show(panel, button, first =>
                    {
                        LevelSession.CurrentIndex = first;
                        Reload();
                    });
                    return;
                }
                // Tapping again tries again.
                if (label != null) label.text = SonarStyle.Caps(Strings.Get(LevelSelect.MessageFor(outcome)));
            });
        }

        private static void ToMenu()
        {
            GameBootstrap.ShowMenu();
        }

        private static void Reload()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        private void RefreshCounter()
        {
            if (_waveCounter != null) _waveCounter.text = Strings.Format(StringKey.WaveCounter, WavesUsed);
            if (_keyCounter != null) _keyCounter.text = Strings.Format(StringKey.KeyCounter, _keysHeld.Count, _level.Keys.Count);
        }

        private static void SetAlpha(Graphic text, float a)
        {
            if (text == null) return;
            var c = text.color;
            text.color = new Color(c.r, c.g, c.b, a);
        }

        // Same trick as SoundChoiceButton: copy an existing menu button,
        // drop its actions; the caller styles and places it.
        private static Button CloneButton(Button template, Transform parent)
        {
            var go = Instantiate(template.gameObject, parent, false);
            var button = go.GetComponent<Button>();
            button.onClick.RemoveAllListeners();
            return button;
        }
    }
}
