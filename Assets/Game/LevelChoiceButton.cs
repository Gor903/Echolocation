using UnityEngine;
using UnityEngine.UI;

namespace EchoLocation.Game
{
    // "Level 1: First echo" button on the start screen. Each tap picks the
    // next level (wrapping around); Start then plays it. Built at runtime
    // by cloning the Start button, like SoundChoiceButton.
    public class LevelChoiceButton : MonoBehaviour
    {
        private Text _label;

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
            button.onClick.AddListener(choice.Cycle);
            choice.Refresh();
            return choice;
        }

        private void Cycle()
        {
            LevelSession.CurrentIndex = LevelSession.CurrentIndex + 1;
            Refresh();
        }

        private void Refresh()
        {
            if (_label == null) return;
            int i = LevelSession.CurrentIndex;
            _label.text = Strings.Format(StringKey.LevelTitle, i + 1, LevelSession.NameOf(LevelSession.Order[i]));
        }
    }
}
