using UnityEngine;

namespace EchoLocation.Game
{
    // Every sprite is generated at boot rather than imported, so there is no
    // binary art asset to commit for a black-and-white MVP.
    public static class ProceduralSprites
    {
        private static Sprite _circle;
        private static Sprite _headAndShoulders;

        public static Sprite Circle(Color color)
        {
            if (_circle == null)
            {
                _circle = MakeCircleSprite(64, Color.white);
            }
            return _circle;
        }

        public static Sprite HeadAndShoulders()
        {
            if (_headAndShoulders != null) return _headAndShoulders;

            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            var head = new Vector2(size * 0.5f, size * 0.68f);
            float headRadius = size * 0.22f;
            var shouldersCenter = new Vector2(size * 0.5f, size * 0.12f);
            float shoulderRadiusX = size * 0.34f;
            float shoulderRadiusY = size * 0.22f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    bool inHead = Vector2.Distance(p, head) <= headRadius;
                    var d = p - shouldersCenter;
                    bool inShoulders = d.y >= 0f &&
                        (d.x * d.x) / (shoulderRadiusX * shoulderRadiusX) +
                        (d.y * d.y) / (shoulderRadiusY * shoulderRadiusY) <= 1f;
                    tex.SetPixel(x, y, (inHead || inShoulders) ? Color.white : Color.clear);
                }
            }
            tex.Apply();

            _headAndShoulders = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.2f), size);
            return _headAndShoulders;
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
