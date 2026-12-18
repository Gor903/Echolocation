using UnityEngine;
using UnityEngine.UI;
using EchoLocation.Core;

namespace EchoLocation.Game
{
    // The level select screen, opened from the start menu's LEVEL button.
    // All levels in a grid, ten to a row (one row per pack):
    //  - passed levels: white frame, the number and the best stars in gold;
    //  - the next level to play: cyan frame, no stars yet;
    //  - locked levels: dim frame, dim number and a padlock; not tappable.
    // Tapping a passed or open level plays it at once.
    //
    // Built at runtime over the start menu (no scene of its own); BACK
    // closes it again.
    public class LevelSelect : MonoBehaviour
    {
        public const int Columns = 10;
        private const float TileSize = 140f;
        private const float PitchX = 170f;
        private const float PitchY = 165f;
        private const float TopRowY = 210f;

        public Button backButton;
        public Button[] tiles;

        private System.Action _onClose;

        public static LevelSelect Open(RectTransform canvas, Button template, System.Action onClose)
        {
            if (canvas == null || template == null) return null;
            var rect = SonarStyle.MakePanel(canvas, "LevelSelect", SonarStyle.Ground);
            var select = rect.gameObject.AddComponent<LevelSelect>();
            select._onClose = onClose;
            select.Build(rect, template);
            return select;
        }

        private void Build(RectTransform rect, Button template)
        {
            SonarStyle.Rings(rect, new Vector2(0f, 0f), 6, 91f, 0.08f);

            var title = SonarStyle.MakeText(rect, "Title", new Vector2(0.5f, 0.5f), new Vector2(0f, 345f), new Vector2(1200f, 90f));
            title.text = SonarStyle.Caps(Strings.Get(StringKey.ChooseLevel));
            title.alignment = TextAnchor.MiddleCenter;
            SonarStyle.Title(title, 48, SonarStyle.Ink);

            backButton = Clone(template, rect, "BackButton");
            SonarStyle.StyleButton(backButton, SonarStyle.Kind.Plain, Strings.Get(StringKey.Back), 240f, new Vector2(-760f, 345f));
            backButton.onClick.AddListener(Close);

            int count = LevelSession.Count;
            tiles = new Button[count];
            for (int i = 0; i < count; i++)
            {
                int row = i / Columns, col = i % Columns;
                var position = new Vector2((col - (Columns - 1) * 0.5f) * PitchX, TopRowY - row * PitchY);
                tiles[i] = MakeTile(rect, template, i, LevelSession.StateOf(i), position);
            }
        }

        private Button MakeTile(RectTransform parent, Button template, int index, LevelState state, Vector2 position)
        {
            var button = Clone(template, parent, $"Level{index + 1:00}");
            var kind = state == LevelState.Open ? SonarStyle.Kind.Primary : SonarStyle.Kind.Secondary;
            SonarStyle.StyleButton(button, kind, Strings.Format(StringKey.LevelTileNumber, index + 1), TileSize, position);
            var rect = button.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(TileSize, TileSize);

            var label = button.GetComponentInChildren<Text>(true);
            if (label != null)
            {
                label.fontSize = 40;
                // Number in the upper part; stars or the lock go below it.
                label.rectTransform.offsetMin = new Vector2(0f, 46f);
                label.rectTransform.offsetMax = new Vector2(0f, -6f);
            }

            switch (state)
            {
                case LevelState.Passed:
                    SonarStyle.Stars(rect, new Vector2(0f, -36f), LevelSession.BestStars(LevelSession.Order[index]), 30f, 36f);
                    break;
                case LevelState.Locked:
                    var img = button.GetComponent<Image>();
                    if (img != null) img.color = new Color(SonarStyle.Ink.r, SonarStyle.Ink.g, SonarStyle.Ink.b, 0.12f);
                    if (label != null) label.color = new Color(SonarStyle.Muted.r, SonarStyle.Muted.g, SonarStyle.Muted.b, 0.45f);
                    SonarStyle.MakeImage(rect, "Lock", ProceduralSprites.LockIcon(),
                        new Color(SonarStyle.Muted.r, SonarStyle.Muted.g, SonarStyle.Muted.b, 0.55f), new Vector2(28f, 28f), new Vector2(0f, -36f));
                    // Not tappable, and no pressed look.
                    button.interactable = false;
                    button.transition = Selectable.Transition.None;
                    break;
            }

            if (state != LevelState.Locked)
            {
                int i = index;
                button.onClick.AddListener(() => Play(i));
            }
            return button;
        }

        private static Button Clone(Button template, RectTransform parent, string name)
        {
            var go = Instantiate(template.gameObject, parent, false);
            go.name = name;
            go.SetActive(true);
            // The template may carry the LEVEL button's own behaviour.
            var choice = go.GetComponent<LevelChoiceButton>();
            if (choice != null) Destroy(choice);
            var button = go.GetComponent<Button>();
            button.onClick.RemoveAllListeners();
            return button;
        }

        private static void Play(int index)
        {
            LevelSession.CurrentIndex = index;
            GameBootstrap.Play();
        }

        public void Close()
        {
            _onClose?.Invoke();
            Destroy(gameObject);
        }
    }
}
