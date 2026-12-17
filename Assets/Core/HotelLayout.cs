using System;
using System.Collections.Generic;

namespace EchoLocation.Core
{
    // Tunable shape parameters for the hotel-corridor demo layout. Defaults
    // keep every room's far (feature) wall within RevealGate's echo-reach
    // radius of that room's own centre (see HotelLayout.Build).
    public struct HotelLayoutSpec
    {
        public float CorridorHalfWidth, RoomWidth, RoomDepth, ThroatDepth, DoorWidth, RoomPitch;
        public float FirstBottomCentreX, FirstTopCentreX;

        public static HotelLayoutSpec Default => new HotelLayoutSpec
        {
            CorridorHalfWidth = 1.25f,
            RoomWidth = 4.0f,
            RoomDepth = 3.0f,
            ThroatDepth = 0.5f,
            DoorWidth = 1.6f,
            RoomPitch = 5.5f,
            FirstBottomCentreX = 0f,
            FirstTopCentreX = 2.75f,
        };
    }

    // A long corridor with 6 side rooms (3 bottom, 3 top, staggered), each
    // room's far wall carrying a specific echo-reflectivity coefficient -
    // the "0% 20% 40% 60% 80% 100%" decay demonstration, assigned room by
    // room from the spawn end inward.
    public struct HotelLayout
    {
        public Vec2[] Points;
        public float[] EdgeReflectivity;
        public int[] FeatureEdge;
        public Vec2[] RoomCentre;
        public Vec2 PlayerSpawn;

        private const float CorridorEndMargin = 1.0f;

        public static HotelLayout Build(HotelLayoutSpec spec, float[] roomReflectivities)
        {
            float h = spec.CorridorHalfWidth;
            float[] bottomCentres =
            {
                spec.FirstBottomCentreX,
                spec.FirstBottomCentreX + spec.RoomPitch,
                spec.FirstBottomCentreX + 2f * spec.RoomPitch,
            };
            float[] topCentres =
            {
                spec.FirstTopCentreX,
                spec.FirstTopCentreX + spec.RoomPitch,
                spec.FirstTopCentreX + 2f * spec.RoomPitch,
            };

            float xMin = bottomCentres[0] - spec.RoomWidth * 0.5f - CorridorEndMargin;
            float xMax = Math.Max(bottomCentres[2], topCentres[2]) + spec.RoomWidth * 0.5f + CorridorEndMargin;

            var points = new List<Vec2>();
            var reflectivity = new List<float>();
            var featureEdge = new int[6];
            var roomCentre = new Vec2[6];

            void Add(Vec2 p, float r = 1f)
            {
                points.Add(p);
                reflectivity.Add(r);
            }

            // Bottom edge, left to right, picking up each bottom room's detour.
            Add(new Vec2(xMin, -h));
            for (int i = 0; i < 3; i++)
            {
                int roomIndex = i * 2;
                AppendBottomDetour(Add, featureEdge, roomCentre, roomIndex, bottomCentres[i], spec, roomReflectivities[roomIndex], h, () => points.Count);
            }
            Add(new Vec2(xMax, -h));

            // Right edge, then top edge right to left, picking up each top room's detour.
            Add(new Vec2(xMax, h));
            for (int i = 2; i >= 0; i--)
            {
                int roomIndex = i * 2 + 1;
                AppendTopDetour(Add, featureEdge, roomCentre, roomIndex, topCentres[i], spec, roomReflectivities[roomIndex], h, () => points.Count);
            }
            Add(new Vec2(xMin, h));

            return new HotelLayout
            {
                Points = points.ToArray(),
                EdgeReflectivity = reflectivity.ToArray(),
                FeatureEdge = featureEdge,
                RoomCentre = roomCentre,
                PlayerSpawn = new Vec2(xMin + 1f, 0f),
            };
        }

        // Appends one bottom room's detour: door-left stub -> room corner ->
        // far wall corners -> room corner -> door-right stub. The far wall
        // (room's feature wall) is recorded as the edge starting at its
        // left corner, carrying the target reflectivity.
        private static void AppendBottomDetour(
            Action<Vec2, float> add, int[] featureEdge, Vec2[] roomCentre,
            int roomIndex, float cx, HotelLayoutSpec spec, float targetReflectivity, float h, Func<int> count)
        {
            float doorL = cx - spec.DoorWidth * 0.5f;
            float doorR = cx + spec.DoorWidth * 0.5f;
            float roomL = cx - spec.RoomWidth * 0.5f;
            float roomR = cx + spec.RoomWidth * 0.5f;
            float throatY = -h - spec.ThroatDepth;
            float farY = throatY - spec.RoomDepth;

            add(new Vec2(doorL, -h), 1f);
            add(new Vec2(doorL, throatY), 1f);
            add(new Vec2(roomL, throatY), 1f);
            featureEdge[roomIndex] = count();
            add(new Vec2(roomL, farY), targetReflectivity);
            add(new Vec2(roomR, farY), 1f);
            add(new Vec2(roomR, throatY), 1f);
            add(new Vec2(doorR, throatY), 1f);
            add(new Vec2(doorR, -h), 1f);

            roomCentre[roomIndex] = new Vec2(cx, (throatY + farY) * 0.5f);
        }

        // Mirror of AppendBottomDetour for a top room: bulges toward +Y and
        // is walked right-to-left, matching the top edge's overall traversal
        // direction so the polygon stays simple and CCW.
        private static void AppendTopDetour(
            Action<Vec2, float> add, int[] featureEdge, Vec2[] roomCentre,
            int roomIndex, float cx, HotelLayoutSpec spec, float targetReflectivity, float h, Func<int> count)
        {
            float doorL = cx - spec.DoorWidth * 0.5f;
            float doorR = cx + spec.DoorWidth * 0.5f;
            float roomL = cx - spec.RoomWidth * 0.5f;
            float roomR = cx + spec.RoomWidth * 0.5f;
            float throatY = h + spec.ThroatDepth;
            float farY = throatY + spec.RoomDepth;

            add(new Vec2(doorR, h), 1f);
            add(new Vec2(doorR, throatY), 1f);
            add(new Vec2(roomR, throatY), 1f);
            featureEdge[roomIndex] = count();
            add(new Vec2(roomR, farY), targetReflectivity);
            add(new Vec2(roomL, farY), 1f);
            add(new Vec2(roomL, throatY), 1f);
            add(new Vec2(doorL, throatY), 1f);
            add(new Vec2(doorL, h), 1f);

            roomCentre[roomIndex] = new Vec2(cx, (throatY + farY) * 0.5f);
        }

        public static HotelLayout Default => Build(HotelLayoutSpec.Default, new[] { 1f, 0.8f, 0.6f, 0.4f, 0.2f, 0f });

        // The throat rectangle of each room's doorway - RoomBuilder.BuildObjects
        // keeps spawned furniture out of these, the same way it already avoids
        // the player spawn, so nothing blocks a doorway.
        public readonly struct DoorZone
        {
            public readonly float XMin, XMax, YMin, YMax;

            public DoorZone(float xMin, float xMax, float yMin, float yMax)
            {
                XMin = xMin;
                XMax = xMax;
                YMin = yMin;
                YMax = yMax;
            }

            // margin grows the rectangle on every side.
            public bool Contains(Vec2 p, float margin = 0f) =>
                p.X >= XMin - margin && p.X <= XMax + margin && p.Y >= YMin - margin && p.Y <= YMax + margin;
        }

        // Same bottom/top centre formulas as Build - one rectangle per room,
        // covering the doorway's full throat depth.
        public static DoorZone[] DoorZones(HotelLayoutSpec spec)
        {
            float h = spec.CorridorHalfWidth;
            float[] bottomCentres =
            {
                spec.FirstBottomCentreX,
                spec.FirstBottomCentreX + spec.RoomPitch,
                spec.FirstBottomCentreX + 2f * spec.RoomPitch,
            };
            float[] topCentres =
            {
                spec.FirstTopCentreX,
                spec.FirstTopCentreX + spec.RoomPitch,
                spec.FirstTopCentreX + 2f * spec.RoomPitch,
            };

            var zones = new DoorZone[6];
            for (int i = 0; i < 3; i++)
            {
                float cx = bottomCentres[i];
                zones[i] = new DoorZone(cx - spec.DoorWidth * 0.5f, cx + spec.DoorWidth * 0.5f, -h - spec.ThroatDepth, -h);
            }
            for (int i = 0; i < 3; i++)
            {
                float cx = topCentres[i];
                zones[3 + i] = new DoorZone(cx - spec.DoorWidth * 0.5f, cx + spec.DoorWidth * 0.5f, h, h + spec.ThroatDepth);
            }
            return zones;
        }
    }
}
