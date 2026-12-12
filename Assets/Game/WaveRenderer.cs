using System.Collections.Generic;
using UnityEngine;
using EchoLocation.Core;

namespace EchoLocation.Game
{
    // Phase B: no raycasts. Every active wave's precomputed paths are
    // evaluated at the current front distance for each ring and drawn as one
    // procedural mesh - a quad strip per contiguous run, vertex-coloured by
    // brightness, unlit additive.
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class WaveRenderer : MonoBehaviour
    {
        public TuningAsset tuning;
        public WaveSystem waveSystem;
        public RoomBuilder room;

        // Assigned by SceneBuilder from Assets/Materials/VertexColorUnlit.mat.
        // Never call Shader.Find at runtime for this: a shader with no
        // serialized reference anywhere in the project is stripped from a
        // release build, and Shader.Find then returns null on device even
        // though it works in the Editor - this crashed the game the instant
        // the Gameplay scene loaded. A real material asset keeps the shader
        // reachable from the build.
        public Material material;

        private Mesh _mesh;
        private readonly List<Vector3> _verts = new List<Vector3>();
        private readonly List<Color> _colors = new List<Color>();
        private readonly List<int> _tris = new List<int>();

        public void Awake()
        {
            _mesh = new Mesh { name = "WaveMesh" };
            GetComponent<MeshFilter>().mesh = _mesh;
            GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        public void LateUpdate()
        {
            _verts.Clear();
            _colors.Clear();
            _tris.Clear();

            float lifeDistance = WaveMath.LifeDistance(tuning.waveSpeed, tuning.lifeSeconds);
            float ringSpacingWorld = waveSystem.PixelsToWorldRingSpacing();
            float halfWidthWorld = Mathf.Max(0.01f, tuning.lineWidthPx) * WorldPerPixel() * 0.5f;

            foreach (var wave in waveSystem.ActiveWaves)
            {
                float frontDistance = (ClockDriver.EchoClock.Now - wave.StartTime) * tuning.waveSpeed;
                for (int ring = 0; ring < tuning.ringCount; ring++)
                {
                    var runs = WaveFront.BuildRuns(wave.Paths, wave.Order, frontDistance, ring,
                        ringSpacingWorld, lifeDistance, tuning.maxSegment, tuning.maxDrawnBounces,
                        wave.VisualLifeDistance, tuning.distanceFadeStart, tuning.bounceKeep);
                    foreach (var run in runs)
                    {
                        AddRunAsStrip(run, halfWidthWorld);
                    }
                }
            }

            _mesh.Clear();
            _mesh.SetVertices(_verts);
            _mesh.SetColors(_colors);
            _mesh.SetTriangles(_tris, 0);
            _mesh.RecalculateBounds();
        }

        private void AddRunAsStrip(WaveFront.RunPoint[] run, float halfWidth)
        {
            // Floor the drawn half-width at a small minimum (~0.5px
            // equivalent) instead of letting it shrink to exactly 0: below
            // roughly one pixel of total width a quad strip rasterizes
            // binary (hit or miss), quantizing the last stretch of the fade
            // into a one-frame pop. Alpha alone (which fades continuously,
            // with no floor) carries the very end of the fade instead.
            float minHalfWidth = WorldPerPixel() * 0.5f;
            int baseIndex = _verts.Count;
            for (int i = 0; i < run.Length; i++)
            {
                Vector2 p0 = run[0 < i ? i - 1 : 0].Position.ToUnity();
                Vector2 p1 = run[i < run.Length - 1 ? i + 1 : run.Length - 1].Position.ToUnity();
                Vector2 dir = (p1 - p0).normalized;
                var normal = new Vector2(-dir.y, dir.x) * Mathf.Max(minHalfWidth, halfWidth * Mathf.Clamp01(run[i].Size));

                var p = run[i].Position.ToUnity();
                var c = new Color(1f, 1f, 1f, Mathf.Clamp01(run[i].Alpha));
                _verts.Add(new Vector3(p.x + normal.x, p.y + normal.y, 0f));
                _verts.Add(new Vector3(p.x - normal.x, p.y - normal.y, 0f));
                _colors.Add(c);
                _colors.Add(c);
            }

            for (int i = 0; i < run.Length - 1; i++)
            {
                int a = baseIndex + i * 2;
                int b = a + 1;
                int c2 = a + 2;
                int d = a + 3;
                _tris.Add(a); _tris.Add(c2); _tris.Add(b);
                _tris.Add(b); _tris.Add(c2); _tris.Add(d);
            }
        }

        private float WorldPerPixel()
        {
            var cam = Camera.main;
            return cam != null ? (2f * cam.orthographicSize / Screen.height) : 0.01f;
        }
    }
}
