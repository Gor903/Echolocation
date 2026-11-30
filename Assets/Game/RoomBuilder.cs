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

        public Polygon RoomPolygon { get; private set; }
        public SurfaceSampleSet Samples { get; private set; }
        public List<GameObject> SpawnedObjects { get; } = new List<GameObject>();
        public float Width { get; private set; }

        private static readonly Vec2[] RoomPoints =
        {
            new Vec2(-12, -8), new Vec2(12, -8), new Vec2(12, 0),
            new Vec2(5, 0), new Vec2(5, 6), new Vec2(-6, 8), new Vec2(-12, 4),
        };

        public void Build()
        {
            RoomPolygon = new Polygon((Vec2[])RoomPoints.Clone());
            Samples = new SurfaceSampleSet();

            float minX = float.MaxValue, maxX = float.MinValue;
            foreach (var p in RoomPoints)
            {
                minX = Mathf.Min(minX, p.X);
                maxX = Mathf.Max(maxX, p.X);
            }
            Width = maxX - minX;

            BuildWalls();
            BuildObjects();
        }

        private void BuildWalls()
        {
            var wallsGo = new GameObject("Walls") { layer = Layers.Walls };
            wallsGo.transform.SetParent(transform, false);
            var edge = wallsGo.AddComponent<EdgeCollider2D>();
            edge.edgeRadius = 0f;

            var points = new List<Vector2>();
            for (int i = 0; i <= RoomPoints.Length; i++)
            {
                points.Add(RoomPoints[i % RoomPoints.Length].ToUnity());
            }
            edge.SetPoints(points);

            for (int i = 0; i < RoomPoints.Length; i++)
            {
                var a = RoomPoints[i];
                var b = RoomPoints[(i + 1) % RoomPoints.Length];
                var normal = SurfaceSampling.EdgeNormal(a, b, ccwInteriorIsLeft: true);
                foreach (var p in SurfaceSampling.Subdivide(a, b, tuning.sampleSpacing))
                {
                    Samples.Add(p.ToUnity(), normal.ToUnity(), edge, materialId: 0);
                }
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
            for (int i = 0; i < localPoly.Length; i++)
            {
                var a = localPoly[i] + center.ToCore();
                var b = localPoly[(i + 1) % localPoly.Length] + center.ToCore();
                var normal = SurfaceSampling.EdgeNormal(a, b, ccwInteriorIsLeft: false); // outward from the object
                foreach (var p in SurfaceSampling.Subdivide(a, b, tuning.sampleSpacing))
                {
                    Samples.Add(p.ToUnity(), normal.ToUnity(), owner, materialId);
                }
            }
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
