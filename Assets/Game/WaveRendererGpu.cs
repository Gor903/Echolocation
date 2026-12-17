using System.Collections.Generic;
using UnityEngine;
using EchoLocation.Core;

namespace EchoLocation.Game
{
    // Stage 3 of the visibility-polygon refactor: the GPU twin of
    // WaveRenderer. Builds one triangle fan mesh (direct + mirrors) only
    // when a new voice press changes WaveSystem.ActiveVisibilityWaves -
    // never once per frame - then every frame just updates the shader's
    // global uniforms so the ring animation plays in the fragment shader
    // instead of being re-walked on the CPU. Mutually exclusive with
    // WaveRenderer via TuningAsset.useGpuWaveRenderer; GameBootstrap enables
    // exactly one of the pair.
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class WaveRendererGpu : MonoBehaviour
    {
        public TuningAsset tuning;
        public WaveSystem waveSystem;

        // Assigned by SceneBuilder from Assets/Materials/WaveRing.mat - see
        // WaveRenderer.material's comment: never Shader.Find at runtime,
        // a release build strips any shader with no serialized reference.
        public Material material;

        private Mesh _mesh;
        private readonly List<Vector3> _verts = new List<Vector3>();
        private readonly List<Vector4> _uv0 = new List<Vector4>();
        private readonly List<int> _tris = new List<int>();
        private int _lastVersion;

        // Incremented once per Rebuild() call - the executable form of the
        // plan's own performance claim ("one triangle fan per press, not
        // redrawn every frame").
        public int MeshRebuildCount { get; private set; }

        public void Awake()
        {
            _mesh = new Mesh { name = "WaveRingMesh" };
            GetComponent<MeshFilter>().mesh = _mesh;
            GetComponent<MeshRenderer>().sharedMaterial = material;
            _lastVersion = waveSystem != null ? waveSystem.VisibilityWaveVersion : 0;
        }

        public void LateUpdate()
        {
            if (waveSystem.VisibilityWaveVersion != _lastVersion)
            {
                Rebuild();
                _lastVersion = waveSystem.VisibilityWaveVersion;
            }

            UpdateShaderGlobals();
        }

        private void Rebuild()
        {
            _verts.Clear();
            _uv0.Clear();
            _tris.Clear();

            foreach (var wave in waveSystem.ActiveVisibilityWaves)
            {
                AddClosedFan(wave.Origin, wave.Fan, wave.StartTime, 1f);
                foreach (var mirror in wave.Mirrors)
                {
                    AddMirrorStrip(mirror.Source, mirror.Wall, mirror.Fan, wave.StartTime, mirror.StrengthScale);
                }
            }

            _mesh.Clear();
            _mesh.SetVertices(_verts);
            _mesh.SetUVs(0, _uv0);
            _mesh.SetTriangles(_tris, 0);
            _mesh.RecalculateBounds();
            MeshRebuildCount++;
        }

        // vertex 0 = origin, vertices 1..n = the visibility polygon, in
        // order - a full loop around the origin, so the fan also closes
        // back from vertex n to vertex 1.
        private void AddClosedFan(Vec2 origin, Vec2[] fanVerts, float tPress, float strengthScale)
        {
            int n = fanVerts.Length;
            if (n < 3) return;

            int baseIndex = _verts.Count;
            AddVertex(origin, origin, tPress, strengthScale);
            for (int i = 0; i < n; i++) AddVertex(fanVerts[i], origin, tPress, strengthScale);

            for (int i = 1; i < n; i++)
            {
                _tris.Add(baseIndex);
                _tris.Add(baseIndex + i);
                _tris.Add(baseIndex + i + 1);
            }
            _tris.Add(baseIndex);
            _tris.Add(baseIndex + n);
            _tris.Add(baseIndex + 1);
        }

        // A reflection (the echo) is a quad strip from the reflecting wall
        // out to where each reflected ray stops in the room (Core.MirrorFan),
        // with the mirror source as every vertex's ring centre - so the
        // echo ring appears at the wall the moment the direct ring hits it
        // and travels back into the room, never drawn behind the wall.
        private void AddMirrorStrip(Vec2 source, Vec2[] wall, Vec2[] far, float tPress, float strengthScale)
        {
            int n = Mathf.Min(wall.Length, far.Length);
            if (n < 2) return;

            int baseIndex = _verts.Count;
            for (int i = 0; i < n; i++)
            {
                AddVertex(wall[i], source, tPress, strengthScale);
                AddVertex(far[i], source, tPress, strengthScale);
            }
            for (int i = 0; i + 1 < n; i++)
            {
                int w0 = baseIndex + 2 * i, f0 = w0 + 1, w1 = w0 + 2, f1 = w0 + 3;
                _tris.Add(w0); _tris.Add(f0); _tris.Add(f1);
                _tris.Add(w0); _tris.Add(f1); _tris.Add(w1);
            }
        }

        private void AddVertex(Vec2 position, Vec2 source, float tPress, float strengthScale)
        {
            _verts.Add(new Vector3(position.X, position.Y, 0f));
            _uv0.Add(new Vector4(source.X, source.Y, tPress, strengthScale));
        }

        private void UpdateShaderGlobals()
        {
            float lifeDistance = WaveMath.LifeDistance(tuning.waveSpeed, tuning.lifeSeconds);
            float halfWidthWorld = Mathf.Max(0.01f, tuning.lineWidthPx) * WorldPerPixel() * 0.5f;
            var rs = tuning.ringStrengths;

            Shader.SetGlobalFloat("_EchoTime", ClockDriver.EchoClock.Now);
            Shader.SetGlobalFloat("_WaveSpeed", tuning.waveSpeed);
            Shader.SetGlobalFloat("_RingSpacingWorld", waveSystem.PixelsToWorldRingSpacing());
            Shader.SetGlobalFloat("_HalfWidthWorld", halfWidthWorld);
            Shader.SetGlobalFloat("_LifeDistance", lifeDistance);
            Shader.SetGlobalFloat("_FadeStart", tuning.distanceFadeStart);
            Shader.SetGlobalFloat("_RingMinAlpha", tuning.ringMinAlpha);
            Shader.SetGlobalFloat("_RingEndWidthScale", tuning.ringEndWidthScale);
            Shader.SetGlobalVector("_RingStrengths", new Vector4(
                rs.Length > 0 ? rs[0] : 0f,
                rs.Length > 1 ? rs[1] : 0f,
                rs.Length > 2 ? rs[2] : 0f,
                rs.Length > 3 ? rs[3] : 0f));
            Shader.SetGlobalColor("_RingColor", Color.white);
        }

        private float WorldPerPixel()
        {
            var cam = Camera.main;
            return cam != null ? (2f * cam.orthographicSize / Screen.height) : 0.01f;
        }
    }
}
