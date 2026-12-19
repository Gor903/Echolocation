using System.Collections.Generic;
using UnityEngine;
using EchoLocation.Core;

namespace EchoLocation.Game
{
    // Something on the floor: the exit (warm square, heartbeat light), a key (small
    // pink diamond) or a pressure plate (teal square). Like a wall, it is
    // dark until a wave reaches it with a clear line from the press point;
    // then it lights (with a soft chime from where it is), holds, fades,
    // and leaves a faint trail like the walls' memory. It never blocks the
    // wave or the player. Built at runtime by LevelRunner.
    public class FloorMarker : MonoBehaviour
    {
        public static readonly Color ExitColour = new Color(1f, 0.93f, 0.72f, 1f);
        public static readonly Color PlateColour = new Color(0.45f, 0.95f, 0.85f, 1f);

        private Vec2 _center;
        private Color _colour;
        private TuningAsset _tuning;
        private RoomBuilder _room;
        private SpriteRenderer _frame;
        private SpriteRenderer _glow;
        private AudioSource _chime;
        private readonly List<VisibleInterval> _intervals = new List<VisibleInterval>();

        private float _revealAt = float.NegativeInfinity;
        private bool _chimePending;

        public bool EverRevealed { get; private set; }
        public float Brightness { get; private set; }
        // Lit at full brightness regardless of waves (a plate being held
        // down, or a latched plate).
        public bool ForceLit { get; set; }

        // The exit only (CreateGoal): lights only when its echo is back at
        // the player, its light beats like a heart, and from the start it gives a soft
        // twinkle every BeaconSeconds that the player can follow by ear
        // (louder when near, panned left/right, muffled behind walls).
        public bool IsGoal { get; private set; }
        public bool BeaconOn { get; set; }
        public int BeaconPings { get; private set; }
        // Fired with every twinkle, sound on or off (ExitWaves listens).
        public event System.Action BeaconPinged;
        public Vec2 Center => _center;
        public RoomBuilder Room => _room;
        public const float BeaconSeconds = 2.5f;
        private Transform _listener;
        private AudioSource _beacon;
        private float _nextPing;

        // With each twinkle a small warm light shows beside the player, on
        // the exit's side (straight line), then fades (Gor, 18 Dec): a hint
        // of which way to go. Dimmer when the exit is behind walls.
        public const float HintDistance = 0.55f;
        public const float HintSeconds = 1.2f;
        private Transform _hint;
        private SpriteRenderer _hintGlow;
        private SpriteRenderer _hintDot;
        private float _hintAt = float.NegativeInfinity;
        private float _hintStrength;
        public float HintBrightness { get; private set; }
        public Vector2 HintPosition => _hint != null ? (Vector2)_hint.position : Vector2.zero;

        public static FloorMarker CreateGoal(Transform parent, Vec2 center, float size, TuningAsset tuning, RoomBuilder room, Transform listener)
        {
            var marker = Create("Exit", parent, center, size, ExitColour, diamond: false, chimePitch: 1f, tuning, room);
            marker.IsGoal = true;
            marker.BeaconOn = true;
            marker._listener = listener;
            marker._beacon = marker.gameObject.AddComponent<AudioSource>();
            marker._beacon.playOnAwake = false;
            marker._beacon.spatialBlend = 0f;
            marker._beacon.clip = BuildTwinkle();
            marker._nextPing = Time.time + 1f;
            marker._hint = new GameObject("ExitHint").transform;
            marker._hint.SetParent(marker.transform, false);
            marker._hintGlow = MakeHintSprite(marker._hint, "Glow", ProceduralSprites.SoftGlow(), 0.6f, 10);
            marker._hintDot = MakeHintSprite(marker._hint, "Dot", ProceduralSprites.SoftDot(), 0.09f, 10);
            marker.ApplyHint();
            marker.Apply(0f);
            return marker;
        }

        public static FloorMarker Create(string name, Transform parent, Vec2 center, float size, Color colour,
            bool diamond, float chimePitch, TuningAsset tuning, RoomBuilder room)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = center.ToUnity();
            if (diamond) go.transform.rotation = Quaternion.Euler(0f, 0f, 45f);
            var marker = go.AddComponent<FloorMarker>();
            marker._center = center;
            marker._colour = colour;
            marker._tuning = tuning;
            marker._room = room;

            marker._glow = MakeSprite(go.transform, "Glow", ProceduralSprites.SquareGlow(), size * 1.8f, 4);
            marker._frame = MakeSprite(go.transform, "Frame", ProceduralSprites.SquareFrame(), size, 5);

            marker._chime = go.AddComponent<AudioSource>();
            marker._chime.playOnAwake = false;
            marker._chime.spatialBlend = 1f;
            marker._chime.minDistance = 1f;
            marker._chime.maxDistance = Mathf.Max(10f, tuning.LifeDistance);
            marker._chime.rolloffMode = AudioRolloffMode.Linear;
            marker._chime.clip = BuildChime();
            marker._chime.pitch = chimePitch;
            marker._chime.volume = 0.35f;

            marker.Apply(0f);
            return marker;
        }

        private static SpriteRenderer MakeHintSprite(Transform parent, string name, Sprite sprite, float size, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            float world = Mathf.Max(0.01f, sprite.bounds.size.x);
            go.transform.localScale = new Vector3(size / world, size / world, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            return sr;
        }

        private static SpriteRenderer MakeSprite(Transform parent, string name, Sprite sprite, float size, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localScale = new Vector3(size, size, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            return sr;
        }

        // Called once per wave, with where it was sent from.
        public void OnWave(Vector2 origin)
        {
            float life = _tuning.LifeDistance;
            float distance = Vector2.Distance(origin, _center.ToUnity());
            if (distance > life) return;

            var poly = Visibility.Compute(origin.ToCore(), _room.Segments, life, _intervals);
            if (!Visibility.IsVisible(poly, _center)) return;

            float hitAt = ClockDriver.EchoClock.Now + distance / Mathf.Max(0.01f, _tuning.waveSpeed);
            if (IsGoal)
            {
                // The exit shows only once its echo is back at the player
                // (Gor, 18 Dec), like a wall: wait for the hit, then for the
                // echo to travel to the player (UpdateEcho).
                _goalHitAt = hitAt;
                _goalEchoAt = float.PositiveInfinity;
                return;
            }
            _revealAt = hitAt;
            _chimePending = true;
        }

        // The goal's echo: once the wave hits it, the echo heads for the
        // player; when it gets there the exit lights, if the player can
        // see it then and the echo hasn't run out.
        private float _goalHitAt = float.PositiveInfinity;
        private float _goalEchoAt = float.PositiveInfinity;

        private void UpdateEcho(float now)
        {
            if (_listener == null) return;
            if (now >= _goalHitAt)
            {
                float hit = _goalHitAt;
                _goalHitAt = float.PositiveInfinity;
                float back = Vector2.Distance(_listener.position, _center.ToUnity());
                _goalEchoAt = hit + back / Mathf.Max(0.01f, _tuning.waveSpeed);
            }
            if (now < _goalEchoAt) return;
            _goalEchoAt = float.PositiveInfinity;
            Vector2 player = _listener.position;
            float d = Vector2.Distance(player, _center.ToUnity());
            float life = _tuning.LifeDistance;
            if (d > life) return;
            var poly = Visibility.Compute(player.ToCore(), _room.Segments, life, _intervals);
            if (!Visibility.IsVisible(poly, _center)) return;
            _revealAt = now;
            _chimePending = true;
        }

        public void Update()
        {
            float now = ClockDriver.EchoClock.Now;
            if (IsGoal)
            {
                UpdateBeacon();
                UpdateEcho(now);
                ApplyHint();
            }
            float age = now - _revealAt;
            if (age < 0f)
            {
                // Not reached yet: keep showing whatever memory is left.
                Apply(TrailBrightness(now));
                return;
            }

            if (_chimePending)
            {
                _chimePending = false;
                EverRevealed = true;
                if (_chime.clip != null) _chime.Play();
            }

            float b = MemoryCurve.Brightness(age, _tuning.holdSeconds, _tuning.fadeSeconds);
            Apply(Mathf.Max(b, TrailBrightness(now)));
        }

        // After hold+fade the exit stays faintly visible, like the walls'
        // trail, then that fades too.
        private float TrailBrightness(float now)
        {
            if (!EverRevealed) return 0f;
            float since = now - (_revealAt + _tuning.holdSeconds + _tuning.fadeSeconds);
            if (since < 0f) return _tuning.trailFloor;
            float fade = Mathf.Max(0.01f, _tuning.trailFadeSeconds);
            return _tuning.trailFloor * Mathf.Clamp01(1f - since / fade);
        }

        private void UpdateBeacon()
        {
            if (!BeaconOn || _beacon == null || Time.time < _nextPing) return;
            _nextPing = Time.time + BeaconSeconds;
            BeaconPings++;
            BeaconPinged?.Invoke();
            if (_listener == null) return;
            Vector2 from = _listener.position;
            Vector2 to = _center.ToUnity();
            float d = Vector2.Distance(from, to);
            float volume = 0.22f * Mathf.Lerp(1f, 0.15f, Mathf.Clamp01(d / 16f));
            // Through a wall it sounds further off.
            var poly = Visibility.Compute(from.ToCore(), _room.Segments, Mathf.Max(d + 1f, 1f), _intervals);
            bool inSight = Visibility.IsVisible(poly, _center);
            if (!inSight) volume *= 0.45f;
            if (d > HintDistance + 0.3f)
            {
                _hintAt = Time.time;
                _hintStrength = inSight ? 1f : 0.55f;
            }
            // Settings can switch the twinkle's sound off; the hint light
            // and the exit's waves (ExitWaves) stay.
            if (!SoundSettings.ExitTwinkle) return;
            _beacon.panStereo = Mathf.Clamp((to.x - from.x) / 5f, -0.85f, 0.85f);
            _beacon.PlayOneShot(_beacon.clip, volume);
        }

        // Rises fast, then fades over HintSeconds; follows the player.
        private void ApplyHint()
        {
            if (_hint == null) return;
            float age = Time.time - _hintAt;
            float b = age < 0f || age > HintSeconds ? 0f
                : _hintStrength * Mathf.Clamp01(age / 0.12f) * (1f - age / HintSeconds);
            HintBrightness = b;
            if (_listener != null)
            {
                Vector2 from = _listener.position;
                Vector2 dir = _center.ToUnity() - from;
                if (dir.sqrMagnitude > 1e-6f) dir.Normalize();
                _hint.position = from + dir * HintDistance;
                _hint.rotation = Quaternion.identity;
            }
            var c = _colour;
            _hintGlow.color = new Color(c.r, c.g, c.b, 0.55f * b);
            _hintDot.color = new Color(c.r, c.g, c.b, 0.9f * b);
        }

        private void Apply(float brightness)
        {
            if (ForceLit) brightness = 1f;
            Brightness = brightness;
            if (IsGoal)
            {
                ApplyGoal(brightness);
                return;
            }
            // A slow breath so a lit exit reads as "alive", not as furniture.
            float pulse = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 3f);
            var c = _colour;
            _frame.color = new Color(c.r, c.g, c.b, brightness * pulse);
            _glow.color = new Color(c.r, c.g, c.b, 0.45f * brightness * pulse);
        }

        // The exit: the same warm square, its light beating like a heart
        // (Core.HeartBeat: a strong beat and a softer one, then a rest).
        // Only the light pulses, never the size (Gor, 18 Dec). It shows
        // only while lit by an echo, then fades into the trail like a wall.
        private void ApplyGoal(float brightness)
        {
            float beat = HeartBeat.Light(Time.time);
            var c = _colour;
            _frame.color = new Color(c.r, c.g, c.b, brightness * (0.55f + 0.45f * beat));
            _glow.color = new Color(c.r, c.g, c.b, 0.45f * brightness * (0.3f + 0.7f * beat));
        }

        // The exit's little sound: two soft high notes, like a star
        // twinkling. Quiet, so it guides without covering the echoes.
        private static AudioClip _twinkleClip;

        private static AudioClip BuildTwinkle()
        {
            if (_twinkleClip != null) return _twinkleClip;
            const int rate = 44100;
            const float seconds = 0.6f;
            int n = (int)(rate * seconds);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float a = Mathf.Clamp01(t * 120f) * Mathf.Exp(-t * 9f);
                float t2 = t - 0.09f;
                float b = t2 > 0f ? Mathf.Clamp01(t2 * 120f) * Mathf.Exp(-t2 * 7f) : 0f;
                data[i] = 0.5f * a * Mathf.Sin(2f * Mathf.PI * 1567.98f * t)
                        + 0.45f * b * Mathf.Sin(2f * Mathf.PI * 2093f * t)
                        + 0.1f * b * Mathf.Sin(2f * Mathf.PI * 4186f * t);
            }
            var clip = AudioClip.Create("ExitTwinkle", n, 1, rate, false);
            clip.SetData(data, 0);
            _twinkleClip = clip;
            return clip;
        }

        // Two bright partials with a quick decay: a small bell, clearly not
        // a wall echo.
        private static AudioClip _chimeClip;

        private static AudioClip BuildChime()
        {
            if (_chimeClip != null) return _chimeClip;
            const int rate = 44100;
            const float seconds = 0.7f;
            int n = (int)(rate * seconds);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float env = Mathf.Exp(-t * 6f) * Mathf.Clamp01(t * 200f);
                data[i] = env * (0.6f * Mathf.Sin(2f * Mathf.PI * 1318.5f * t) + 0.4f * Mathf.Sin(2f * Mathf.PI * 1975.5f * t));
            }
            var clip = AudioClip.Create("ExitChime", n, 1, rate, false);
            clip.SetData(data, 0);
            _chimeClip = clip;
            return clip;
        }
    }
}
