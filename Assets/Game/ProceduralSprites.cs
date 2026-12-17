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
