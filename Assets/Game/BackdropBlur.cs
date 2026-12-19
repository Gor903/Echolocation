using UnityEngine;
using UnityEngine.UI;

namespace EchoLocation.Game
{
    // Frosted-glass backdrop for the full-screen panels (pause, game over,
    // level complete). Gor (19 Dec) liked the panels but could still read the
    // game through them (level title, player, walls). Capture renders the
    // game camera once, without any UI or the player, into a small texture, blurs it on the
    // CPU and shows it opaque under the panel's own tint. So the HUD under
    // the panel is hidden, the room turns into a soft glow, and the panel
    // looks the same as before. Nothing runs per frame.
    public class BackdropBlur : MonoBehaviour
    {
        private const int Width = 192;     // blurred image width in pixels
        private const int Radius = 2;      // box blur radius, in those pixels
        private const int Passes = 3;      // 3 box passes ~ a Gaussian
        // Blurring spreads thin lit walls thin, so they get brighter again,
        // and the tint over them is lighter than the panel's old colour, so
        // the blurred room actually shows (Gor, 19 Dec: "i saw no blur" with
        // the old 0.86 tint on top).
        private const float Gain = 2.2f;
        private const float TintAlpha = 0.6f;

        private RawImage _image;
        private Image _tint;
        private Texture2D _texture;

        // Puts a backdrop under panel's content: the blurred game first, then
        // the panel's own colour as a tint on top, then the panel's children.
        public static BackdropBlur AddTo(RectTransform panel)
        {
            if (panel == null) return null;
            var existing = panel.GetComponent<BackdropBlur>();
            if (existing != null) return existing;
            var blur = panel.gameObject.AddComponent<BackdropBlur>();
            blur.Build(panel);
            return blur;
        }

        private void Build(RectTransform panel)
        {
            var bg = panel.GetComponent<Image>();
            Color tint = bg != null ? bg.color : SonarStyle.Overlay;
            // The panel keeps its Image so it still blocks clicks to the
            // game, but draws nothing itself.
            if (bg != null) bg.color = new Color(tint.r, tint.g, tint.b, 0f);

            var imageGo = new GameObject("BlurredGame", typeof(RectTransform));
            var imageRect = imageGo.GetComponent<RectTransform>();
            imageRect.SetParent(panel, false);
            imageRect.SetAsFirstSibling();
            _image = imageGo.AddComponent<RawImage>();
            _image.raycastTarget = false;
            _image.color = SonarStyle.Ground;

            var tintGo = new GameObject("Tint", typeof(RectTransform));
            var tintRect = tintGo.GetComponent<RectTransform>();
            tintRect.SetParent(panel, false);
            tintRect.SetSiblingIndex(1);
            _tint = tintGo.AddComponent<Image>();
            _tint.sprite = ProceduralSprites.White();
            _tint.color = new Color(tint.r, tint.g, tint.b, Mathf.Min(tint.a, TintAlpha));
            _tint.raycastTarget = false;

            FillScreen(panel, imageRect);
            FillScreen(panel, tintRect);
        }

        // The panel may sit inside the safe area; the backdrop should cover
        // the notch strips too, so stretch it over the whole root canvas.
        private static void FillScreen(RectTransform panel, RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var canvas = panel.GetComponentInParent<Canvas>();
            var root = canvas != null ? canvas.rootCanvas.transform as RectTransform : null;
            if (root == null || root == panel) return;
            Canvas.ForceUpdateCanvases();
            var corners = new Vector3[4];
            root.GetWorldCorners(corners);
            Vector2 min = panel.InverseTransformPoint(corners[0]);
            Vector2 max = panel.InverseTransformPoint(corners[2]);
            Rect r = panel.rect;
            rect.offsetMin = new Vector2(Mathf.Min(0f, min.x - r.xMin), Mathf.Min(0f, min.y - r.yMin));
            rect.offsetMax = new Vector2(Mathf.Max(0f, max.x - r.xMax), Mathf.Max(0f, max.y - r.yMax));
        }

        // Grabs the game as it is now. Call just before showing the panel.
        public void Capture()
        {
            var tex = Grab(Width, Radius, Passes);
            HideGameWhileShown();
            if (tex == null)
            {
                // No camera or no GPU (batch-mode tests): plain ground colour,
                // which still hides the game.
                _image.texture = null;
                _image.color = SonarStyle.Ground;
                return;
            }
            if (_texture != null) Destroy(_texture);
            _texture = tex;
            _image.texture = _texture;
            _image.color = Color.white;
        }

        // While the panel is up: the player is hidden, and the canvas draws
        // above every sprite. (With Screen Space - Camera, sprites with a
        // higher sorting order - the player star is 9 and 11 - drew on top
        // of the panel: Gor, 19 Dec, "main problem was players visibility".)
        private const int PanelSortingOrder = 100;
        private readonly System.Collections.Generic.List<Renderer> _hiddenWhileShown = new System.Collections.Generic.List<Renderer>();
        private Canvas _raisedCanvas;
        private int _oldSortingOrder;

        private void HideGameWhileShown()
        {
            foreach (var star in FindPlayers())
                foreach (var r in star.GetComponentsInChildren<Renderer>())
                    if (r.enabled) { r.enabled = false; _hiddenWhileShown.Add(r); }
            var canvas = RootCanvas();
            if (canvas != null && _raisedCanvas == null)
            {
                _raisedCanvas = canvas;
                _oldSortingOrder = canvas.sortingOrder;
                canvas.sortingOrder = Mathf.Max(canvas.sortingOrder, PanelSortingOrder);
            }
        }

        public void OnDisable()
        {
            foreach (var r in _hiddenWhileShown) if (r != null) r.enabled = true;
            _hiddenWhileShown.Clear();
            if (_raisedCanvas != null) _raisedCanvas.sortingOrder = _oldSortingOrder;
            _raisedCanvas = null;
        }

        private Canvas RootCanvas()
        {
            var canvas = GetComponentInParent<Canvas>(true);
            return canvas != null ? canvas.rootCanvas : null;
        }

        private static PlayerStar[] FindPlayers() => Object.FindObjectsByType<PlayerStar>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

        public void OnDestroy()
        {
            OnDisable();
            if (_texture != null) Destroy(_texture);
        }

        private Texture2D Grab(int width, int radius, int passes)
        {
            var cam = Camera.main;
            if (cam == null || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return null;
            if (Screen.width <= 0 || Screen.height <= 0) return null;
            int height = Mathf.Max(1, Mathf.RoundToInt(width * (float)Screen.height / Screen.width));

            // Render at a quarter of the screen, then let bilinear filtering
            // shrink it to the small size: already a mild blur, and cheap.
            int bigW = Mathf.Max(width, Screen.width / 4);
            int bigH = Mathf.Max(height, Screen.height / 4);
            var big = RenderTexture.GetTemporary(bigW, bigH, 24);
            var small = RenderTexture.GetTemporary(width, height, 0);
            big.filterMode = FilterMode.Bilinear;
            var oldTarget = cam.targetTexture;
            var oldActive = RenderTexture.active;
            Texture2D tex = null;
            // The player is left out of the picture (Gor, 19 Dec: the main
            // problem was seeing the player behind the panel).
            var hidden = new System.Collections.Generic.List<Renderer>();
            foreach (var star in FindPlayers())
                foreach (var r in star.GetComponentsInChildren<Renderer>())
                    if (r.enabled) { r.enabled = false; hidden.Add(r); }
            // The canvas is Screen Space - Camera, so the game camera draws the
            // HUD too; switch it off for this one render so the picture is
            // the room only.
            var canvas = RootCanvas();
            bool canvasWasOn = canvas != null && canvas.enabled;
            if (canvasWasOn) canvas.enabled = false;
            try
            {
                cam.targetTexture = big;
                cam.Render();
                Graphics.Blit(big, small);
                RenderTexture.active = small;
                tex = new Texture2D(width, height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                var pixels = tex.GetPixels32();
                SaveDebug(pixels, width, height, "1-captured");
                BoxBlur(pixels, width, height, radius, passes);
                Brighten(pixels, Gain);
                SaveDebug(pixels, width, height, "2-blurred");
                tex.SetPixels32(pixels);
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.filterMode = FilterMode.Bilinear;
                tex.Apply(false, true);
            }
            finally
            {
                foreach (var r in hidden) r.enabled = true;
                if (canvasWasOn) canvas.enabled = true;
                cam.targetTexture = oldTarget;
                RenderTexture.active = oldActive;
                RenderTexture.ReleaseTemporary(big);
                RenderTexture.ReleaseTemporary(small);
            }
            return tex;
        }

        public static void Brighten(Color32[] pixels, float gain)
        {
            for (int i = 0; i < pixels.Length; i++)
            {
                var c = pixels[i];
                pixels[i] = new Color32((byte)Mathf.Min(255f, c.r * gain), (byte)Mathf.Min(255f, c.g * gain), (byte)Mathf.Min(255f, c.b * gain), 255);
            }
        }

        // Editor only: writes what was captured to the artifacts folder
        // (blur-debug/), so the capture can be checked without a screenshot.
        private static void SaveDebug(Color32[] pixels, int width, int height, string name)
        {
            if (!Application.isEditor) return;
            try
            {
                var t = new Texture2D(width, height, TextureFormat.RGB24, false);
                t.SetPixels32(pixels);
                var png = t.EncodeToPNG();
                Destroy(t);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(ArtifactPaths.Dir("blur-debug"), name + ".png"), png);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("BackdropBlur debug save failed: " + e.Message);
            }
        }

        // Separable box blur, repeated: rows then columns, edges clamped.
        public static void BoxBlur(Color32[] pixels, int width, int height, int radius, int passes)
        {
            if (radius <= 0 || passes <= 0 || pixels.Length != width * height) return;
            var temp = new Color32[pixels.Length];
            for (int p = 0; p < passes; p++)
            {
                BlurLine(pixels, temp, width, height, radius, 1, width);  // rows
                BlurLine(temp, pixels, height, width, radius, width, 1);  // columns
            }
        }

        // Blurs `lines` lines of `length` pixels from src into dst. step walks
        // along a line, lineStep moves to the next line.
        private static void BlurLine(Color32[] src, Color32[] dst, int length, int lines, int radius, int step, int lineStep)
        {
            int window = 2 * radius + 1;
            for (int line = 0; line < lines; line++)
            {
                int start = line * lineStep;
                int r = 0, g = 0, b = 0;
                for (int k = -radius; k <= radius; k++)
                {
                    var c = src[start + Mathf.Clamp(k, 0, length - 1) * step];
                    r += c.r; g += c.g; b += c.b;
                }
                for (int i = 0; i < length; i++)
                {
                    dst[start + i * step] = new Color32((byte)(r / window), (byte)(g / window), (byte)(b / window), 255);
                    var add = src[start + Mathf.Min(i + radius + 1, length - 1) * step];
                    var drop = src[start + Mathf.Max(i - radius, 0) * step];
                    r += add.r - drop.r; g += add.g - drop.g; b += add.b - drop.b;
                }
            }
        }
    }
}
