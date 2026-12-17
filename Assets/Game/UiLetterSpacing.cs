using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace EchoLocation.Game
{
    // Letter spacing for a one-line legacy UI Text, which has none of its
    // own: moves each letter right by `spacing` (a fraction of the font
    // size) and shifts the whole line back so left, centre and right
    // alignment still hold. Only for single-line labels; a wrapped text
    // would keep spreading across its lines.
    [RequireComponent(typeof(Text))]
    public class UiLetterSpacing : BaseMeshEffect
    {
        [SerializeField] private float spacing = 0.2f;
        private readonly List<UIVertex> _verts = new List<UIVertex>();

        public float Spacing
        {
            get => spacing;
            set
            {
                if (Mathf.Approximately(spacing, value)) return;
                spacing = value;
                if (graphic != null) graphic.SetVerticesDirty();
            }
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh == null) return;
            var text = graphic as Text;
            if (text == null) return;

            _verts.Clear();
            vh.GetUIVertexStream(_verts); // 6 vertices (two triangles) per letter
            int letters = _verts.Count / 6;
            if (letters < 2) return;

            float step = spacing * text.fontSize;
            float extra = step * (letters - 1);
            float shift = AlignShift(text.alignment) * extra;
            for (int i = 0; i < letters; i++)
            {
                float dx = i * step - shift;
                for (int j = 0; j < 6; j++)
                {
                    var v = _verts[i * 6 + j];
                    v.position.x += dx;
                    _verts[i * 6 + j] = v;
                }
            }
            vh.Clear();
            vh.AddUIVertexTriangleStream(_verts);
        }

        private static float AlignShift(TextAnchor a)
        {
            switch (a)
            {
                case TextAnchor.UpperCenter:
                case TextAnchor.MiddleCenter:
                case TextAnchor.LowerCenter:
                    return 0.5f;
                case TextAnchor.UpperRight:
                case TextAnchor.MiddleRight:
                case TextAnchor.LowerRight:
                    return 1f;
                default:
                    return 0f;
            }
        }
    }
}
