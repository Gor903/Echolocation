using System.Collections.Generic;
using UnityEngine;
using EchoLocation.Core;

namespace EchoLocation.Game
{
    public enum ObjectKind { Box, Table, Pillar, Chair, Shelf }

    // Which room shape Build() constructs. HotelCorridor is new (step 3 of
    // the hotel-corridor feature switches the shipping scene to it) - the
    // default stays SingleRoom so every currently-built scene (Gameplay,
    // EchoEquationTest, every PlayMode test) is completely unaffected.
    public enum LayoutKind { SingleRoom, HotelCorridor }

    // Builds the room polygon, drops objects, and the flat sample-point set
    // the echo scheduler reduces ray hits onto - all from code, never by hand.
    public class RoomBuilder : MonoBehaviour
    {
        public TuningAsset tuning;
        public Vector2 playerSpawn = new Vector2(-1, -1);
        public int seed = 1;

        // Overrides the hardcoded RoomPoints heptagon below when set (3+
        // points) - lets a test/experiment scene (built by SceneBuilder) use
        // a simple isolated room shape instead of the shipping game's fixed
        // layout, without touching that layout at all. Vector2, not Vec2:
        // Vec2 has no [Serializable] (deliberately - Core stays engine-free)
        // so Unity silently drops it across a scene save/reload; Vector2
        // survives serialization and converts at this Game-layer boundary.
        public Vector2[] customRoomPoints;

        // Picked between the hardcoded heptagon and HotelLayout.Default - a
        // custom room (above) still wins over both when set.
        public LayoutKind layout = LayoutKind.SingleRoom;

        // Contract §2 keeps objects in the default build (5-8 per run); this
        // toggle only lets a specific scene opt out (e.g. the ruler-overlay
        // measurement build) without deleting BuildObjects()/ObjectPlacement.
        public bool spawnObjects = true;

        // A polygon vertex, with the directions of its two adjacent edges -
        // WallRuler's corner letters use these to bisect the outward angle.
        // Circular objects (the pillar) have no real corners and contribute
        // none of these.
        public readonly struct Corner
        {
            public readonly Vector2 Position;
            public readonly Vector2 IncomingEdgeDir;
            public readonly Vector2 OutgoingEdgeDir;

            public Corner(Vector2 position, Vector2 incomingEdgeDir, Vector2 outgoingEdgeDir)
            {
                Position = position;
                IncomingEdgeDir = incomingEdgeDir;
                OutgoingEdgeDir = outgoingEdgeDir;
            }
        }

        // A spawned object's silhouette for the per-edge echo-audio pass
        // (EchoScheduler.OnVoiceEmitted) - the same shape as its collider,
        // kept as plain Core geometry rather than re-deriving it from the
        // Collider2D at echo time. A box-type object exposes Polygon; the
        // pillar (no straight edges) exposes Center/Radius instead.
        public readonly struct EchoEdgeSource
        {
            public readonly bool IsCircle;
            public readonly Polygon Polygon;
            public readonly Vector2 Center;
            public readonly float Radius;
            public readonly int MaterialId;

            private EchoEdgeSource(bool isCircle, Polygon polygon, Vector2 center, float radius, int materialId)
            {
                IsCircle = isCircle;
                Polygon = polygon;
                Center = center;
                Radius = radius;
                MaterialId = materialId;
            }

            public static EchoEdgeSource ForPolygon(Polygon polygon, int materialId) =>
                new EchoEdgeSource(false, polygon, Vector2.zero, 0f, materialId);

            public static EchoEdgeSource ForCircle(Vector2 center, float radius, int materialId) =>
                new EchoEdgeSource(true, default, center, radius, materialId);
        }

        public Polygon RoomPolygon { get; private set; }
        // One entry per room-polygon edge (edge i runs from point i to point
        // i+1) - all 1f for SingleRoom/customRoomPoints, HotelLayout.Default's
        // real per-edge coefficients for HotelCorridor. WaveSystem and
        // EchoScheduler both read this (or ReflectivityAt below) so they can
        // never disagree about a given wall's reflectivity.
        public IReadOnlyList<float> WallEdgeReflectivity { get; private set; }
        public SurfaceSampleSet Samples { get; private set; }
        // Flat, engine-free occluder list for Visibility.Compute - filled at
        // the end of Build(), once the room polygon and every object are in
        // place (RoomSegmentsFactory.cs).
        public RoomSegments Segments { get; private set; }
        public List<GameObject> SpawnedObjects { get; } = new List<GameObject>();
        public List<EchoEdgeSource> ObjectEchoSources { get; } = new List<EchoEdgeSource>();
        public float Width { get; private set; }

        // Count of the room polygon's own corners (always 7, RoomPoints'
        // length), captured right after BuildWalls() adds them - even if
        // spawnObjects later appends more Corners entries for objects,
        // callers that only want the room's own corners (e.g. WallRuler's
        // corner letters) can slice Corners to this length.
        public int RoomCornerCount { get; private set; }

        private readonly List<Corner> _corners = new List<Corner>();
        public IReadOnlyList<Corner> Corners => _corners;
        private Collider2D _wallCollider;

        // Compact prototype room (approved 2026-12-13): same corner
        // structure as the previous 24x16 heptagon (one concave notch,
        // A-G in the same connectivity) but sized to actually fit the
        // current echo-return budget (bounceKeep*(lifeDistance-d) >= d) -
        // most walls now sit within reach of a central player instead of
        // being physically unreachable from anywhere but hugging them.
        private static readonly Vec2[] RoomPoints =
        {
            new Vec2(-3, -3), new Vec2(3, -3), new Vec2(3, 1),
            new Vec2(1, 1), new Vec2(1, 3), new Vec2(-1, 3), new Vec2(-3, 1),
        };

        public void Build()
        {
            Vec2[] roomPoints;
            float[] edgeReflectivity;
            if (customRoomPoints != null && customRoomPoints.Length >= 3)
            {
                roomPoints = new Vec2[customRoomPoints.Length];
                for (int i = 0; i < customRoomPoints.Length; i++) roomPoints[i] = customRoomPoints[i].ToCore();
                edgeReflectivity = UniformReflectivity(roomPoints.Length);
            }
            else if (layout == LayoutKind.HotelCorridor)
            {
                var hotel = HotelLayout.Default;
                roomPoints = hotel.Points;
                edgeReflectivity = hotel.EdgeReflectivity;
            }
            else
            {
                roomPoints = RoomPoints;
                edgeReflectivity = UniformReflectivity(roomPoints.Length);
            }

            WallEdgeReflectivity = edgeReflectivity;
            RoomPolygon = new Polygon((Vec2[])roomPoints.Clone());
            Samples = new SurfaceSampleSet();
            _corners.Clear();
            SpawnedObjects.Clear();
            ObjectEchoSources.Clear();

            float minX = float.MaxValue, maxX = float.MinValue;
            foreach (var p in roomPoints)
            {
                minX = Mathf.Min(minX, p.X);
                maxX = Mathf.Max(maxX, p.X);
            }
            Width = maxX - minX;

            BuildWalls(roomPoints, edgeReflectivity);
            if (spawnObjects) BuildObjects();
            Segments = RoomSegmentsFactory.From(this);
        }

        private static float[] UniformReflectivity(int count)
        {
            var result = new float[count];
            for (int i = 0; i < count; i++) result[i] = 1f;
            return result;
        }

        private void BuildWalls(Vec2[] roomPoints, float[] edgeReflectivity)
        {
            var wallsGo = new GameObject("Walls") { layer = Layers.Walls };
            wallsGo.transform.SetParent(transform, false);
            var edge = wallsGo.AddComponent<EdgeCollider2D>();
            edge.edgeRadius = 0f;
            _wallCollider = edge;

            var points = new List<Vector2>();
            for (int i = 0; i <= roomPoints.Length; i++)
            {
                points.Add(roomPoints[i % roomPoints.Length].ToUnity());
            }
            edge.SetPoints(points);

            AddPolygonSamplesWithCorners(roomPoints, ccwInteriorIsLeft: true, owner: edge, materialId: 0, edgeReflectivity);
            RoomCornerCount = _corners.Count;
        }

        // Resolves a raycast/occlusion hit back to the wall edge it landed
        // on, for callers (WaveSystem, EchoScheduler) that only have a
        // Collider2D + world point, not a sample or edge index. Anything
        // that isn't the room's own wall collider (an object's collider, or
        // null) always resolves to 1f - object reflectivity is handled
        // separately via EchoAudio.ReflectivityOf's materialId table.
        public float ReflectivityAt(Collider2D collider, Vector2 point)
        {
            if (collider == null || collider != _wallCollider) return 1f;
            var (edgeIndex, _, _) = RoomPolygon.ClosestEdge(point.ToCore());
            return WallEdgeReflectivity[edgeIndex];
        }

        // Samples every edge of a closed polygon (world-space points) in
        // order, recording each vertex's corner info (the edge directions
        // WallRuler needs) along the way. The whole polygon is one closed
        // SurfaceSampleSet loop (see SurfaceSampleSet.BeginLoop/EndLoop) -
        // SurfaceMemory uses that to render it as one seamless ring instead
        // of relying on array-order adjacency. Shared by the room's own
        // walls and every box-shaped object's polygon.
        private void AddPolygonSamplesWithCorners(Vec2[] worldPoints, bool ccwInteriorIsLeft, Collider2D owner, int materialId, float[] edgeReflectivity = null)
        {
            int n = worldPoints.Length;
            var incomingDir = new Vector2[n];
            var outgoingDir = new Vector2[n];

            Samples.BeginLoop();
            for (int i = 0; i < n; i++)
            {
                var a = worldPoints[i];
                var b = worldPoints[(i + 1) % n];
                var normal = SurfaceSampling.EdgeNormal(a, b, ccwInteriorIsLeft);
                var dir = (b - a).Normalized().ToUnity();
                int next = (i + 1) % n;
                float reflectivity = edgeReflectivity != null ? edgeReflectivity[i] : 1f;

                var pts = SurfaceSampling.Subdivide(a, b, tuning.sampleSpacing);
                for (int k = 0; k < pts.Length; k++)
                {
                    Samples.Add(pts[k].ToUnity(), normal.ToUnity(), owner, materialId, reflectivity);
                }
                outgoingDir[i] = dir;
                incomingDir[next] = dir;
            }
            Samples.EndLoop(closed: true);

            for (int i = 0; i < n; i++)
            {
                _corners.Add(new Corner(worldPoints[i].ToUnity(), incomingDir[i], outgoingDir[i]));
            }
        }

        private void BuildObjects()
        {
            const float footprintRadius = 0.6f;
            var placed = ObjectPlacement.Place(RoomPolygon, count: tuning.objectCountMax,
                footprintRadius: footprintRadius, avoid: playerSpawn.ToCore(), avoidRadius: 1.5f, seed: seed);

            // No-op for SingleRoom/customRoomPoints: only HotelCorridor has
            // door throats a spawned object could block.
            if (layout == LayoutKind.HotelCorridor)
            {
                placed = System.Array.FindAll(placed, p => !IsInsideAnyDoorZone(p, footprintRadius));
            }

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
                    ObjectEchoSources.Add(EchoEdgeSource.ForCircle(position, circle.radius, materialId));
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

            var worldPoly = AddBoxSamples(position, localPoly, materialId, poly);
            ObjectEchoSources.Add(EchoEdgeSource.ForPolygon(new Polygon(worldPoly), materialId));
            return go;
        }

        // Rejects a candidate if a circle of the given placement radius
        // around it would intersect the door-zone rectangle, not just its
        // bare center point - otherwise an object could be accepted just
        // outside the throat while its own footprint still overlapped the
        // doorway mouth. Approximated by inflating the rectangle by radius
        // on all sides (same radius ObjectPlacement.Place already uses for
        // wall clearance) and testing the center point against that.
        private static bool IsInsideAnyDoorZone(Vec2 p, float radius)
        {
            foreach (var zone in HotelLayout.DoorZones(HotelLayoutSpec.Default))
            {
                bool inflatedContains = p.X >= zone.XMin - radius && p.X <= zone.XMax + radius
                    && p.Y >= zone.YMin - radius && p.Y <= zone.YMax + radius;
                if (inflatedContains) return true;
            }
            return false;
        }

        private static Vec2[] BoxPoints(float w, float h) => new[]
        {
            new Vec2(-w / 2, -h / 2), new Vec2(w / 2, -h / 2),
            new Vec2(w / 2, h / 2), new Vec2(-w / 2, h / 2),
        };

        private Vec2[] AddBoxSamples(Vector2 center, Vec2[] localPoly, int materialId, Collider2D owner)
        {
            var worldPoly = new Vec2[localPoly.Length];
            for (int i = 0; i < localPoly.Length; i++) worldPoly[i] = localPoly[i] + center.ToCore();
            AddPolygonSamplesWithCorners(worldPoly, ccwInteriorIsLeft: false, owner, materialId); // outward from the object
            return worldPoly;
        }

        // One closed SurfaceSampleSet loop around the circle - see
        // AddPolygonSamplesWithCorners's comment on why SurfaceMemory needs
        // this instead of inferring adjacency from array order.
        private void AddPillarSamples(Vector2 center, float radius, int materialId, Collider2D owner)
        {
            int count = Mathf.Max(8, Mathf.CeilToInt(2f * Mathf.PI * radius / tuning.sampleSpacing));
            Samples.BeginLoop();
            for (int i = 0; i < count; i++)
            {
                float angle = 2f * Mathf.PI * i / count;
                var normal = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                var pos = center + normal * radius;
                Samples.Add(pos, normal, owner, materialId);
            }
            Samples.EndLoop(closed: true);
        }
    }
}
