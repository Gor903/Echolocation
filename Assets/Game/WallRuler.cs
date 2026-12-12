using System.Collections.Generic;
using UnityEngine;
using EchoLocation.Core;

namespace EchoLocation.Game
{
    // Always-on tape-measure overlay along every wall edge: minor/major tick
    // marks plus line-stroke cumulative-distance digits at major ticks. This
    // is a measurement/debug tool, not part of SurfaceMemory's "you see what
    // you heard" reveal mechanic - unlike every other wall visual in this
    // game it renders unconditionally, independent of MemoryTimer state, and
    // is built once (the room polygon never changes after RoomBuilder.Build()
    // runs in Awake/Start, so there's no need to rebuild every frame like
    // WaveRenderer/SurfaceMemory do).
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class WallRuler : MonoBehaviour
    {
        public TuningAsset tuning;
        public RoomBuilder room;
        public Material material;

        private Mesh _mesh;
        private bool _built;
        private readonly List<Vector3> _verts = new List<Vector3>();
        private readonly List<Color> _colors = new List<Color>();
        private readonly List<int> _tris = new List<int>();

        public void Awake()
        {
            _mesh = new Mesh { name = "WallRulerMesh" };
            GetComponent<MeshFilter>().mesh = _mesh;
            GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        // Built once, on the first LateUpdate rather than Start(): the room
        // polygon doesn't exist until GameBootstrap.Start() calls
        // room.Build(), and MonoBehaviour.Start() order between sibling
        // GameObjects isn't guaranteed - LateUpdate always runs after every
        // Start() in the frame, so the room is guaranteed built by then. The
        // overlay is static afterwards (the room never changes at runtime),
        // so there's no per-frame rebuild like WaveRenderer/SurfaceMemory do.
        public void LateUpdate()
        {
            if (_built) return;
            _built = true;
            Build();
        }

        private void Build()
        {
            _verts.Clear();
            _colors.Clear();
            _tris.Clear();

            float pxToWorld = WorldPerPixel();
            float halfWidth = Mathf.Max(0.01f, tuning.lineWidthPx) * pxToWorld * 0.5f;
            float minorLen = tuning.rulerMinorTickLengthPx * pxToWorld;
            float majorLen = tuning.rulerMajorTickLengthPx * pxToWorld;
            float digitScale = tuning.rulerDigitSizePx * pxToWorld;
            float interval = tuning.rulerMinorIntervalWorld;
            int majorEvery = Mathf.Max(1, tuning.rulerMajorEvery);

            var polygon = room.RoomPolygon;
            int n = polygon.Count;
            for (int i = 0; i < n; i++)
            {
                var a = polygon[i];
                var b = polygon[i + 1];
                // Same convention BuildWalls() used for its own EdgeCollider2D
                // polygon: the room is wound so its interior is to the left.
                var inward = SurfaceSampling.EdgeNormal(a, b, ccwInteriorIsLeft: true);
                var alongEdge = (b - a).Normalized();

                foreach (var tick in RulerMath.TickPositions(a, b, interval, majorEvery))
                {
                    float len = tick.IsMajor ? majorLen : minorLen;
                    var mark = RulerMath.BuildTickMark(tick.Position, inward, len);
                    AddStroke(mark.Start.ToUnity(), mark.End.ToUnity(), halfWidth);

                    // Skip the "0" label at every edge's start: it would
                    // stack a redundant zero at every room corner (each edge
                    // restarts its own cumulative distance at 0) without
                    // adding information - the tick mark itself still marks
                    // the wall's start, same as a tape measure's zero end.
                    if (tick.IsMajor && tick.Distance > 0f)
                    {
                        int value = Mathf.RoundToInt(tick.Distance);
                        int digitCount = RulerMath.DigitCountOf(value);
                        // See RulerMath.LabelAnchor's own comment: clears the
                        // digit's full upright bounding box past the wall,
                        // regardless of wall angle - a plain `mark.End` offset
                        // let the label swing back across diagonal walls.
                        var labelAnchor = RulerMath.LabelAnchor(tick.Position, inward, alongEdge, majorLen, digitScale, digitCount);
                        foreach (var seg in RulerMath.NumberSegments(value, labelAnchor, digitScale))
                        {
                            AddStroke(seg.a.ToUnity(), seg.b.ToUnity(), halfWidth);
                        }
                    }
                }
            }

            // Corner letters (A, B, C, ... one per room-polygon vertex, in
            // order) so walls can be named by their endpoints (e.g. "wall
            // AB"). Reuses rulerDigitSizePx rather than a separate tuning
            // field - corner letters are part of the same measurement
            // overlay as the ruler digits, so one shared size keeps them
            // reading as one visual system. Only the room's own corners
            // (RoomCornerCount), not any later object corners.
            for (int i = 0; i < room.RoomCornerCount; i++)
            {
                var corner = room.Corners[i];
                var outward = CornerLabelMath.OutwardBisector(corner.IncomingEdgeDir.ToCore(), corner.OutgoingEdgeDir.ToCore());
                // See CornerLabelMath.LabelAnchor's own comment: clears the
                // letter's full upright bounding box past the corner,
                // regardless of the corner's angle - corners are exactly
                // where wall angles change, so this matters even more here
                // than for a per-edge ruler digit.
                var labelAnchor = CornerLabelMath.LabelAnchor(corner.Position.ToCore(), outward, digitScale);
                var letter = (char)('A' + i);
                foreach (var seg in CornerLabelMath.LetterSegments(letter, labelAnchor, digitScale))
                {
                    AddStroke(seg.a.ToUnity(), seg.b.ToUnity(), halfWidth);
                }
            }

            _mesh.Clear();
            _mesh.SetVertices(_verts);
            _mesh.SetColors(_colors);
            _mesh.SetTriangles(_tris, 0);
            _mesh.RecalculateBounds();
        }

        private void AddStroke(Vector2 from, Vector2 to, float halfWidth)
        {
            var dir = (to - from).normalized;
            if (dir == Vector2.zero) dir = Vector2.right; // degenerate zero-length stroke guard
            var normal = new Vector2(-dir.y, dir.x) * halfWidth;
            // Same grey SurfaceMemory uses for a fully-revealed wall - reads
            // as "architecture info", distinct from the pure-white wave/reveal
            // lines, but always at full alpha since this overlay has no
            // memory/fade state to drive it.
            var c = new Color(0.78f, 0.78f, 0.78f, 1f);

            int baseIndex = _verts.Count;
            _verts.Add(new Vector3(from.x + normal.x, from.y + normal.y, 0f));
            _verts.Add(new Vector3(from.x - normal.x, from.y - normal.y, 0f));
            _verts.Add(new Vector3(to.x + normal.x, to.y + normal.y, 0f));
            _verts.Add(new Vector3(to.x - normal.x, to.y - normal.y, 0f));
            _colors.Add(c); _colors.Add(c); _colors.Add(c); _colors.Add(c);

            _tris.Add(baseIndex); _tris.Add(baseIndex + 2); _tris.Add(baseIndex + 1);
            _tris.Add(baseIndex + 1); _tris.Add(baseIndex + 2); _tris.Add(baseIndex + 3);
        }

        private float WorldPerPixel()
        {
            var cam = Camera.main;
            return cam != null ? (2f * cam.orthographicSize / Screen.height) : 0.01f;
        }
    }
}
