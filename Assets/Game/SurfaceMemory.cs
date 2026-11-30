using System.Collections.Generic;
using UnityEngine;
using EchoLocation.Core;

namespace EchoLocation.Game
{
    // One Core.MemoryTimer per room sample point: revealed grey, held, faded,
    // forgotten - "the player sees what they heard, not what is there."
    // Rendered as a small quad per currently-visible point rather than a
    // connected strip; simpler, and a dense row of them along a wall still
    // reads as a revealed wall.
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class SurfaceMemory : MonoBehaviour
    {
        public TuningAsset tuning;
        public RoomBuilder room;

        // Assigned by SceneBuilder from Assets/Materials/VertexColorUnlit.mat.
        // See the comment on WaveRenderer.material - Shader.Find at runtime
        // is not safe once the shader isn't referenced by any serialized
        // asset, because release-build shader stripping drops it.
        public Material material;

        private MemoryTimer[] _timers;
        private float _lastClockNow;
        private Mesh _mesh;
        private readonly List<Vector3> _verts = new List<Vector3>();
        private readonly List<Color> _colors = new List<Color>();
        private readonly List<int> _tris = new List<int>();

        public int RevealedCount { get; private set; }

        public void Awake()
        {
            _mesh = new Mesh { name = "SurfaceMemoryMesh" };
            GetComponent<MeshFilter>().mesh = _mesh;
            GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        public void Initialize()
        {
            _timers = new MemoryTimer[room.Samples.Count];
            for (int i = 0; i < _timers.Length; i++)
            {
                _timers[i] = new MemoryTimer(tuning.holdSeconds, tuning.fadeSeconds);
            }
            _lastClockNow = ClockDriver.EchoClock.Now;
        }

        public void Reveal(int sampleIndex)
        {
            _timers[sampleIndex].Refresh();
        }

        public MemoryState StateOf(int sampleIndex) => _timers[sampleIndex].State;
        public float BrightnessOf(int sampleIndex) => _timers[sampleIndex].Brightness;

        public void Update()
        {
            float now = ClockDriver.EchoClock.Now;
            float dt = now - _lastClockNow;
            _lastClockNow = now;
            RevealedCount = 0;
            for (int i = 0; i < _timers.Length; i++)
            {
                _timers[i].Advance(dt);
                if (_timers[i].State != MemoryState.Forgotten) RevealedCount++;
            }
        }

        public void LateUpdate()
        {
            _verts.Clear();
            _colors.Clear();
            _tris.Clear();

            float half = tuning.sampleSpacing * 0.5f;
            for (int i = 0; i < _timers.Length; i++)
            {
                var state = _timers[i].State;
                if (state == MemoryState.Forgotten) continue;

                var p = room.Samples.Positions[i];
                float b = _timers[i].Brightness;
                var color = new Color(0.78f, 0.78f, 0.78f, b);

                int baseIndex = _verts.Count;
                _verts.Add(new Vector3(p.x - half, p.y - half, 0f));
                _verts.Add(new Vector3(p.x + half, p.y - half, 0f));
                _verts.Add(new Vector3(p.x + half, p.y + half, 0f));
                _verts.Add(new Vector3(p.x - half, p.y + half, 0f));
                _colors.Add(color); _colors.Add(color); _colors.Add(color); _colors.Add(color);
                _tris.Add(baseIndex); _tris.Add(baseIndex + 2); _tris.Add(baseIndex + 1);
                _tris.Add(baseIndex); _tris.Add(baseIndex + 3); _tris.Add(baseIndex + 2);
            }

            _mesh.Clear();
            _mesh.SetVertices(_verts);
            _mesh.SetColors(_colors);
            _mesh.SetTriangles(_tris, 0);
            _mesh.RecalculateBounds();
        }
    }
}
