using UnityEngine;
using UnityEngine.UI;

namespace EchoLocation.Game
{
    // A small line at the top of the start menu: CONNECTED (cyan) or
    // NO CONNECTION (dim), checked once a second (Gor, 18 Dec).
    public class ConnectionLabel : MonoBehaviour
    {
        private Text _text;
        private float _nextCheck;
        private int _shown = -1;

        public static ConnectionLabel Build(RectTransform parent)
        {
            var text = SonarStyle.MakeText(parent, "ConnectionLabel", new Vector2(0f, 1f), new Vector2(50f, -50f), new Vector2(500f, 50f), TextAnchor.MiddleLeft);
            var r = text.rectTransform;
            r.pivot = new Vector2(0f, 0.5f);
            SonarStyle.Label(text, SonarStyle.LabelFontSize, SonarStyle.Muted);
            var label = text.gameObject.AddComponent<ConnectionLabel>();
            label._text = text;
            label.Refresh();
            return label;
        }

        public bool Online => _shown == 1;

        private void Update()
        {
            if (Time.unscaledTime < _nextCheck) return;
            Refresh();
        }

        private void Refresh()
        {
            _nextCheck = Time.unscaledTime + 1f;
            int online = ConnectionPrompt.HasInternet ? 1 : 0;
            if (online == _shown || _text == null) return;
            _shown = online;
            _text.text = SonarStyle.Caps(Strings.Get(online == 1 ? StringKey.Connected : StringKey.NoConnection));
            _text.color = online == 1 ? SonarStyle.Echo : SonarStyle.Muted;
        }
    }
}
