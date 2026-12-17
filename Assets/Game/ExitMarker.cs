using System.Collections.Generic;
using UnityEngine;
using EchoLocation.Core;

namespace EchoLocation.Game
{
    // The level's exit: a warm white square on the floor. Like a wall, it
    // is dark until a wave reaches it with a clear line from the press
    // point; then it lights (with a soft chime from where it is), holds,
    // fades, and leaves a faint trail like the walls' memory. It never
    // blocks the wave or the player. Built at runtime by LevelRunner.
    public class ExitMarker : MonoBehaviour
    {
        public static readonly Color Colour = new Color(1f, 0.93f, 0.72f, 1f);

        private LevelExit _exit;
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

        public static ExitMarker Create(Transform parent, LevelExit exit, TuningAsset tuning, RoomBuilder room)
        {
            var go = new GameObject("Exit");
            go.transform.SetParent(parent, false);
            go.transform.position = exit.Center.ToUnity();
            var marker = go.AddComponent<ExitMarker>();
            marker._exit = exit;
            marker._tuning = tuning;
            marker._room = room;

            marker._glow = MakeSprite(go.transform, "Glow", ProceduralSprites.SquareGlow(), exit.Size * 1.8f, 4);
            marker._frame = MakeSprite(go.transform, "Frame", ProceduralSprites.SquareFrame(), exit.Size, 5);

            marker._chime = go.AddComponent<AudioSource>();
            marker._chime.playOnAwake = false;
            marker._chime.spatialBlend = 1f;
            marker._chime.minDistance = 1f;
            marker._chime.maxDistance = Mathf.Max(10f, tuning.LifeDistance);
            marker._chime.rolloffMode = AudioRolloffMode.Linear;
            marker._chime.clip = BuildChime();
            marker._chime.volume = 0.35f;

            marker.Apply(0f);
            return marker;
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
            float distance = Vector2.Distance(origin, _exit.Center.ToUnity());
            if (distance > life) return;

            var poly = Visibility.Compute(origin.ToCore(), _room.Segments, life, _intervals);
            if (!Visibility.IsVisible(poly, _exit.Center)) return;

            _revealAt = ClockDriver.EchoClock.Now + distance / Mathf.Max(0.01f, _tuning.waveSpeed);
            _chimePending = true;
        }

        public void Update()
        {
            float now = ClockDriver.EchoClock.Now;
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

        private void Apply(float brightness)
        {
            Brightness = brightness;
            // A slow breath so a lit exit reads as "alive", not as furniture.
            float pulse = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 3f);
            var c = Colour;
            _frame.color = new Color(c.r, c.g, c.b, brightness * pulse);
            _glow.color = new Color(c.r, c.g, c.b, 0.45f * brightness * pulse);
        }

        // Two bright partials with a quick decay: a small bell, clearly not
        // a wall echo.
        private static AudioClip BuildChime()
        {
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
            return clip;
        }
    }
}
