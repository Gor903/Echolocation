using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

namespace EchoLocation.Game
{
    // Pause menu in the Sonar look: PAUSED over a dark panel, then
    // RESUME / RESTART LEVEL / SOUND / QUIT TO MENU stacked in the middle.
    // The Restart button belongs to the level, so LevelRunner hands it in
    // with AddRestart and the column is laid out again.
    public class PauseOverlay : MonoBehaviour
    {
        public GameObject panel;
        public Button resumeButton;
        public Button quitButton;
        public Text resumeText;
        public Text quitText;

        public bool IsPaused { get; private set; }

        private const float ButtonWidth = 640f;
        private const float Pitch = 132f;
        private Button _restart;
        private Button _sound;
        private Text _title;

        public void Awake()
        {
            if (quitButton != null)
            {
                var sound = SoundChoiceButton.CreateFrom(quitButton, Vector2.zero);
                if (sound != null) _sound = sound.GetComponent<Button>();
            }
            if (panel != null)
            {
                var bg = panel.GetComponent<Image>();
                if (bg != null) bg.color = SonarStyle.Overlay;
                _title = SonarStyle.MakeText(panel.GetComponent<RectTransform>(), "PausedTitle", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1200f, 110f));
                _title.text = SonarStyle.Caps(Strings.Get(StringKey.Paused));
                SonarStyle.Title(_title, 60, SonarStyle.Ink);
            }
            Layout();
            if (resumeButton != null) resumeButton.onClick.AddListener(Resume);
            if (quitButton != null) quitButton.onClick.AddListener(Quit);
            SetVisible(false);
        }

        public void AddRestart(Button restart)
        {
            _restart = restart;
            Layout();
        }

        private void Layout()
        {
            var column = new List<(Button button, SonarStyle.Kind kind, string label)>();
            if (resumeButton != null) column.Add((resumeButton, SonarStyle.Kind.Primary, Strings.Get(StringKey.PauseResume)));
            if (_restart != null) column.Add((_restart, SonarStyle.Kind.Secondary, Strings.Get(StringKey.RestartLevel)));
            if (_sound != null) column.Add((_sound, SonarStyle.Kind.Secondary, null));
            if (quitButton != null) column.Add((quitButton, SonarStyle.Kind.Plain, Strings.Get(StringKey.PauseQuit)));

            // Title above, buttons below, the whole block centred.
            const float titleGap = 150f;
            float blockHeight = titleGap + (column.Count - 1) * Pitch;
            float top = blockHeight / 2f;
            if (_title != null) _title.rectTransform.anchoredPosition = new Vector2(0f, top);
            for (int i = 0; i < column.Count; i++)
            {
                var (button, kind, label) = column[i];
                SonarStyle.StyleButton(button, kind, label, ButtonWidth, new Vector2(0f, top - titleGap - i * Pitch));
            }
        }

        public void Toggle()
        {
            if (IsPaused) Resume(); else Pause();
        }

        public void Pause()
        {
            IsPaused = true;
            Time.timeScale = 0f;
            SetVisible(true);
        }

        public void Resume()
        {
            IsPaused = false;
            Time.timeScale = 1f;
            SetVisible(false);
        }

        private void Quit()
        {
            IsPaused = false;
            Time.timeScale = 1f;
            SceneManager.LoadScene("Start");
        }

        private void SetVisible(bool visible)
        {
            if (panel != null) panel.SetActive(visible);
        }
    }
}
