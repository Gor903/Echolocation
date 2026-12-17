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
        private static readonly Color StarOn = new Color(1f, 0.85f, 0.35f, 1f);
        private static readonly Color StarOff = new Color(1f, 1f, 1f, 0.15f);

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
        private Text _deathText;
        private Image _deathFlash;
        private float _diedAt = -1f;
        private const float DeathRestartSeconds = 1.6f;
        // Player centre within this of a red edge = touching it (the
        // collider stops the player about one frame's step from a wall).
        private const float TouchMargin = 0.06f;
        // ...and within this of a door, holding its key, opens it.
        private const float DoorReach = 0.15f;
        private Font _font;
        private RectTransform _uiRoot;

        private Text _waveCounter;
        private Text _title;
        private Text _hint;
        private float _startedAt;

        public int WavesUsed { get; private set; }
        public bool Completed { get; private set; }
        public bool Dead => _diedAt >= 0f;
        public int KeysHeld => _keysHeld.Count;
        public LevelData Level => _level;
        public FloorMarker Exit => _exit;

        public void Init(LevelData level, RoomBuilder room, PlayerController player, PauseOverlay pause, TuningAsset tuning)
        {
            _level = level;
            _player = player;
            _pause = pause;
            _room = room;
            _tuning = tuning;
            _exit = FloorMarker.Create("Exit", room.transform, level.Exit.Center, level.Exit.Size, FloorMarker.ExitColour,
                diamond: false, chimePitch: 1f, tuning, room);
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
            _font = pause != null && pause.resumeText != null ? pause.resumeText.font : null;
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_uiRoot == null) return; // no UI in this scene (tests)

            _waveCounter = MakeText(_uiRoot, "WaveCounter", new Vector2(0.5f, 1f), new Vector2(0f, -55f), new Vector2(700f, 70f), 40, new Color(1f, 1f, 1f, 0.75f));
            int number = LevelSession.ForcedLevelId == null ? LevelSession.CurrentIndex + 1 : 0;
            _title = MakeText(_uiRoot, "LevelTitle", new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(1400f, 90f), 56, Color.white);
            _title.text = number > 0 ? Strings.Format(StringKey.LevelTitle, number, level.Name) : level.Name;
            _hint = MakeText(_uiRoot, "LevelHint", new Vector2(0.5f, 1f), new Vector2(0f, -225f), new Vector2(1600f, 70f), 36, new Color(1f, 1f, 1f, 0.8f));
            _hint.text = level.Hint;
            if (level.Keys.Count > 0)
            {
                _keyCounter = MakeText(_uiRoot, "KeyCounter", new Vector2(0.5f, 1f), new Vector2(0f, -105f), new Vector2(700f, 60f), 34, EchoAudio.DoorColor);
            }
            _deathFlash = new GameObject("DeathFlash", typeof(RectTransform)).AddComponent<Image>();
            var flashRect = _deathFlash.rectTransform;
            flashRect.SetParent(_uiRoot, false);
            flashRect.anchorMin = Vector2.zero;
            flashRect.anchorMax = Vector2.one;
            flashRect.offsetMin = Vector2.zero;
            flashRect.offsetMax = Vector2.zero;
            _deathFlash.sprite = ProceduralSprites.White();
            _deathFlash.color = new Color(0.8f, 0.05f, 0.05f, 0f);
            _deathFlash.raycastTarget = false;
            _deathText = MakeText(_uiRoot, "DeathText", new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(1400f, 100f), 60, new Color(1f, 1f, 1f, 0f));
            // Keep the HUD under the pause panel so pausing covers it.
            int panelIndex = pause.panel.transform.GetSiblingIndex();
            foreach (var t in new Graphic[] { _hint, _title, _waveCounter, _keyCounter, _deathFlash, _deathText })
                if (t != null) t.transform.SetSiblingIndex(panelIndex);
            RefreshCounter();

            if (pause.resumeButton != null)
            {
                var restart = CloneButton(pause.resumeButton, pause.resumeButton.transform.parent,
                    pause.resumeButton.GetComponent<RectTransform>().anchoredPosition + new Vector2(0f, 120f),
                    Strings.Get(StringKey.RestartLevel));
                restart.onClick.AddListener(() =>
                {
                    pause.Resume();
                    Reload();
                });
            }
        }

        // One per voice press, counted when the wave actually goes out.
        public void OnWave(Vector2 origin)
        {
            if (Completed) return;
            WavesUsed++;
            RefreshCounter();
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
                if (_deathFlash != null) _deathFlash.color = new Color(0.8f, 0.05f, 0.05f, 0.55f * Mathf.Clamp01(1f - t / DeathRestartSeconds) + 0.15f);
                SetAlpha(_deathText, 1f);
                if (t >= DeathRestartSeconds) Reload();
                return;
            }
            if (Completed || _player == null) return;

            var pos = ((Vector2)_player.transform.position).ToCore();
            UpdateKeys(pos);
            UpdatePlates(pos);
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
            if (_deathText != null) _deathText.text = Strings.Get(StringKey.TouchedRed);
            Debug.Log($"Level {_level.Id}: touched red, restarting");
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
            _player.enabled = false;
            int stars = _level.StarsFor(WavesUsed);
            LevelSession.RecordStars(_level.Id, stars);
            Debug.Log($"Level {_level.Id} complete: {WavesUsed} waves, {stars} stars");
            if (_uiRoot != null) ShowCompletePanel(stars);
        }

        private void ShowCompletePanel(int stars)
        {
            var panel = new GameObject("LevelCompletePanel", typeof(RectTransform));
            var rect = panel.GetComponent<RectTransform>();
            rect.SetParent(_uiRoot, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var bg = panel.AddComponent<Image>();
            bg.sprite = ProceduralSprites.White();
            bg.color = new Color(0f, 0f, 0f, 0.8f);
            rect.SetAsLastSibling();

            bool last = LevelSession.IsLast;
            var title = MakeText(rect, "Title", new Vector2(0.5f, 0.5f), new Vector2(0f, 260f), new Vector2(1400f, 110f), 72, Color.white);
            title.text = Strings.Get(last ? StringKey.AllLevelsComplete : StringKey.LevelComplete);

            for (int i = 0; i < 3; i++)
            {
                var star = new GameObject($"Star{i + 1}", typeof(RectTransform));
                var sr = star.GetComponent<RectTransform>();
                sr.SetParent(rect, false);
                sr.anchoredPosition = new Vector2((i - 1) * 160f, 120f);
                sr.sizeDelta = new Vector2(140f, 140f);
                var img = star.AddComponent<Image>();
                img.sprite = ProceduralSprites.Star();
                img.color = i < stars ? StarOn : StarOff;
            }

            var waves = MakeText(rect, "Waves", new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(1000f, 70f), 40, new Color(1f, 1f, 1f, 0.85f));
            waves.text = Strings.Format(StringKey.WavesUsed, WavesUsed);

            if (_pause == null || _pause.resumeButton == null) return;
            var next = CloneButton(_pause.resumeButton, rect, new Vector2(0f, -130f),
                Strings.Get(last ? StringKey.PlayAgain : StringKey.NextLevel));
            next.onClick.AddListener(() =>
            {
                if (LevelSession.ForcedLevelId == null) LevelSession.CurrentIndex = last ? 0 : LevelSession.CurrentIndex + 1;
                Reload();
            });
            var retry = CloneButton(_pause.resumeButton, rect, new Vector2(0f, -250f), Strings.Get(StringKey.Retry));
            retry.onClick.AddListener(Reload);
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

        private Text MakeText(RectTransform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, int fontSize, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var text = go.AddComponent<Text>();
            text.font = _font;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        // Same trick as SoundChoiceButton: copy an existing menu button so
        // it keeps the scene's look, then give it a new label and action.
        private static Button CloneButton(Button template, Transform parent, Vector2 position, string label)
        {
            var go = Instantiate(template.gameObject, parent, false);
            go.name = label + "Button";
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(Mathf.Max(rect.sizeDelta.x, 400f), rect.sizeDelta.y);
            var text = go.GetComponentInChildren<Text>();
            if (text != null)
            {
                text.text = label;
                text.GetComponent<RectTransform>().sizeDelta = rect.sizeDelta;
            }
            var button = go.GetComponent<Button>();
            button.onClick.RemoveAllListeners();
            return button;
        }
    }
}
