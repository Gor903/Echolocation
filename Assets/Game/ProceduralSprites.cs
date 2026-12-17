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
