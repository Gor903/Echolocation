using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

namespace EchoLocation.Game
{
    public class PauseOverlay : MonoBehaviour
    {
        public GameObject panel;
        public Button resumeButton;
        public Button quitButton;
        public Text resumeText;
        public Text quitText;

        public bool IsPaused { get; private set; }

        public void Awake()
        {
            if (resumeText != null) resumeText.text = Strings.Get(StringKey.PauseResume);
            if (quitText != null) quitText.text = Strings.Get(StringKey.PauseQuit);
            if (quitButton != null)
            {
                SoundChoiceButton.CreateFrom(quitButton,
                    quitButton.GetComponent<RectTransform>().anchoredPosition + new Vector2(0f, -120f));
            }
            if (resumeButton != null) resumeButton.onClick.AddListener(Resume);
            if (quitButton != null) quitButton.onClick.AddListener(Quit);
            SetVisible(false);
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
            Application.Quit();
        }

        private void SetVisible(bool visible)
        {
            if (panel != null) panel.SetActive(visible);
        }
    }
}
