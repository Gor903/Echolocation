using UnityEngine;
using UnityEngine.UI;

namespace EchoLocation.Game
{
    // The settings screen (Gor, 19 Dec), opened by the SETTINGS button on
    // the start menu and in the pause menu:
    //  - SOUND: <name>: the player's call/echo sound; each tap moves to the
    //    next one and plays it (SoundChoiceButton, saved in SoundSettings);
    //  - EXIT TWINKLE: ON/OFF: the exit's twinkle every 2.5 s. Off silences
    //    only the sound; the hint light and the exit's waves stay;
    //  - PRIVACY: the ad consent form (or the privacy policy); on iPhone
    //    also RESTORE PURCHASES, which the App Store requires.
    // BACK (top left) closes it. Built at runtime over whatever opened it,
    // like LevelSelect: no scene of its own.
    public class SettingsScreen : MonoBehaviour
    {
        public Button backButton;
        public Button soundButton;
        public Button exitTwinkleButton;
        public Button privacyButton;
        public Button restoreButton;

        private const float ButtonWidth = 760f;

        private System.Action _onClose;
        private Text _twinkleLabel;

        public static SettingsScreen Open(RectTransform parent, Button template, System.Action onClose)
        {
            if (parent == null || template == null) return null;
            var rect = SonarStyle.MakePanel(parent, "Settings", SonarStyle.Ground);
            var screen = rect.gameObject.AddComponent<SettingsScreen>();
            screen._onClose = onClose;
            screen.Build(rect, template);
            return screen;
        }

        private void Build(RectTransform rect, Button template)
        {
            SonarStyle.Rings(rect, new Vector2(0f, 0f), 6, 91f, 0.08f);

            var title = SonarStyle.MakeText(rect, "Title", new Vector2(0.5f, 0.5f), new Vector2(0f, 230f), new Vector2(1000f, 90f));
            title.text = SonarStyle.Caps(Strings.Get(StringKey.Settings));
            title.alignment = TextAnchor.MiddleCenter;
            SonarStyle.Title(title, 56, SonarStyle.Ink);

            // A plain copy of the button that opened us, to clone from.
            var clean = Clone(template, rect, "Template");
            clean.gameObject.SetActive(false);

            backButton = Clone(clean, rect, "BackButton");
            SonarStyle.StyleButton(backButton, SonarStyle.Kind.Plain, Strings.Get(StringKey.Back), 240f, new Vector2(-760f, 345f));
            backButton.onClick.AddListener(Close);

            var sound = SoundChoiceButton.CreateFrom(clean, Vector2.zero, rect);
            if (sound != null)
            {
                soundButton = sound.GetComponent<Button>();
                soundButton.gameObject.SetActive(true);
                SonarStyle.StyleButton(soundButton, SonarStyle.Kind.Secondary, null, ButtonWidth, new Vector2(0f, 60f));
            }

            exitTwinkleButton = Clone(clean, rect, "ExitTwinkleButton");
            SonarStyle.StyleButton(exitTwinkleButton, SonarStyle.Kind.Secondary, SoundSettings.ExitTwinkleLabel(SoundSettings.ExitTwinkle),
                ButtonWidth, new Vector2(0f, -80f));
            _twinkleLabel = exitTwinkleButton.GetComponentInChildren<Text>(true);
            exitTwinkleButton.onClick.AddListener(ToggleExitTwinkle);

            // Ad consent can be changed at any time (UMP); without a form it opens the privacy policy.
            privacyButton = Clone(clean, rect, "PrivacyButton");
            SonarStyle.StyleButton(privacyButton, SonarStyle.Kind.Secondary, Strings.Get(StringKey.Privacy), ButtonWidth, new Vector2(0f, -220f));
            privacyButton.onClick.AddListener(() => Monetization.Ads.ShowPrivacyOptions());

            if (Monetization.Purchases.NeedsRestoreButton)
            {
                restoreButton = Clone(clean, rect, "RestoreButton");
                SonarStyle.StyleButton(restoreButton, SonarStyle.Kind.Plain, Strings.Get(StringKey.RestorePurchases), ButtonWidth, new Vector2(0f, -360f));
                restoreButton.onClick.AddListener(() => Monetization.Purchases.Restore(null));
            }
        }

        private void ToggleExitTwinkle()
        {
            SoundSettings.ExitTwinkle = !SoundSettings.ExitTwinkle;
            if (_twinkleLabel != null) _twinkleLabel.text = SonarStyle.Caps(SoundSettings.ExitTwinkleLabel(SoundSettings.ExitTwinkle));
        }

        public void Close()
        {
            var onClose = _onClose;
            _onClose = null;
            Destroy(gameObject);
            onClose?.Invoke();
        }

        // A copy of a menu button with none of the menu buttons' own
        // behaviour (LEVEL / SOUND / SETTINGS) and no listeners.
        private static Button Clone(Button template, RectTransform parent, string name)
        {
            var go = Instantiate(template.gameObject, parent, false);
            go.name = name;
            go.SetActive(true);
            StripMenuBehaviour(go);
            var button = go.GetComponent<Button>();
            button.interactable = true;
            button.onClick.RemoveAllListeners();
            return button;
        }

        // Immediate, so a copy made from this one right away is clean too.
        public static void StripMenuBehaviour(GameObject go)
        {
            var level = go.GetComponent<LevelChoiceButton>();
            if (level != null) DestroyImmediate(level);
            var sound = go.GetComponent<SoundChoiceButton>();
            if (sound != null) DestroyImmediate(sound);
            var settings = go.GetComponent<SettingsButton>();
            if (settings != null) DestroyImmediate(settings);
        }
    }
}
