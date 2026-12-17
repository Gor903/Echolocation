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

    // Builds the room polygon and drops objects (colliders for movement),
    // and flattens both into Segments for Visibility.Compute - all from
    // code, never by hand.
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

        // A level from a world file (LevelSession). When set it wins over
        // every option above: walls, wall types, objects and the player
        // spawn all come from the file. Set by GameBootstrap before Build().
        public LevelData Level { get; set; }

        public Polygon RoomPolygon { get; private set; }
        // One entry per room-polygon edge (edge i runs from point i to point
        // i+1) - all 1f for SingleRoom/customRoomPoints, HotelLayout.Default's
        // real per-edge coefficients for HotelCorridor.
        public IReadOnlyList<float> WallEdgeReflectivity { get; private set; }
        // Flat, engine-free occluder list for Visibility.Compute: the room
        // polygon first (segment ids 0..n-1), then each object in spawn order.
        public RoomSegments Segments { get; private set; }
        public List<GameObject> SpawnedObjects { get; } = new List<GameObject>();

        private readonly List<SegmentSource> _segmentSources = new List<SegmentSource>();

        // Doors (Level.Doors order): their GameObjects, and the first
        // segment id of each. Door segments come last, after every wall and
        // object, so opening one never renumbers anything else.
        public List<GameObject> Doors { get; } = new List<GameObject>();
        private readonly List<int> _doorFirstSegment = new List<int>();
        private readonly List<bool> _doorOpen = new List<bool>();
        private RoomSegments _closedSegments;

        public bool IsDoorOpen(int door) => _doorOpen[door];

        // Opens or shuts a door: its collider, and its edges in Segments
        // (parked far away while open, so waves and sight pass through).
        public void SetDoorOpen(int door, bool open)
        {
            if (_doorOpen[door] == open) return;
            _doorOpen[door] = open;
            Doors[door].GetComponent<Collider2D>().enabled = !open;

            var moved = new Dictionary<int, (Vec2 a, Vec2 b)>();
            for (int d = 0; d < Doors.Count; d++)
            {
                if (!_doorOpen[d]) continue;
                int count = Level.Doors[d].Points.Length;
                for (int k = 0; k < count; k++)
                {
                    int id = _doorFirstSegment[d] + k;
                    moved[id] = RoomSegments.ParkedAt(id);
                }
            }
            Segments = moved.Count == 0 ? _closedSegments : _closedSegments.WithMoved(moved);
        }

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
            if (Level != null)
            {
                roomPoints = Level.Room;
                edgeReflectivity = Level.RoomReflectivity;
                playerSpawn = Level.Spawn.ToUnity();
            }
            else if (customRoomPoints != null && customRoomPoints.Length >= 3)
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
            SpawnedObjects.Clear();
            _segmentSources.Clear();

            BuildWalls(roomPoints, edgeReflectivity);
            if (Level != null) BuildLevelObjects(Level);
            else if (spawnObjects) BuildObjects();
            if (Level != null) BuildDoors(Level);
            Segments = RoomSegments.From(_segmentSources);
            _closedSegments = Segments;
        }

        private static float[] UniformReflectivity(int count, float value = 1f)
        {
            var result = new float[count];
            for (int i = 0; i < count; i++) result[i] = value;
            return result;
        }

        private void BuildWalls(Vec2[] roomPoints, float[] edgeReflectivity)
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

            _segmentSources.Add(new SegmentSource((Vec2[])roomPoints.Clone(), interiorIsLeft: true, edgeReflectivity, materialId: 0));
        }

        // An object's outline, facing out of the object, with its material's
        // reflectivity on every edge.
        private void AddObjectSegments(Vec2[] worldPoints, int materialId, float? reflectivity = null)
        {
            _segmentSources.Add(new SegmentSource(worldPoints, interiorIsLeft: false,
                UniformReflectivity(worldPoints.Length, reflectivity ?? EchoAudio.ReflectivityOf(materialId)), materialId));
        }

        private void BuildDoors(LevelData level)
        {
            Doors.Clear();
            _doorFirstSegment.Clear();
            _doorOpen.Clear();
            int next = 0;
            foreach (var src in _segmentSources) next += src.Points.Length;

            for (int d = 0; d < level.Doors.Count; d++)
            {
                var door = level.Doors[d];
                var go = new GameObject($"Door_{d + 1}") { layer = Layers.Objects };
                go.transform.SetParent(transform, false);
                var poly = go.AddComponent<PolygonCollider2D>();
                var pts = new Vector2[door.Points.Length];
                for (int i = 0; i < door.Points.Length; i++) pts[i] = door.Points[i].ToUnity();
                poly.SetPath(0, pts);
                AddObjectSegments((Vec2[])door.Points.Clone(), (int)LevelObjectKind.Door);
                Doors.Add(go);
                _doorFirstSegment.Add(next);
                _doorOpen.Add(false);
                next += door.Points.Length;
            }
        }

        // A world file's objects, in file order: each kind's number is its
        // material id (wall 0 lights cyan like the room's walls).
        private void BuildLevelObjects(LevelData level)
        {
            foreach (var o in level.Objects)
            {
                var go = new GameObject($"Object_{o.Kind}") { layer = Layers.Objects };
                go.transform.SetParent(transform, false);
                var poly = go.AddComponent<PolygonCollider2D>();
                var pts = new Vector2[o.Points.Length];
                for (int i = 0; i < o.Points.Length; i++) pts[i] = o.Points[i].ToUnity();
                poly.SetPath(0, pts);
                AddObjectSegments((Vec2[])o.Points.Clone(), (int)o.Kind, o.Reflectivity);
                SpawnedObjects.Add(go);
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
                    // Square column. A round pillar was a 16-sided polygon,
                    // and its reveal showed every facet and corner glow, so
                    // it never read as a clean circle (Gor, 17 Dec).
                    localPoly = BoxPoints(0.7f, 0.7f);
                    break;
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

            var worldPoly = new Vec2[localPoly.Length];
            for (int i = 0; i < localPoly.Length; i++) worldPoly[i] = localPoly[i] + position.ToCore();
            AddObjectSegments(worldPoly, materialId);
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
                if (zone.Contains(p, margin: radius)) return true;
            }
            return false;
        }

        private static Vec2[] BoxPoints(float w, float h) => new[]
        {
            new Vec2(-w / 2, -h / 2), new Vec2(w / 2, -h / 2),
            new Vec2(w / 2, h / 2), new Vec2(-w / 2, h / 2),
        };
    }
}
