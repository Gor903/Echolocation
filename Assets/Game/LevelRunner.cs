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
        private ExitMarker _exit;
        private Font _font;
        private RectTransform _uiRoot;

        private Text _waveCounter;
        private Text _title;
        private Text _hint;
        private float _startedAt;

        public int WavesUsed { get; private set; }
        public bool Completed { get; private set; }
        public LevelData Level => _level;
        public ExitMarker Exit => _exit;

        public void Init(LevelData level, RoomBuilder room, PlayerController player, PauseOverlay pause, TuningAsset tuning)
        {
            _level = level;
            _player = player;
            _pause = pause;
            _exit = ExitMarker.Create(room.transform, level.Exit, tuning, room);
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
            // Keep the HUD under the pause panel so pausing covers it.
            int panelIndex = pause.panel.transform.GetSiblingIndex();
            foreach (var t in new[] { _hint, _title, _waveCounter }) t.transform.SetSiblingIndex(panelIndex);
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

            if (Completed || _player == null) return;
            if (_level.Exit.Contains(((Vector2)_player.transform.position).ToCore())) Complete();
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
        }

        private static void SetAlpha(Text text, float a)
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
