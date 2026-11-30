using System.Collections.Generic;
using UnityEngine;

namespace EchoLocation.Game
{
    // Flat, struct-of-arrays sample points generated once at room-build time;
    // the echo scheduler reduces ray hits onto these rather than re-sampling.
    public class SurfaceSampleSet
    {
        public readonly List<Vector2> Positions = new List<Vector2>();
        public readonly List<Vector2> Normals = new List<Vector2>();
        public readonly List<Collider2D> Owner = new List<Collider2D>();
        public readonly List<int> MaterialId = new List<int>();

        public int Count => Positions.Count;

        public void Add(Vector2 position, Vector2 normal, Collider2D owner, int materialId)
        {
            Positions.Add(position);
            Normals.Add(normal);
            Owner.Add(owner);
            MaterialId.Add(materialId);
        }
    }
}
