using System;
using UnityEngine;
using UnityEngine.UI;

namespace EchoLocation.Game
{
    // Gor (18 Dec): when the player taps MORE LEVELS without internet, a
    // small box reminds them to connect: NO CONNECTION / "Turn on Wi-Fi or
    // mobile data to download new levels", with TRY AGAIN and OK.
    public class ConnectionPrompt : MonoBehaviour
    {
        public Button retryButton;
        public Button okButton;

        public static bool HasInternet => Application.internetReachability != NetworkReachability.NotReachable;

        // `template` is any menu button to copy; `retry` runs after the box
        // closes from TRY AGAIN.
        public static ConnectionPrompt Show(RectTransform parent, Button template, Action retry)
        {
            if (parent == null) return null;
            var existing = parent.GetComponentInChildren<ConnectionPrompt>();
            if (existing != null) return existing;

            var rect = SonarStyle.MakePanel(parent, "ConnectionPrompt", SonarStyle.Overlay);
            var prompt = rect.gameObject.AddComponent<ConnectionPrompt>();

            // The box itself: a framed square in the middle.
            var box = SonarStyle.MakeImage(rect, "Box", ProceduralSprites.Frame(0.08f), SonarStyle.Line, new Vector2(1000f, 460f), new Vector2(0f, 0f));
            box.type = Image.Type.Sliced;

            var title = SonarStyle.MakeText(rect, "Title", new Vector2(0.5f, 0.5f), new Vector2(0f, 135f), new Vector2(950f, 80f));
            SonarStyle.Title(title, 48, SonarStyle.Ink);
            title.text = SonarStyle.Caps(Strings.Get(StringKey.NoConnection));

            var body = SonarStyle.MakeText(rect, "Body", new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(950f, 90f));
            SonarStyle.Label(body, SonarStyle.LabelFontSize, SonarStyle.Muted);
            body.text = SonarStyle.Caps(Strings.Get(StringKey.ConnectToDownload));

            if (template != null)
            {
                prompt.retryButton = Clone(template, rect, "TryAgain");
                SonarStyle.StyleButton(prompt.retryButton, SonarStyle.Kind.Primary, Strings.Get(StringKey.TryAgain), 400f, new Vector2(-170f, -110f));
                prompt.retryButton.onClick.AddListener(() =>
                {
                    Destroy(prompt.gameObject);
                    retry?.Invoke();
                });
                prompt.okButton = Clone(template, rect, "Ok");
                SonarStyle.StyleButton(prompt.okButton, SonarStyle.Kind.Secondary, Strings.Get(StringKey.Ok), 220f, new Vector2(200f, -110f));
                prompt.okButton.onClick.AddListener(() => Destroy(prompt.gameObject));
            }
            return prompt;
        }

        private static Button Clone(Button template, RectTransform parent, string name)
        {
            var go = Instantiate(template.gameObject, parent, false);
            go.name = name;
            go.SetActive(true);
            // The template may carry the LEVEL / SOUND buttons' own behaviour.
            var choice = go.GetComponent<LevelChoiceButton>();
            if (choice != null) Destroy(choice);
            var sound = go.GetComponent<SoundChoiceButton>();
            if (sound != null) Destroy(sound);
            var button = go.GetComponent<Button>();
            button.interactable = true;
            button.onClick.RemoveAllListeners();
            return button;
        }
    }
}
