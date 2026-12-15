using System.Collections.Generic;
using UnityEngine;

namespace EchoLocation.Game
{
    // Flat, struct-of-arrays sample points generated once at room-build time;
    // the echo scheduler reduces ray hits onto these rather than re-sampling.
    public class SurfaceSampleSet
    {
        // One contiguous index range [Start, Start+Count) of one wall/object
        // surface - a wall polygon, an object's box polygon, or a pillar's
        // circle. SurfaceMemory renders one loop at a time so a run can wrap
        // from a loop's last sample back to its first (Closed) without ever
        // reading array-order adjacency across two unrelated surfaces.
        public readonly struct Loop
        {
            public readonly int Start;
            public readonly int Count;
            public readonly bool Closed;

            public Loop(int start, int count, bool closed)
            {
                Start = start;
                Count = count;
                Closed = closed;
            }
        }

        public readonly List<Vector2> Positions = new List<Vector2>();
        public readonly List<Vector2> Normals = new List<Vector2>();
        public readonly List<Collider2D> Owner = new List<Collider2D>();
        public readonly List<int> MaterialId = new List<int>();
        // Per-sample wall reflectivity (HotelLayout's per-edge coefficient) -
        // 1f (no effect) for every object sample, since object material
        // reflectivity is handled separately via EchoAudio's materialId table.
        public readonly List<float> Reflectivity = new List<float>();
        public readonly List<Loop> Loops = new List<Loop>();

        private int _loopStart = -1;

        public int Count => Positions.Count;

        public void Add(Vector2 position, Vector2 normal, Collider2D owner, int materialId, float reflectivity = 1f)
        {
            Positions.Add(position);
            Normals.Add(normal);
            Owner.Add(owner);
            MaterialId.Add(materialId);
            Reflectivity.Add(reflectivity);
        }

        public void BeginLoop()
        {
            _loopStart = Count;
        }

        public void EndLoop(bool closed)
        {
            Loops.Add(new Loop(_loopStart, Count - _loopStart, closed));
            _loopStart = -1;
        }
    }
}
