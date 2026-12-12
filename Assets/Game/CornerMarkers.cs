using System.Collections.Generic;
using UnityEngine;
using EchoLocation.Core;

namespace EchoLocation.Game
{
    // Small gray "L"-shaped bracket ticks at every room/object polygon
    // corner once both adjacent surface samples are revealed in
    // SurfaceMemory (see docs/design/visuals/2_empty_room_pulse.gif and
    // 3_room_with_objects.gif) - a permanent-looking HUD element that
    // actually fades in step with the adjacent wall, same grey tone as
    // SurfaceMemory, brightness = the dimmer of the two adjacent samples.
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class CornerMarkers : MonoBehaviour
    {
        public TuningAsset tuning;
        public RoomBuilder room;
        public SurfaceMemory surfaceMemory;
        public Material material;

        private Mesh _mesh;
        private readonly List<Vector3> _verts = new List<Vector3>();
        private readonly List<Color> _colors = new List<Color>();
        private readonly List<int> _tris = new List<int>();

        public void Awake()
        {
            _mesh = new Mesh { name = "CornerMarkersMesh" };
            GetComponent<MeshFilter>().mesh = _mesh;
            GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        public void LateUpdate()
        {
            _verts.Clear();
            _colors.Clear();
            _tris.Clear();

            float halfWidth = Mathf.Max(0.01f, tuning.lineWidthPx) * WorldPerPixel() * 0.5f;
            // ~2 sample spacings: short enough to read as a corner tick, not
            // a wall segment, matching the brackets' proportions in the GIFs.
            float tickLength = tuning.sampleSpacing * 2f;

            var corners = room.Corners;
            for (int i = 0; i < corners.Count; i++)
            {
                var corner = corners[i];
                var stateA = surfaceMemory.StateOf(corner.IncomingSampleIndex);
                var stateB = surfaceMemory.StateOf(corner.OutgoingSampleIndex);
                if (stateA == MemoryState.Forgotten || stateB == MemoryState.Forgotten) continue;

                float brightness = Mathf.Min(
                    surfaceMemory.BrightnessOf(corner.IncomingSampleIndex),
                    surfaceMemory.BrightnessOf(corner.OutgoingSampleIndex));

                var tick = CornerMarkerMath.BuildTick(corner.Position.ToCore(),
                    corner.IncomingEdgeDir.ToCore(), corner.OutgoingEdgeDir.ToCore(), tickLength);

                AddStroke(corner.Position, tick.StrokeAEnd.ToUnity(), brightness, halfWidth);
                AddStroke(corner.Position, tick.StrokeBEnd.ToUnity(), brightness, halfWidth);
            }

            _mesh.Clear();
            _mesh.SetVertices(_verts);
            _mesh.SetColors(_colors);
            _mesh.SetTriangles(_tris, 0);
            _mesh.RecalculateBounds();
        }

        private void AddStroke(Vector2 from, Vector2 to, float brightness, float halfWidth)
        {
            var dir = (to - from).normalized;
            var normal = new Vector2(-dir.y, dir.x) * halfWidth;
            var c = new Color(0.78f, 0.78f, 0.78f, Mathf.Clamp01(brightness));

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
