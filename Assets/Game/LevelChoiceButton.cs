using UnityEngine;
using UnityEngine.UI;

namespace EchoLocation.Game
{
    // "LEVEL 01" button on the start screen: shows the chosen level and
    // opens the level select screen (LevelSelect). Start then plays the
    // chosen level. Built at runtime by cloning the Start button, like
    // SoundChoiceButton.
    public class LevelChoiceButton : MonoBehaviour
    {
        private Text _label;
        private Button _template;

        public LevelSelect OpenSelect { get; private set; }

        public static LevelChoiceButton CreateFrom(Button template, Vector2 anchoredPosition)
        {
            if (template == null || LevelSession.Count == 0) return null;
            var go = Instantiate(template.gameObject, template.transform.parent, false);
            go.name = "LevelButton";
            var rect = go.GetComponent<RectTransform>();
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = new Vector2(Mathf.Max(rect.sizeDelta.x, 560f), rect.sizeDelta.y);
            var label = go.GetComponentInChildren<Text>();
            if (label != null) label.GetComponent<RectTransform>().sizeDelta = rect.sizeDelta;

            var button = go.GetComponent<Button>();
            button.onClick.RemoveAllListeners();
            var choice = go.AddComponent<LevelChoiceButton>();
            choice._label = label;
            choice._template = button;
            button.onClick.AddListener(choice.ShowSelect);
            choice.Refresh();
            return choice;
        }

        public void ShowSelect()
        {
            if (OpenSelect != null) return;
            // Over the whole start menu: the menu's parent is the canvas.
            var menu = transform.parent as RectTransform;
            var canvas = menu != null && menu.parent is RectTransform c ? c : menu;
            OpenSelect = LevelSelect.Open(canvas, _template, () =>
            {
                OpenSelect = null;
                Refresh();
            });
        }

        private void Refresh()
        {
            if (_label == null) return;
            int i = LevelSession.CurrentIndex;
            _label.text = SonarStyle.Caps(Strings.Format(StringKey.LevelChoice, i + 1));
        }
    }
}
