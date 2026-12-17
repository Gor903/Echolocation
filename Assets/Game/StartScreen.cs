using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

namespace EchoLocation.Game
{
    public class StartScreen : MonoBehaviour
    {
        public Button startButton;
        public Text titleText;
        public Text headphonesText;

        public void Awake()
        {
            if (titleText != null) titleText.text = Strings.Get(StringKey.Title);
            if (headphonesText != null) headphonesText.text = Strings.Get(StringKey.HeadphonesNotice);
            // Sound and level choice side by side under Start: a second row
            // below would fall off a wide phone's screen (the canvas
            // matches width, so the visible height can be ~860 units).
            SoundChoiceButton.CreateFrom(startButton, startButton != null
                ? startButton.GetComponent<RectTransform>().anchoredPosition + new Vector2(-290f, -130f)
                : Vector2.zero);
            if (startButton != null)
            {
                LevelChoiceButton.CreateFrom(startButton, startButton.GetComponent<RectTransform>().anchoredPosition + new Vector2(290f, -130f));
                startButton.onClick.AddListener(OnStartClicked);
            }
        }

        private void OnStartClicked()
        {
            SceneManager.LoadScene("Gameplay");
        }
    }
}
