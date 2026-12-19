using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using EchoLocation.Core;

namespace EchoLocation.Game
{
    // The box MORE LEVELS opens when the next pack isn't free (Gor, 19 Dec):
    // one line per pack still to come ("LEVELS 41-80 · EARLY ACCESS · FREE
    // WITH AN AD IN 5 DAYS"), and for the next pack its button: BUY $0.99 in
    // early access, WATCH AD after it. Unlocking downloads the pack at once
    // and hands its first level index to `onInstalled`.
    public class PackOfferPanel : MonoBehaviour
    {
        private const int MaxLines = 3;
        private const float LinePitch = 62f;

        public Button actionButton;
        public Button closeButton;
        public Button restoreButton;

        private CloudPack _next;
        private PackState _state;
        private Action<int> _onInstalled;
        private Button _template;
        private Text _message;
        private Text _actionLabel;
        private readonly List<Text> _lines = new List<Text>();
        private bool _busy;

        public static PackOfferPanel Show(RectTransform parent, Button template, Action<int> onInstalled)
        {
            if (parent == null || template == null) return null;
            var existing = parent.GetComponentInChildren<PackOfferPanel>();
            if (existing != null) return existing;

            var rect = SonarStyle.MakePanel(parent, "PackOffer", SonarStyle.Overlay);
            var panel = rect.gameObject.AddComponent<PackOfferPanel>();
            panel._onInstalled = onInstalled;
            panel._template = template;
            panel.Build(rect);
            Monetization.Purchases.Changed += panel.Refresh;
            return panel;
        }

        private void OnDestroy()
        {
            if (_template != null) Monetization.Purchases.Changed -= Refresh;
        }

        private void Build(RectTransform rect)
        {
            var box = SonarStyle.MakeImage(rect, "Box", ProceduralSprites.Frame(0.08f), SonarStyle.Line, new Vector2(1400f, 700f), Vector2.zero);
            box.type = Image.Type.Sliced;

            var title = SonarStyle.MakeText(rect, "Title", new Vector2(0.5f, 0.5f), new Vector2(0f, 270f), new Vector2(1300f, 80f));
            SonarStyle.Title(title, 48, SonarStyle.Ink);
            title.text = SonarStyle.Caps(Strings.Get(StringKey.MoreLevels));

            for (int i = 0; i < MaxLines; i++)
            {
                var line = SonarStyle.MakeText(rect, $"Pack{i}", new Vector2(0.5f, 0.5f), new Vector2(0f, 170f - i * LinePitch), new Vector2(1300f, 56f));
                SonarStyle.Label(line, SonarStyle.LabelFontSize, i == 0 ? SonarStyle.Ink : SonarStyle.Muted);
                _lines.Add(line);
            }

            _message = SonarStyle.MakeText(rect, "Message", new Vector2(0.5f, 0.5f), new Vector2(0f, -30f), new Vector2(1300f, 56f));
            SonarStyle.Label(_message, SonarStyle.LabelFontSize, SonarStyle.Gold);

            actionButton = Clone(_template, rect, "PackAction");
            SonarStyle.StyleButton(actionButton, SonarStyle.Kind.Primary, Strings.Get(StringKey.WatchAd), 520f, new Vector2(0f, -140f));
            _actionLabel = actionButton.GetComponentInChildren<Text>(true);
            actionButton.onClick.AddListener(OnAction);

            closeButton = Clone(_template, rect, "Close");
            SonarStyle.StyleButton(closeButton, SonarStyle.Kind.Secondary, Strings.Get(StringKey.Close), 260f, new Vector2(Monetization.Purchases.NeedsRestoreButton ? 260f : 0f, -265f));
            closeButton.onClick.AddListener(() => Destroy(gameObject));

            if (Monetization.Purchases.NeedsRestoreButton)
            {
                restoreButton = Clone(_template, rect, "Restore");
                SonarStyle.StyleButton(restoreButton, SonarStyle.Kind.Plain, Strings.Get(StringKey.RestorePurchases), 520f, new Vector2(-200f, -265f));
                restoreButton.onClick.AddListener(OnRestore);
            }

            Refresh();
        }

        // Rebuilds the lines and the button from the pack list, the server's
        // clock and what the player owns (also when a purchase comes through).
        public void Refresh()
        {
            if (this == null || _busy) return;
            var packs = CloudLevels.NotInstalled();
            int levelsBefore = LevelSession.Count;
            for (int i = 0; i < _lines.Count; i++)
            {
                if (i >= packs.Count)
                {
                    _lines[i].text = "";
                    continue;
                }
                var pack = packs[i];
                var state = CloudLevels.StateOf(pack);
                string status = i == 0 || state == PackState.Upcoming ? StatusText(pack, state) : Strings.Get(StringKey.PackAfterPrevious);
                _lines[i].text = SonarStyle.Caps(Strings.Format(StringKey.PackLevels, PackAccess.RangeLabel(levelsBefore, pack)) + " · " + status);
                levelsBefore += Math.Max(pack.Levels.Count, pack.Size);
            }

            _next = packs.Count > 0 ? packs[0] : null;
            _state = _next != null ? CloudLevels.StateOf(_next) : PackState.Upcoming;
            switch (_state)
            {
                case PackState.EarlyAccess:
                    string price = Monetization.Purchases.PriceOf(_next.Product);
                    SetAction(price != null ? Strings.Format(StringKey.BuyPack, price) : Strings.Get(StringKey.BuyPackNoPrice));
                    break;
                case PackState.AdUnlock:
                    SetAction(Strings.Get(StringKey.WatchAd));
                    break;
                case PackState.Free:
                case PackState.Owned:
                    SetAction(Strings.Get(StringKey.MoreLevels));
                    break;
                default:
                    actionButton.gameObject.SetActive(false);
                    break;
            }
        }

        public static string StatusText(CloudPack pack, PackState state)
        {
            switch (state)
            {
                case PackState.Upcoming:
                    return pack.Release.HasValue && pack.Release.Value > CloudLevels.ServerNowUtc
                        ? Strings.Format(StringKey.PackComingOn, pack.Release.Value.ToString("d MMM", CultureInfo.InvariantCulture))
                        : Strings.Get(StringKey.PackComingSoon);
                case PackState.EarlyAccess:
                    int days = PackAccess.DaysUntil(PackAccess.AdUnlockFrom(pack), CloudLevels.ServerNowUtc);
                    return days <= 1 ? Strings.Get(StringKey.PackEarlyAccessLastDay) : Strings.Format(StringKey.PackEarlyAccess, days);
                case PackState.AdUnlock:
                    return Strings.Get(StringKey.PackFreeWithAd);
                default:
                    return Strings.Get(StringKey.PackFree);
            }
        }

        private void SetAction(string label)
        {
            actionButton.gameObject.SetActive(true);
            if (_actionLabel != null) _actionLabel.text = SonarStyle.Caps(label);
        }

        private void SetMessage(StringKey key) => _message.text = SonarStyle.Caps(Strings.Get(key));

        private void OnAction()
        {
            if (_busy || _next == null) return;
            _message.text = "";
            var pack = _next;
            switch (_state)
            {
                case PackState.EarlyAccess:
                    _busy = true;
                    Monetization.Purchases.Buy(pack.Product, outcome =>
                    {
                        _busy = false;
                        if (this == null) return;
                        switch (outcome)
                        {
                            case PurchaseOutcome.Bought: Install(); return;
                            case PurchaseOutcome.Pending: SetMessage(StringKey.PurchasePending); break;
                            case PurchaseOutcome.Unavailable: SetMessage(StringKey.StoreUnavailable); break;
                            case PurchaseOutcome.Failed: SetMessage(StringKey.PurchaseFailed); break;
                        }
                        Refresh();
                    });
                    break;
                case PackState.AdUnlock:
                    _busy = true;
                    Monetization.Ads.ShowRewarded(RewardedPlacement.UnlockPack, earned =>
                    {
                        _busy = false;
                        if (earned) PackOwnership.GrantPack(pack.Id);
                        if (this == null) return;
                        if (earned) Install();
                        else SetMessage(StringKey.AdNotReady);
                    });
                    break;
                case PackState.Free:
                case PackState.Owned:
                    Install();
                    break;
            }
        }

        private void Install()
        {
            if (!ConnectionPrompt.HasInternet)
            {
                ConnectionPrompt.Show(transform as RectTransform, _template, Install);
                return;
            }
            _busy = true;
            SetAction(Strings.Get(StringKey.LoadingLevels));
            int firstNew = LevelSession.Count;
            CloudLevels.Fetch(true, (outcome, added) =>
            {
                _busy = false;
                if (this == null) return;
                if (outcome == CloudLevels.Outcome.Added)
                {
                    var done = _onInstalled;
                    Destroy(gameObject);
                    done?.Invoke(firstNew);
                    return;
                }
                if (outcome == CloudLevels.Outcome.Offline)
                {
                    Refresh();
                    ConnectionPrompt.Show(transform as RectTransform, _template, Install);
                    return;
                }
                // Unlocked, but the download failed: it stays unlocked, so a retry needs no new ad or purchase.
                SetMessage(LevelSelect.MessageFor(outcome));
                Refresh();
            });
        }

        private void OnRestore()
        {
            if (_busy) return;
            _busy = true;
            Monetization.Purchases.Restore(ok =>
            {
                _busy = false;
                if (this == null) return;
                SetMessage(ok ? StringKey.PurchasesRestored : StringKey.StoreUnavailable);
                Refresh();
            });
        }

        private static Button Clone(Button template, RectTransform parent, string name)
        {
            var go = Instantiate(template.gameObject, parent, false);
            go.name = name;
            go.SetActive(true);
            SettingsScreen.StripMenuBehaviour(go);
            var button = go.GetComponent<Button>();
            button.interactable = true;
            button.onClick.RemoveAllListeners();
            return button;
        }
    }
}
