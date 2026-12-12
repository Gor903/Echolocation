using System.Collections.Generic;
using UnityEngine;
using EchoLocation.Core;

namespace EchoLocation.Game
{
    public enum ObjectKind { Box, Table, Pillar, Chair, Shelf }

    // Builds the room polygon, drops objects, and the flat sample-point set
    // the echo scheduler reduces ray hits onto - all from code, never by hand.
    public class RoomBuilder : MonoBehaviour
    {
        public TuningAsset tuning;
        public Vector2 playerSpawn = new Vector2(-4, -2);
        public int seed = 1;

        // Overrides the hardcoded RoomPoints heptagon below when set (3+
        // points) - lets a test/experiment scene (built by SceneBuilder) use
        // a simple isolated room shape instead of the shipping game's fixed
        // layout, without touching that layout at all. Vector2, not Vec2:
        // Vec2 has no [Serializable] (deliberately - Core stays engine-free)
        // so Unity silently drops it across a scene save/reload; Vector2
        // survives serialization and converts at this Game-layer boundary.
        public Vector2[] customRoomPoints;

        // Contract §2 keeps objects in the default build (5-8 per run); this
        // toggle only lets a specific scene opt out (e.g. the ruler-overlay
        // measurement build) without deleting BuildObjects()/ObjectPlacement.
        public bool spawnObjects = true;

        // A polygon vertex where both adjacent samples (the incoming edge's
        // last sample and the outgoing edge's first - same world position,
        // per SurfaceSampling.Subdivide's inclusive endpoints) are tracked
        // for CornerMarkers. Circular objects (the pillar) have no real
        // corners and contribute none of these.
        public readonly struct Corner
        {
            public readonly Vector2 Position;
            public readonly int IncomingSampleIndex;
            public readonly int OutgoingSampleIndex;
            public readonly Vector2 IncomingEdgeDir;
            public readonly Vector2 OutgoingEdgeDir;

            public Corner(Vector2 position, int incomingSampleIndex, int outgoingSampleIndex,
                Vector2 incomingEdgeDir, Vector2 outgoingEdgeDir)
            {
                Position = position;
                IncomingSampleIndex = incomingSampleIndex;
                OutgoingSampleIndex = outgoingSampleIndex;
                IncomingEdgeDir = incomingEdgeDir;
                OutgoingEdgeDir = outgoingEdgeDir;
            }
        }

        public Polygon RoomPolygon { get; private set; }
        public SurfaceSampleSet Samples { get; private set; }
        public List<GameObject> SpawnedObjects { get; } = new List<GameObject>();
        public float Width { get; private set; }

        // Count of the room polygon's own corners (always 7, RoomPoints'
        // length), captured right after BuildWalls() adds them - even if
        // spawnObjects later appends more Corners entries for objects,
        // callers that only want the room's own corners (e.g. WallRuler's
        // corner letters) can slice Corners to this length.
        public int RoomCornerCount { get; private set; }

        private readonly List<Corner> _corners = new List<Corner>();
        public IReadOnlyList<Corner> Corners => _corners;

        private static readonly Vec2[] RoomPoints =
        {
            new Vec2(-12, -8), new Vec2(12, -8), new Vec2(12, 0),
            new Vec2(5, 0), new Vec2(5, 6), new Vec2(-6, 8), new Vec2(-12, 4),
        };

        public void Build()
        {
            Vec2[] roomPoints = RoomPoints;
            if (customRoomPoints != null && customRoomPoints.Length >= 3)
            {
                roomPoints = new Vec2[customRoomPoints.Length];
                for (int i = 0; i < customRoomPoints.Length; i++) roomPoints[i] = customRoomPoints[i].ToCore();
            }
            RoomPolygon = new Polygon((Vec2[])roomPoints.Clone());
            Samples = new SurfaceSampleSet();
            _corners.Clear();

            float minX = float.MaxValue, maxX = float.MinValue;
            foreach (var p in roomPoints)
            {
                minX = Mathf.Min(minX, p.X);
                maxX = Mathf.Max(maxX, p.X);
            }
            Width = maxX - minX;

            BuildWalls(roomPoints);
            if (spawnObjects) BuildObjects();
        }

        private void BuildWalls(Vec2[] roomPoints)
        {
            var wallsGo = new GameObject("Walls") { layer = Layers.Walls };
            wallsGo.transform.SetParent(transform, false);
            var edge = wallsGo.AddComponent<EdgeCollider2D>();
            edge.edgeRadius = 0f;

            var points = new List<Vector2>();
            for (int i = 0; i <= roomPoints.Length; i++)
            {
                points.Add(roomPoints[i % roomPoints.Length].ToUnity());
            }
            edge.SetPoints(points);

            AddPolygonSamplesWithCorners(roomPoints, ccwInteriorIsLeft: true, owner: edge, materialId: 0);
            RoomCornerCount = _corners.Count;
        }

        // Samples every edge of a closed polygon (world-space points) in
        // order, recording each vertex's corner info (the sample indices and
        // edge directions CornerMarkers needs) along the way. Shared by the
        // room's own walls and every box-shaped object's polygon.
        private void AddPolygonSamplesWithCorners(Vec2[] worldPoints, bool ccwInteriorIsLeft, Collider2D owner, int materialId)
        {
            int n = worldPoints.Length;
            var incomingLastIndex = new int[n];
            var outgoingFirstIndex = new int[n];
            var incomingDir = new Vector2[n];
            var outgoingDir = new Vector2[n];

            for (int i = 0; i < n; i++)
            {
                var a = worldPoints[i];
                var b = worldPoints[(i + 1) % n];
                var normal = SurfaceSampling.EdgeNormal(a, b, ccwInteriorIsLeft);
                var dir = (b - a).Normalized().ToUnity();
                int next = (i + 1) % n;

                var pts = SurfaceSampling.Subdivide(a, b, tuning.sampleSpacing);
                for (int k = 0; k < pts.Length; k++)
                {
                    int idx = Samples.Count;
                    Samples.Add(pts[k].ToUnity(), normal.ToUnity(), owner, materialId);
                    if (k == 0) outgoingFirstIndex[i] = idx; // first sample of edge i, outgoing from vertex i
                    if (k == pts.Length - 1) incomingLastIndex[next] = idx; // last sample of edge i, incoming to vertex i+1
                }
                outgoingDir[i] = dir;
                incomingDir[next] = dir;
            }

            for (int i = 0; i < n; i++)
            {
                _corners.Add(new Corner(worldPoints[i].ToUnity(), incomingLastIndex[i], outgoingFirstIndex[i],
                    incomingDir[i], outgoingDir[i]));
            }
        }

        private void BuildObjects()
        {
            var placed = ObjectPlacement.Place(RoomPolygon, count: tuning.objectCountMax,
                footprintRadius: 0.6f, avoid: playerSpawn.ToCore(), avoidRadius: 1.5f, seed: seed);

            var kinds = new[] { ObjectKind.Box, ObjectKind.Table, ObjectKind.Pillar, ObjectKind.Chair, ObjectKind.Shelf };
            int minCount = tuning.objectCountMin;
            int n = Mathf.Max(minCount, placed.Length);
            n = Mathf.Min(n, placed.Length);

            for (int i = 0; i < placed.Length; i++)
            {
                var kind = kinds[i % kinds.Length];
                var go = BuildObject(kind, placed[i].ToUnity(), materialId: 1 + (i % kinds.Length));
                SpawnedObjects.Add(go);
            }
        }

        private GameObject BuildObject(ObjectKind kind, Vector2 position, int materialId)
        {
            var go = new GameObject($"Object_{kind}") { layer = Layers.Objects };
            go.transform.SetParent(transform, false);
            go.transform.position = position;

            Vec2[] localPoly;
            switch (kind)
            {
                case ObjectKind.Pillar:
                    var circle = go.AddComponent<CircleCollider2D>();
                    circle.radius = 0.4f;
                    AddPillarSamples(position, circle.radius, materialId, circle);
                    AddSprite(go, size: circle.radius * 2f);
                    return go;
                case ObjectKind.Table:
                    localPoly = BoxPoints(1.0f, 0.6f);
                    break;
                case ObjectKind.Chair:
                    localPoly = BoxPoints(0.4f, 0.4f);
                    break;
                case ObjectKind.Shelf:
                    localPoly = BoxPoints(1.2f, 0.3f);
                    break;
                default:
                    localPoly = BoxPoints(0.6f, 0.6f);
                    break;
            }

            var poly = go.AddComponent<PolygonCollider2D>();
            var pts = new Vector2[localPoly.Length];
            for (int i = 0; i < localPoly.Length; i++) pts[i] = localPoly[i].ToUnity();
            poly.SetPath(0, pts);

            AddBoxSamples(position, localPoly, materialId, poly);
            AddSprite(go, size: Mathf.Max(localPoly[2].X - localPoly[0].X, localPoly[2].Y - localPoly[0].Y));
            return go;
        }

        private static Vec2[] BoxPoints(float w, float h) => new[]
        {
            new Vec2(-w / 2, -h / 2), new Vec2(w / 2, -h / 2),
            new Vec2(w / 2, h / 2), new Vec2(-w / 2, h / 2),
        };

        private void AddBoxSamples(Vector2 center, Vec2[] localPoly, int materialId, Collider2D owner)
        {
            var worldPoly = new Vec2[localPoly.Length];
            for (int i = 0; i < localPoly.Length; i++) worldPoly[i] = localPoly[i] + center.ToCore();
            AddPolygonSamplesWithCorners(worldPoly, ccwInteriorIsLeft: false, owner, materialId); // outward from the object
        }

        private void AddPillarSamples(Vector2 center, float radius, int materialId, Collider2D owner)
        {
            int count = Mathf.Max(8, Mathf.CeilToInt(2f * Mathf.PI * radius / tuning.sampleSpacing));
            for (int i = 0; i < count; i++)
            {
                float angle = 2f * Mathf.PI * i / count;
                var normal = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                var pos = center + normal * radius;
                Samples.Add(pos, normal, owner, materialId);
            }
        }

        private static void AddSprite(GameObject go, float size)
        {
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ProceduralSprites.Circle(Color.white);
            sr.color = new Color(1f, 1f, 1f, 0f); // invisible until revealed; SurfaceMemory drives the real look
            sr.transform.localScale = Vector3.one * size;
        }
    }
}
