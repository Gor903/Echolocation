using UnityEngine;
using UnityEngine.UI;

namespace EchoLocation.Game
{
    // The SETTINGS button on the start menu and in the pause menu. Built at
    // runtime by cloning an existing menu button (no scene edits); a tap
    // opens SettingsScreen over the given parent.
    public class SettingsButton : MonoBehaviour
    {
        private Button _button;
        private RectTransform _overlayParent;

        public SettingsScreen OpenScreen { get; private set; }

        // overlayParent: where the settings screen goes (null: the button's
        // own parent).
        public static SettingsButton CreateFrom(Button template, RectTransform overlayParent = null)
        {
            if (template == null) return null;
            var go = Instantiate(template.gameObject, template.transform.parent, false);
            go.name = "SettingsButton";
            SettingsScreen.StripMenuBehaviour(go);
            var button = go.GetComponent<Button>();
            button.onClick.RemoveAllListeners();
            var settings = go.AddComponent<SettingsButton>();
            settings._button = button;
            settings._overlayParent = overlayParent;
            var label = go.GetComponentInChildren<Text>(true);
            if (label != null) label.text = SonarStyle.Caps(Strings.Get(StringKey.Settings));
            button.onClick.AddListener(settings.Open);
            return settings;
        }

        public void Open()
        {
            if (OpenScreen != null) return;
            var parent = _overlayParent != null ? _overlayParent : transform.parent as RectTransform;
            OpenScreen = SettingsScreen.Open(parent, _button, () => OpenScreen = null);
        }

        public void OnDisable()
        {
            // The pause menu hid (resume / Back key): close settings with it.
            if (OpenScreen != null) OpenScreen.Close();
        }
    }
}
