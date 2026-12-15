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
            if (startButton != null) startButton.onClick.AddListener(OnStartClicked);
        }

        private void OnStartClicked()
        {
            SceneManager.LoadScene("Gameplay");
        }
    }
}
