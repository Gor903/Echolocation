using System.Collections.Generic;
using UnityEngine;
using EchoLocation.Core;

namespace EchoLocation.Game
{
    // Flattens a built RoomBuilder's room polygon and object silhouettes
    // into one Core.RoomSegments - the only place that converts Unity-typed
    // room/object data into the engine-free Core geometry Visibility.Compute
    // sweeps. Segment ids are assigned in this order (room polygon first,
    // then each object in RoomBuilder.ObjectEchoSources order), contiguous
    // from 0.
    public static class RoomSegmentsFactory
    {
        public static RoomSegments From(RoomBuilder room, int pillarSides = 16)
        {
            var sources = new List<SegmentSource>();

            var roomPolygon = room.RoomPolygon;
            var roomPoints = new Vec2[roomPolygon.Count];
            for (int i = 0; i < roomPolygon.Count; i++) roomPoints[i] = roomPolygon[i];
            var wallReflectivity = new float[room.WallEdgeReflectivity.Count];
            for (int i = 0; i < wallReflectivity.Length; i++) wallReflectivity[i] = room.WallEdgeReflectivity[i];
            sources.Add(new SegmentSource(roomPoints, interiorIsLeft: true, wallReflectivity, materialId: 0));

            foreach (var source in room.ObjectEchoSources)
            {
                if (source.IsCircle)
                {
                    var points = RoomSegments.Ngon(source.Center.ToCore(), source.Radius, pillarSides);
                    sources.Add(new SegmentSource(points, interiorIsLeft: false,
                        UniformReflectivity(points.Length, EchoAudio.ReflectivityOf(source.MaterialId)), source.MaterialId));
                }
                else
                {
                    var polygon = source.Polygon;
                    var points = new Vec2[polygon.Count];
                    for (int i = 0; i < polygon.Count; i++) points[i] = polygon[i];
                    sources.Add(new SegmentSource(points, interiorIsLeft: false,
                        UniformReflectivity(points.Length, EchoAudio.ReflectivityOf(source.MaterialId)), source.MaterialId));
                }
            }

            return RoomSegments.From(sources);
        }

        private static float[] UniformReflectivity(int count, float value)
        {
            var result = new float[count];
            for (int i = 0; i < count; i++) result[i] = value;
            return result;
        }
    }
}
