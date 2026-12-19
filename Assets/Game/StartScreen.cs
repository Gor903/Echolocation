using UnityEngine;
using EchoLocation.Core;
using UnityEngine.UI;

namespace EchoLocation.Game
{
    // Start screen in the Sonar look: rings behind a star and the spaced
    // title, the headphones line, then START / LEVEL / SETTINGS in one row
    // (a second row would fall off a wide phone's screen: the canvas
    // matches width, so the visible height can be ~860 units), and the
    // stars earned so far in the top-right corner. Top-left: CONNECTED or
    // NO CONNECTION (ConnectionLabel), since new levels are downloaded.
    //
    // Built at runtime inside Game.unity's canvas by GameBootstrap when the
    // scene opens on the menu (there is no separate Start scene): the START
    // button is a copy of the pause menu's Resume button.
    public class StartScreen : MonoBehaviour
    {
        public Button startButton;
        public Text titleText;
        public Text headphonesText;
        public LevelChoiceButton levelButton;
        public SettingsButton settingsButton;

        private const float RowY = -190f;
        // START, LEVEL and SETTINGS are all this wide (Gor, 19 Dec: equal
        // sizes), spanning the same row as before.
        private const float RowButtonWidth = 450f;
        private const float RowPitch = 482f;

        public static StartScreen Build(RectTransform canvas, Button template)
        {
            if (canvas == null) return null;
            var go = new GameObject("StartMenu", typeof(RectTransform));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(canvas, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.SetAsLastSibling();

            var screen = go.AddComponent<StartScreen>();
            screen.titleText = SonarStyle.MakeText(rect, "Title", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(800f, 150f));
            screen.headphonesText = SonarStyle.MakeText(rect, "Headphones", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(800f, 150f));
            if (template != null)
            {
                var button = Instantiate(template.gameObject, rect, false);
                button.name = "StartButton";
                button.SetActive(true);
                screen.startButton = button.GetComponent<Button>();
                screen.startButton.onClick.RemoveAllListeners();
            }
            screen.Layout();
            return screen;
        }

        private void Layout()
        {
            if (Camera.main != null) Camera.main.backgroundColor = SonarStyle.Ground;
            LevelSession.EnsurePlayable();

            var parent = transform as RectTransform;
            if (parent != null)
            {
                SonarStyle.Rings(parent, new Vector2(0f, 100f), 6, 91f, 0.16f);
                SonarStyle.MakeImage(parent, "TitleStar", ProceduralSprites.Star4(), Color.white, new Vector2(56f, 56f), new Vector2(0f, 215f));
                ShowStarTotal(parent);
                ConnectionLabel.Build(parent);
            }

            if (titleText != null)
            {
                titleText.text = SonarStyle.Caps(Strings.Get(StringKey.Title));
                SonarStyle.Title(titleText, 78, SonarStyle.Ink);
                Place(titleText.rectTransform, new Vector2(0f, 95f), new Vector2(1800f, 130f));
            }
            if (headphonesText != null)
            {
                headphonesText.text = SonarStyle.Caps(Strings.Get(StringKey.HeadphonesNotice));
                headphonesText.alignment = TextAnchor.MiddleCenter;
                SonarStyle.Label(headphonesText, SonarStyle.LabelFontSize, SonarStyle.Muted);
                Place(headphonesText.rectTransform, new Vector2(0f, -35f), new Vector2(1600f, 60f));
            }

            if (startButton == null) return;
            // Clone first, then style: the clones are copies of Start.
            // Settings opens over the whole start menu (the canvas).
            var canvas = transform.parent as RectTransform;
            var settings = SettingsButton.CreateFrom(startButton, canvas);
            settingsButton = settings;
            var level = LevelChoiceButton.CreateFrom(startButton, Vector2.zero);
            levelButton = level;
            SonarStyle.StyleButton(startButton, SonarStyle.Kind.Primary, Strings.Get(StringKey.StartButton), RowButtonWidth, new Vector2(-RowPitch, RowY));
            if (level != null) SonarStyle.StyleButton(level.GetComponent<Button>(), SonarStyle.Kind.Secondary, null, RowButtonWidth, new Vector2(0f, RowY));
            if (settings != null) SonarStyle.StyleButton(settings.GetComponent<Button>(), SonarStyle.Kind.Secondary, Strings.Get(StringKey.Settings), RowButtonWidth, new Vector2(RowPitch, RowY));
            startButton.onClick.AddListener(OnStartClicked);
        }

        private static void ShowStarTotal(RectTransform parent)
        {
            int earned = 0;
            foreach (var id in LevelSession.Order) earned += LevelSession.BestStars(id);
            int possible = 3 * LevelSession.Count;
            if (possible == 0) return;
            var text = SonarStyle.MakeText(parent, "StarTotal", new Vector2(1f, 1f), new Vector2(-50f, -50f), new Vector2(300f, 50f), TextAnchor.MiddleRight);
            SonarStyle.Label(text, SonarStyle.LabelFontSize, SonarStyle.Gold);
            text.text = Strings.Format(StringKey.StarTotal, earned, possible);
            var star = SonarStyle.MakeImage(parent, "StarTotalIcon", ProceduralSprites.Star4(), SonarStyle.Gold, new Vector2(30f, 30f), Vector2.zero);
            var r = star.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(1f, 1f);
            r.anchoredPosition = new Vector2(-50f - text.preferredWidth - 0.22f * SonarStyle.LabelFontSize * text.text.Length - 28f, -50f);
        }

        private static void Place(RectTransform r, Vector2 position, Vector2 size)
        {
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = position;
            r.sizeDelta = size;
        }

        // START continues the run: the first level not yet passed (level 1
        // in a new game). Any other level is picked in the level select.
        private void OnStartClicked()
        {
            LevelSession.CurrentIndex = LevelProgress.FirstUnpassed(LevelSession.Count, LevelSession.IsPassed);
            GameBootstrap.Play();
        }
    }
}
