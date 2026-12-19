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
    // Forty levels to a page; < and > at the sides turn pages once packs
    // were downloaded. MORE LEVELS (top right, always there) downloads any
    // new packs (CloudLevels), or shows the packs to come and how to unlock
    // the next one (PackOfferPanel).
    //
    // Built at runtime over the start menu (no scene of its own); BACK
    // closes it again.
    public class LevelSelect : MonoBehaviour
    {
        public const int Columns = 10;
        public const int PageSize = 40;
        private const float ArrowX = 905f;
        private const float TileSize = 140f;
        private const float PitchX = 170f;
        private const float PitchY = 165f;
        private const float TopRowY = 210f;

        public Button backButton;
        public Button[] tiles;
        public Button prevButton;
        public Button nextButton;
        public Button moreButton;
        public int Page { get; private set; }

        private System.Action _onClose;
        private RectTransform _canvas;
        private Button _template;
        private Text _title;

        public static int PageCount => Mathf.Max(1, (LevelSession.Count + PageSize - 1) / PageSize);

        public static LevelSelect Open(RectTransform canvas, Button template, System.Action onClose, int page = -1)
        {
            if (canvas == null || template == null) return null;
            var rect = SonarStyle.MakePanel(canvas, "LevelSelect", SonarStyle.Ground);
            var select = rect.gameObject.AddComponent<LevelSelect>();
            select._onClose = onClose;
            select._canvas = canvas;
            select._template = template;
            select.Build(rect, template);
            // Start on the page of the chosen level.
            select.ShowPage(page >= 0 ? page : LevelSession.CurrentIndex / PageSize);
            return select;
        }

        private void Build(RectTransform rect, Button template)
        {
            SonarStyle.Rings(rect, new Vector2(0f, 0f), 6, 91f, 0.08f);

            var title = SonarStyle.MakeText(rect, "Title", new Vector2(0.5f, 0.5f), new Vector2(0f, 345f), new Vector2(1000f, 90f));
            title.text = SonarStyle.Caps(Strings.Get(StringKey.ChooseLevel));
            title.alignment = TextAnchor.MiddleCenter;
            SonarStyle.Title(title, 48, SonarStyle.Ink);
            _title = title;

            backButton = Clone(template, rect, "BackButton");
            SonarStyle.StyleButton(backButton, SonarStyle.Kind.Plain, Strings.Get(StringKey.Back), 240f, new Vector2(-760f, 345f));
            backButton.onClick.AddListener(Close);

            int count = LevelSession.Count;
            tiles = new Button[count];
            for (int i = 0; i < count; i++)
            {
                int slot = i % PageSize;
                int row = slot / Columns, col = slot % Columns;
                var position = new Vector2((col - (Columns - 1) * 0.5f) * PitchX, TopRowY - row * PitchY);
                tiles[i] = MakeTile(rect, template, i, LevelSession.StateOf(i), position);
            }

            float arrowY = TopRowY - 1.5f * PitchY;
            prevButton = Clone(template, rect, "PrevPage");
            SonarStyle.StyleButton(prevButton, SonarStyle.Kind.Plain, Strings.Get(StringKey.PagePrev), 90f, new Vector2(-ArrowX, arrowY));
            prevButton.onClick.AddListener(() => ShowPage(Page - 1));
            nextButton = Clone(template, rect, "NextPage");
            SonarStyle.StyleButton(nextButton, SonarStyle.Kind.Plain, Strings.Get(StringKey.PageNext), 90f, new Vector2(ArrowX, arrowY));
            nextButton.onClick.AddListener(() => ShowPage(Page + 1));

            moreButton = Clone(template, rect, "MoreLevels");
            SonarStyle.StyleButton(moreButton, SonarStyle.Kind.Primary, Strings.Get(StringKey.MoreLevels), 400f, new Vector2(700f, 345f));
            moreButton.onClick.AddListener(LoadMore);
        }

        public void ShowPage(int page)
        {
            Page = Mathf.Clamp(page, 0, PageCount - 1);
            for (int i = 0; i < tiles.Length; i++) tiles[i].gameObject.SetActive(i / PageSize == Page);
            prevButton.gameObject.SetActive(Page > 0);
            nextButton.gameObject.SetActive(Page < PageCount - 1);
            if (_title != null)
            {
                string text = Strings.Get(StringKey.ChooseLevel);
                if (PageCount > 1)
                    text += $"  {Page * PageSize + 1}-{Mathf.Min(LevelSession.Count, (Page + 1) * PageSize)}";
                _title.text = SonarStyle.Caps(text);
            }
        }

        // MORE LEVELS: download the next pack, then reopen on its first page.
        private void LoadMore()
        {
            if (CloudLevels.Busy) return;
            if (!ConnectionPrompt.HasInternet)
            {
                SetMoreLabel(StringKey.MoreLevels);
                ConnectionPrompt.Show(transform as RectTransform, _template, LoadMore);
                return;
            }
            SetMoreLabel(StringKey.LoadingLevels);
            int firstNew = LevelSession.Count;
            CloudLevels.Fetch(true, (outcome, added) =>
            {
                if (this == null) return; // closed while loading
                if (outcome == CloudLevels.Outcome.Added)
                {
                    Reopen(firstNew);
                    return;
                }
                if (outcome == CloudLevels.Outcome.Offline)
                {
                    SetMoreLabel(StringKey.MoreLevels);
                    ConnectionPrompt.Show(transform as RectTransform, _template, LoadMore);
                    return;
                }
                if (outcome == CloudLevels.Outcome.Locked)
                {
                    SetMoreLabel(StringKey.MoreLevels);
                    PackOfferPanel.Show(transform as RectTransform, _template, Reopen);
                    return;
                }
                SetMoreLabel(MessageFor(outcome));
            });
        }

        // Rebuilt with the new levels, on the page of the first new one.
        private void Reopen(int firstNew)
        {
            if (this == null) return;
            var canvas = _canvas;
            var template = _template;
            var onClose = _onClose;
            _onClose = null;
            Destroy(gameObject);
            Open(canvas, template, onClose, firstNew / PageSize);
        }

        public static StringKey MessageFor(CloudLevels.Outcome outcome)
        {
            switch (outcome)
            {
                case CloudLevels.Outcome.Offline: return StringKey.NoConnection;
                case CloudLevels.Outcome.NeedsUpdate: return StringKey.NeedsGameUpdate;
                case CloudLevels.Outcome.Added: return StringKey.MoreLevels;
                default: return StringKey.NoNewLevels;
            }
        }

        private void SetMoreLabel(StringKey key)
        {
            var label = moreButton != null ? moreButton.GetComponentInChildren<Text>(true) : null;
            if (label != null) label.text = SonarStyle.Caps(Strings.Get(key));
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
