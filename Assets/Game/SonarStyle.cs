using UnityEngine;
using UnityEngine.UI;

namespace EchoLocation.Game
{
    // The "Sonar" UI look Gor picked on 17 Dec (design canvas
    // "Echolocation screens and button styles", option A): near-black
    // ground, thin cyan outlines with square corners, spaced capitals in
    // JetBrains Mono, titles in Space Grotesk. Every screen calls into here
    // so the look lives in one place. Sizes are canvas units on the
    // 1920-wide reference canvas.
    public static class SonarStyle
    {
        public static readonly Color Ground = Rgb(0x04070B);
        public static readonly Color Ink = Rgb(0xE6F7FB);
        public static readonly Color Echo = Rgb(0x3FE0F0);
        public static readonly Color Red = Rgb(0xFF5A69);
        public static readonly Color Gold = Rgb(0xFFD36B);
        public static readonly Color Muted = Rgb(0x8FA6AD);
        public static readonly Color Line = new Color(Ink.r, Ink.g, Ink.b, 0.35f);
        public static readonly Color RedGround = new Color(26f / 255f, 4f / 255f, 8f / 255f, 0.88f);
        public static readonly Color Overlay = new Color(Ground.r, Ground.g, Ground.b, 0.86f);

        public const int ButtonFontSize = 30;
        public const int LabelFontSize = 27;
        public const float ButtonHeight = 105f;
        public const float ButtonSpacing = 0.2f;
        public const float LabelSpacing = 0.22f;
        public const float TitleSpacing = 0.38f;

        public enum Kind { Primary, Secondary, Plain, Danger }

        private static Font _mono;
        private static Font _title;

        public static Font Mono => _mono != null ? _mono : (_mono = LoadFont("Fonts/JetBrainsMono-Medium"));
        public static Font TitleFont => _title != null ? _title : (_title = LoadFont("Fonts/SpaceGrotesk-Medium"));

        public static string Caps(string s) => s == null ? null : s.ToUpperInvariant();

        // Small spaced capitals: HUD lines, captions, button labels.
        public static void Label(Text t, int size, Color color, float spacing = LabelSpacing)
        {
            if (t == null) return;
            t.font = Mono;
            t.fontSize = size;
            t.color = color;
            t.fontStyle = FontStyle.Normal;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            Spacing(t, spacing);
        }

        // Big wide titles: ECHOLOCATION, PAUSED, LEVEL COMPLETE.
        public static void Title(Text t, int size, Color color, float spacing = TitleSpacing)
        {
            if (t == null) return;
            t.font = TitleFont;
            t.fontSize = size;
            t.color = color;
            t.fontStyle = FontStyle.Normal;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            Spacing(t, spacing);
        }

        public static void Spacing(Text t, float spacing)
        {
            var effect = t.GetComponent<UiLetterSpacing>();
            if (effect == null) effect = t.gameObject.AddComponent<UiLetterSpacing>();
            effect.Spacing = spacing;
        }

        public static Text MakeText(RectTransform parent, string name, Vector2 anchor, Vector2 position, Vector2 size,
            TextAnchor alignment = TextAnchor.MiddleCenter)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = new Vector2(alignment == TextAnchor.MiddleLeft || alignment == TextAnchor.UpperLeft ? 0f
                : alignment == TextAnchor.MiddleRight || alignment == TextAnchor.UpperRight ? 1f : 0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var text = go.AddComponent<Text>();
            text.font = Mono;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        public static Image MakeImage(Transform parent, string name, Sprite sprite, Color color, Vector2 size, Vector2 position)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        // A full-screen tinted panel on top of everything under parent.
        public static RectTransform MakePanel(RectTransform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var bg = go.AddComponent<Image>();
            bg.sprite = ProceduralSprites.White();
            bg.color = color;
            rect.SetAsLastSibling();
            return rect;
        }

        // Restyles a menu button (Image + child Text) in place: the frame,
        // the pressed look (the frame fills in), the label, the size and
        // the position (centre-anchored).
        public static void StyleButton(Button button, Kind kind, string label, float width, Vector2 position)
        {
            if (button == null) return;
            var rect = button.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(width, ButtonHeight);
            rect.anchoredPosition = position;

            Color line = kind == Kind.Primary ? Echo : kind == Kind.Danger ? Red : Line;
            Color ink = kind == Kind.Primary ? Echo : kind == Kind.Danger ? Red : kind == Kind.Secondary ? Ink : Muted;

            var img = button.GetComponent<Image>();
            if (kind == Kind.Plain)
            {
                // No frame; a faint box shows only while pressed.
                if (img != null)
                {
                    img.sprite = ProceduralSprites.White();
                    img.type = Image.Type.Simple;
                    img.color = Color.white;
                }
                // Colours first, then the transition: each setter starts a
                // fade to the current state's colour, and with the old
                // colours that fade showed the full white box for a moment:
                // a fresh BACK button blinked as if pressed (Gor, 19 Dec).
                var colors = button.colors;
                colors.normalColor = new Color(1f, 1f, 1f, 0f);
                colors.highlightedColor = new Color(1f, 1f, 1f, 0f);
                colors.selectedColor = new Color(1f, 1f, 1f, 0f);
                colors.pressedColor = new Color(1f, 1f, 1f, 0.12f);
                colors.colorMultiplier = 1f;
                colors.fadeDuration = 0.05f;
                button.colors = colors;
                button.transition = Selectable.Transition.ColorTint;
                SnapTint(img, colors.normalColor);
            }
            else
            {
                bool filled = kind == Kind.Primary || kind == Kind.Danger;
                if (img != null)
                {
                    img.sprite = ProceduralSprites.Frame(filled ? 0.08f : 0f);
                    img.type = Image.Type.Sliced;
                    img.color = line;
                }
                // Pressed: the frame fills in.
                button.transition = Selectable.Transition.SpriteSwap;
                button.spriteState = new SpriteState { pressedSprite = ProceduralSprites.Frame(0.3f) };
                // A copy of a Plain button may still carry its clear tint.
                SnapTint(img, Color.white);
            }

            var text = button.GetComponentInChildren<Text>(true);
            if (text != null)
            {
                var tr = text.rectTransform;
                tr.anchorMin = Vector2.zero;
                tr.anchorMax = Vector2.one;
                tr.offsetMin = Vector2.zero;
                tr.offsetMax = Vector2.zero;
                text.alignment = TextAnchor.MiddleCenter;
                Label(text, ButtonFontSize, ink, ButtonSpacing);
                if (label != null) text.text = Caps(label);
            }
        }

        // Sets a button's tint at once and stops any fade still running
        // towards another colour (CrossFadeColor to the colour it already
        // has just stops the fade).
        private static void SnapTint(Image img, Color tint)
        {
            if (img == null) return;
            img.canvasRenderer.SetColor(tint);
            img.CrossFadeColor(tint, 0f, true, true);
        }

        // Three four-pointed stars in a row, gold for earned, faint for not.
        public static void Stars(Transform parent, Vector2 centre, int earned, float size, float pitch)
        {
            for (int i = 0; i < 3; i++)
            {
                MakeImage(parent, $"Star{i + 1}", ProceduralSprites.Star4(),
                    i < earned ? Gold : new Color(Ink.r, Ink.g, Ink.b, 0.22f),
                    new Vector2(size, size), centre + new Vector2((i - 1) * pitch, 0f));
            }
        }

        // Faint concentric rings, like a sonar ping, behind a title.
        public static void Rings(Transform parent, Vector2 centre, int count, float step, float alpha)
        {
            for (int i = count - 1; i >= 0; i--)
            {
                float d = step * 2f * (i + 1);
                var img = MakeImage(parent, $"Ring{i + 1}", ProceduralSprites.Ring(2.5f / (d * 0.5f), 0f), new Color(Echo.r, Echo.g, Echo.b,
                    alpha * (1f - i / (count + 1f))), new Vector2(d, d), centre);
                img.transform.SetAsFirstSibling();
            }
        }

        // The in-game controls: dashed joystick ring with a cyan knob, the
        // cyan wave button, a square pause button.
        public static void TouchControls(RectTransform joystick, RectTransform knob, GameObject voice, GameObject pause)
        {
            var bg = joystick != null ? joystick.GetComponent<Image>() : null;
            if (bg != null)
            {
                bg.sprite = ProceduralSprites.Ring(0.012f, 0f, 40);
                bg.color = new Color(Ink.r, Ink.g, Ink.b, 0.3f);
            }
            var k = knob != null ? knob.GetComponent<Image>() : null;
            if (k != null)
            {
                k.sprite = ProceduralSprites.Ring(0.06f, 0.14f);
                k.color = Echo;
            }
            if (voice != null)
            {
                var rect = voice.GetComponent<RectTransform>();
                rect.sizeDelta = new Vector2(200f, 200f);
                HideChildTexts(voice);
                var v = voice.GetComponent<Image>();
                if (v != null)
                {
                    v.sprite = ProceduralSprites.Ring(0.03f, 0.08f);
                    v.color = Echo;
                }
                var glow = MakeImage(voice.transform, "Glow", ProceduralSprites.SoftGlow(), new Color(Echo.r, Echo.g, Echo.b, 0.3f), new Vector2(300f, 300f), Vector2.zero);
                glow.transform.SetAsFirstSibling();
                MakeImage(voice.transform, "InnerRing", ProceduralSprites.Ring(0.02f, 0f), new Color(Echo.r, Echo.g, Echo.b, 0.35f), new Vector2(160f, 160f), Vector2.zero);
                MakeImage(voice.transform, "WaveIcon", ProceduralSprites.WaveIcon(), Echo, new Vector2(72f, 72f), Vector2.zero);
            }
            if (pause != null)
            {
                var rect = pause.GetComponent<RectTransform>();
                rect.sizeDelta = new Vector2(96f, 96f);
                rect.anchoredPosition = new Vector2(-72f, -72f);
                HideChildTexts(pause);
                var p = pause.GetComponent<Image>();
                if (p != null)
                {
                    p.sprite = ProceduralSprites.Frame(0f);
                    p.type = Image.Type.Sliced;
                    p.color = Line;
                }
                MakeImage(pause.transform, "PauseIcon", ProceduralSprites.PauseIcon(), Ink, new Vector2(40f, 40f), Vector2.zero);
            }
        }

        private static void HideChildTexts(GameObject go)
        {
            foreach (var t in go.GetComponentsInChildren<Text>(true)) t.enabled = false;
        }

        private static Font LoadFont(string path)
        {
            var f = Resources.Load<Font>(path);
            return f != null ? f : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private static Color Rgb(int hex) =>
            new Color(((hex >> 16) & 0xFF) / 255f, ((hex >> 8) & 0xFF) / 255f, (hex & 0xFF) / 255f, 1f);
    }
}
