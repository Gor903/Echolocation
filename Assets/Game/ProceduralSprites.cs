using UnityEngine;

namespace EchoLocation.Game
{
    // Every sprite is generated at boot rather than imported, so there is no
    // binary art asset to commit for a black-and-white MVP.
    public static class ProceduralSprites
    {
        private static Sprite _circle;
        private static Sprite _softDot;
        private static Sprite _softGlow;
        private static Sprite _squareFrame;
        private static Sprite _squareGlow;
        private static Sprite _star;
        private static Sprite _white;

        public static Sprite Circle(Color color)
        {
            if (_circle == null)
            {
                _circle = MakeCircleSprite(64, Color.white);
            }
            return _circle;
        }

        // The player's bright core: a solid disc with a slightly feathered
        // rim so it reads as a point of light rather than a hard-edged coin.
        // 1 world unit across; PlayerStar scales it to size.
        public static Sprite SoftDot()
        {
            if (_softDot != null) return _softDot;
            _softDot = MakeRadialSprite(64, r =>
            {
                const float solid = 0.75f;
                if (r <= solid) return 1f;
                float t = (r - solid) / (1f - solid);
                return Mathf.Clamp01(1f - t * t * (3f - 2f * t));
            });
            return _softDot;
        }

        // The halo around the core: brightest at the centre, fading to
        // nothing at the edge on a curve, like light scattering around a
        // star. 1 world unit across; PlayerStar scales it to size.
        public static Sprite SoftGlow()
        {
            if (_softGlow != null) return _softGlow;
            _softGlow = MakeRadialSprite(128, r =>
            {
                float f = Mathf.Clamp01(1f - r);
                return f * f * f;
            });
            return _softGlow;
        }

        // The exit's outline: a crisp square frame with a soft inner glow.
        // 1 world unit across; ExitMarker scales it to the exit's size.
        public static Sprite SquareFrame()
        {
            if (_squareFrame != null) return _squareFrame;
            _squareFrame = MakeSquareSprite(128, d =>
            {
                // d: distance from the edge inwards, 0..0.5 of the side.
                if (d < 0.06f) return 1f;
                float t = Mathf.Clamp01((d - 0.06f) / 0.3f);
                return 0.35f * (1f - t) * (1f - t);
            });
            return _squareFrame;
        }

        // Soft square halo drawn under the frame, a little larger than it.
        public static Sprite SquareGlow()
        {
            if (_squareGlow != null) return _squareGlow;
            _squareGlow = MakeSquareSprite(64, d => Mathf.Clamp01(d / 0.5f) * Mathf.Clamp01(d / 0.5f));
            return _squareGlow;
        }

        // A five-pointed star for the level-complete screen. 1 unit across.
        public static Sprite Star()
        {
            if (_star != null) return _star;
            const int size = 128;
            var pts = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float r = (i % 2 == 0) ? 0.5f : 0.2f;
                float a = Mathf.PI / 2f + i * Mathf.PI / 5f;
                pts[i] = new Vector2(0.5f + r * Mathf.Cos(a), 0.5f + r * Mathf.Sin(a));
            }
            var tex = NewTexture(size);
            const int ss = 3; // supersampling per axis, for smooth edges
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int hits = 0;
                    for (int sy = 0; sy < ss; sy++)
                    for (int sx = 0; sx < ss; sx++)
                    {
                        var p = new Vector2((x + (sx + 0.5f) / ss) / size, (y + (sy + 0.5f) / ss) / size);
                        if (InPolygon(pts, p)) hits++;
                    }
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, hits / (float)(ss * ss)));
                }
            }
            tex.Apply();
            _star = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            return _star;
        }

        // Plain white, for UI panels and bars.
        public static Sprite White()
        {
            if (_white != null) return _white;
            var tex = NewTexture(4);
            for (int y = 0; y < 4; y++)
            for (int x = 0; x < 4; x++)
                tex.SetPixel(x, y, Color.white);
            tex.Apply();
            _white = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4);
            return _white;
        }

        // ---- Sonar UI (17 Dec): thin-line frames, rings and icons ----

        private static readonly System.Collections.Generic.Dictionary<string, Sprite> _ui = new System.Collections.Generic.Dictionary<string, Sprite>();

        // A 9-sliced square frame: a 3-unit line on the border and the
        // inside filled at fillAlpha (0 = hollow). 100 pixels per unit so
        // one texture pixel is one canvas unit and the line stays thin at
        // any button size. Use with Image.Type.Sliced.
        public static Sprite Frame(float fillAlpha)
        {
            string key = "frame" + fillAlpha.ToString("0.00");
            if (_ui.TryGetValue(key, out var cached) && cached != null) return cached;
            const int size = 16, line = 3, border = 5;
            var tex = NewTexture(size);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                bool edge = x < line || y < line || x >= size - line || y >= size - line;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, edge ? 1f : fillAlpha));
            }
            tex.Apply();
            var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(border, border, border, border));
            _ui[key] = sprite;
            return sprite;
        }

        // A circle outline (line = thickness as a fraction of the radius)
        // with the inside filled at fillAlpha. dashes > 0 cuts the line
        // into that many dashes.
        public static Sprite Ring(float line, float fillAlpha, int dashes = 0)
        {
            string key = $"ring{line:0.000}/{fillAlpha:0.00}/{dashes}";
            if (_ui.TryGetValue(key, out var cached) && cached != null) return cached;
            var sprite = MakeAlphaSprite(256, (u, v) =>
            {
                float r = Mathf.Sqrt(u * u + v * v);
                if (r > 1f) return 0f;
                if (r < 1f - line) return fillAlpha;
                if (dashes > 0)
                {
                    float a = (Mathf.Atan2(v, u) / (2f * Mathf.PI) + 1f) * dashes;
                    if (a - Mathf.Floor(a) > 0.5f) return fillAlpha;
                }
                return 1f;
            });
            _ui[key] = sprite;
            return sprite;
        }

        // Pause icon: two upright bars.
        public static Sprite PauseIcon()
        {
            if (_ui.TryGetValue("pause", out var cached) && cached != null) return cached;
            var sprite = MakeAlphaSprite(64, (u, v) =>
                Mathf.Abs(v) < 0.55f && Mathf.Abs(Mathf.Abs(u) - 0.25f) < 0.07f ? 1f : 0f);
            _ui["pause"] = sprite;
            return sprite;
        }

        // Wave icon for the voice button: a dot with two arcs either side,
        // like sound going out.
        public static Sprite WaveIcon()
        {
            if (_ui.TryGetValue("wave", out var cached) && cached != null) return cached;
            var sprite = MakeAlphaSprite(128, (u, v) =>
            {
                float r = Mathf.Sqrt(u * u + v * v);
                if (r < 0.14f) return 1f;
                bool side = Mathf.Abs(v) < Mathf.Abs(u) * 0.95f;
                if (!side) return 0f;
                if (Mathf.Abs(r - 0.48f) < 0.06f) return 1f;
                if (Mathf.Abs(r - 0.86f) < 0.06f) return 1f;
                return 0f;
            });
            _ui["wave"] = sprite;
            return sprite;
        }

        // Four-pointed star, like the player's star, for ratings and the
        // title screen.
        public static Sprite Star4()
        {
            if (_ui.TryGetValue("star4", out var cached) && cached != null) return cached;
            const float k = 0.2f;
            var pts = new[]
            {
                new Vector2(0f, 1f), new Vector2(k, k), new Vector2(1f, 0f), new Vector2(k, -k),
                new Vector2(0f, -1f), new Vector2(-k, -k), new Vector2(-1f, 0f), new Vector2(-k, k),
            };
            var sprite = MakeAlphaSprite(128, (u, v) => InPolygon(pts, new Vector2(u, v)) ? 1f : 0f);
            _ui["star4"] = sprite;
            return sprite;
        }

        // Padlock for locked levels: a square body with a square shackle
        // (square corners, like the rest of the Sonar UI) and a keyhole.
        public static Sprite LockIcon()
        {
            if (_ui.TryGetValue("lock", out var cached) && cached != null) return cached;
            var sprite = MakeAlphaSprite(64, (u, v) =>
            {
                bool body = Mathf.Abs(u) <= 0.62f && v >= -0.9f && v <= 0.1f;
                if (body) return Mathf.Abs(u) < 0.09f && v > -0.55f && v < -0.2f ? 0f : 1f;
                bool shackle = Mathf.Abs(u) <= 0.44f && v > 0.1f && v <= 0.9f
                    && !(Mathf.Abs(u) < 0.26f && v < 0.72f);
                return shackle ? 1f : 0f;
            });
            _ui["lock"] = sprite;
            return sprite;
        }

        // alphaAt(u, v): alpha at u, v in -1..1 (centre 0). 2x2
        // supersampled for smooth edges.
        private static Sprite MakeAlphaSprite(int size, System.Func<float, float, float> alphaAt)
        {
            var tex = NewTexture(size);
            const int ss = 2;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float sum = 0f;
                for (int sy = 0; sy < ss; sy++)
                for (int sx = 0; sx < ss; sx++)
                {
                    float u = (x + (sx + 0.5f) / ss) / size * 2f - 1f;
                    float v = (y + (sy + 0.5f) / ss) / size * 2f - 1f;
                    sum += alphaAt(u, v);
                }
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, sum / (ss * ss)));
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private static bool InPolygon(Vector2[] poly, Vector2 p)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
                    p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                {
                    inside = !inside;
                }
            }
            return inside;
        }

        private static Texture2D NewTexture(int size) => new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
        };

        // alphaAt(d): alpha at distance d (0..0.5, as a fraction of the
        // side) in from the square's nearest edge.
        private static Sprite MakeSquareSprite(int size, System.Func<float, float> alphaAt)
        {
            var tex = NewTexture(size);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
                    float d = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(alphaAt(d))));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        // alphaAt(r): alpha for normalized radius r (0 centre, 1 edge, >1 outside).
        private static Sprite MakeRadialSprite(int size, System.Func<float, float> alphaAt)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            var center = new Vector2(size * 0.5f, size * 0.5f);
            float radius = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float r = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), center) / radius;
                    float a = r >= 1f ? 0f : alphaAt(r);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private static Sprite MakeCircleSprite(int size, Color color)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            var center = new Vector2(size * 0.5f, size * 0.5f);
            float radius = size * 0.48f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool inside = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), center) <= radius;
                    tex.SetPixel(x, y, inside ? color : Color.clear);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }
    }
}
