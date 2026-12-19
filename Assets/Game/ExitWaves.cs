using UnityEngine;
using EchoLocation.Core;

namespace EchoLocation.Game
{
    // The exit's visible waves (Gor, 19 Dec): with each twinkle the exit
    // sends a faint warm ring out into the room, drawn like the player's
    // own wave (same WaveRing shader, stopped by walls) but dimmer and in
    // the exit's colour. Visual only: it lights no wall, key or plate and
    // plays no echo, so it shows which way the exit is without mapping
    // the room for the player.
    //
    // Its own mesh and renderer, so the player's waves (WaveSystem,
    // WaveRendererGpu) and their counts stay exactly as they were. The
    // ring animation uses the shader globals WaveRendererGpu sets every
    // frame; only the colour is set here, per renderer.
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class ExitWaves : MonoBehaviour
    {
        // Ring brightness against the player's wave (1).
        public const float Strength = 0.55f;

        private static readonly int RingColorId = Shader.PropertyToID("_RingColor");

        private FloorMarker _exit;
        private TuningAsset _tuning;
        private Mesh _mesh;
        private MeshRenderer _renderer;
        private float _startedAt = float.NegativeInfinity;
        private readonly System.Collections.Generic.List<VisibleInterval> _intervals = new System.Collections.Generic.List<VisibleInterval>();
        private readonly System.Collections.Generic.List<Vector3> _verts = new System.Collections.Generic.List<Vector3>();
        private readonly System.Collections.Generic.List<Vector4> _uv0 = new System.Collections.Generic.List<Vector4>();
        private readonly System.Collections.Generic.List<int> _tris = new System.Collections.Generic.List<int>();

        public int Waves { get; private set; }
        public bool Showing => _renderer != null && _renderer.enabled;

        public static ExitWaves Attach(FloorMarker exit, TuningAsset tuning, WaveRendererGpu playerWaves)
        {
            if (exit == null || tuning == null || playerWaves == null || playerWaves.material == null) return null;
            var go = new GameObject("ExitWaves");
            go.transform.SetParent(exit.transform, false);
            // Mesh vertices are in world space, like the player's waves.
            go.transform.position = Vector3.zero;
            go.transform.rotation = Quaternion.identity;
            go.layer = playerWaves.gameObject.layer;
            var waves = go.AddComponent<ExitWaves>();
            waves._exit = exit;
            waves._tuning = tuning;
            waves._mesh = new Mesh { name = "ExitWaveMesh" };
            go.GetComponent<MeshFilter>().mesh = waves._mesh;
            waves._renderer = go.GetComponent<MeshRenderer>();
            waves._renderer.sharedMaterial = playerWaves.material;
            var playerRenderer = playerWaves.GetComponent<MeshRenderer>();
            if (playerRenderer != null)
            {
                waves._renderer.sortingLayerID = playerRenderer.sortingLayerID;
                waves._renderer.sortingOrder = playerRenderer.sortingOrder;
            }
            waves._renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            waves._renderer.receiveShadows = false;
            var block = new MaterialPropertyBlock();
            block.SetColor(RingColorId, FloorMarker.ExitColour);
            waves._renderer.SetPropertyBlock(block);
            waves._renderer.enabled = false;
            exit.BeaconPinged += waves.Emit;
            return waves;
        }

        public void OnDestroy()
        {
            if (_exit != null) _exit.BeaconPinged -= Emit;
            if (_mesh != null) Destroy(_mesh);
        }

        // One ring from the exit: its visibility fan, rebuilt once per
        // twinkle (every 2.5 s), never per frame.
        public void Emit()
        {
            if (_exit == null || _exit.Room == null) return;
            float life = _tuning.LifeDistance;
            var poly = Visibility.Compute(_exit.Center, _exit.Room.Segments, life, _intervals);
            var fan = poly.Vertices;
            int n = fan.Length;
            if (n < 3) return;

            float now = ClockDriver.EchoClock.Now;
            var o = poly.Origin;
            _verts.Clear();
            _uv0.Clear();
            _tris.Clear();
            _verts.Add(new Vector3(o.X, o.Y, 0f));
            _uv0.Add(new Vector4(o.X, o.Y, now, Strength));
            for (int i = 0; i < n; i++)
            {
                _verts.Add(new Vector3(fan[i].X, fan[i].Y, 0f));
                _uv0.Add(new Vector4(o.X, o.Y, now, Strength));
            }
            for (int i = 1; i < n; i++)
            {
                _tris.Add(0);
                _tris.Add(i);
                _tris.Add(i + 1);
            }
            _tris.Add(0);
            _tris.Add(n);
            _tris.Add(1);

            _mesh.Clear();
            _mesh.SetVertices(_verts);
            _mesh.SetUVs(0, _uv0);
            _mesh.SetTriangles(_tris, 0);
            _mesh.RecalculateBounds();
            _startedAt = now;
            _renderer.enabled = true;
            Waves++;
        }

        public void Update()
        {
            // Draw only while the ring is out (it covers the fan).
            if (_renderer.enabled && ClockDriver.EchoClock.Now - _startedAt > _tuning.lifeSeconds)
                _renderer.enabled = false;
        }
    }
}
