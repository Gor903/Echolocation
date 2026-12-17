using System.Collections.Generic;
using UnityEngine;
using EchoLocation.Core;
using EchoLocation.Game;

namespace EchoLocation.Tests
{
    // Point probes for SurfaceMemoryGpu.StateAt/BrightnessAt - the stage 6
    // replacement for walking room.Samples by index (plan D2). A wall is
    // checked at evenly spaced points along it instead of at whatever sample
    // indices the CPU SurfaceMemory used to keep.
    public static class RevealProbe
    {
        // Points every `step` metres along a-b. margin trims both ends: a
        // probe exactly on a corner is just as close to the neighbouring
        // wall, and NearestSegmentPoint could resolve it to either one.
        public static List<Vector2> PointsOn(Vector2 a, Vector2 b, float step = 0.25f, float margin = 0.1f)
        {
            var result = new List<Vector2>();
            float len = Vector2.Distance(a, b);
            var dir = (b - a) / len;
            for (float d = margin; d <= len - margin + 1e-4f; d += step)
            {
                result.Add(a + dir * d);
            }
            return result;
        }

        public static bool IsLit(SurfaceMemoryGpu gpu, Vector2 p) => gpu.StateAt(p) != MemoryState.Forgotten;

        // Probes every segment of the room (walls and objects alike).
        public static int CountLit(SurfaceMemoryGpu gpu, RoomBuilder room, float step = 0.25f)
        {
            int count = 0;
            foreach (var seg in room.Segments.All)
            {
                foreach (var p in PointsOn(seg.A.ToUnity(), seg.B.ToUnity(), step, margin: 0.05f))
                {
                    if (IsLit(gpu, p)) count++;
                }
            }
            return count;
        }

        // Probes only segments that belong to a spawned object (materialId
        // != 0 - walls are always material 0, see RoomSegmentsFactory).
        public static bool AnyObjectLit(SurfaceMemoryGpu gpu, RoomBuilder room)
        {
            foreach (var seg in room.Segments.All)
            {
                if (seg.MaterialId == 0) continue;
                foreach (var p in PointsOn(seg.A.ToUnity(), seg.B.ToUnity(), 0.05f, margin: 0.01f))
                {
                    if (IsLit(gpu, p)) return true;
                }
            }
            return false;
        }
    }
}
