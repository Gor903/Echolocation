using UnityEngine;
using EchoLocation.Core;

namespace EchoLocation.Game
{
    // A sound in the level (a dripping tap, a bell, a clock's tick, a low
    // hum). Each time it sounds, the sound travels at the wave's speed:
    // when it reaches the player it is heard (louder when near, panned
    // left/right, muffled behind walls), and the small coloured light
    // flashes only if the wave got there - within the wave's reach and in
    // the player's line of sight (Gor, 18 Dec). LevelRunner decides when it sounds and sends its wave
    // (WaveSystem.EmitSource); timed doors use one for their bell.
    public class SoundSourceMarker : MonoBehaviour
    {
        private Vec2 _center;
        private RoomBuilder _room;
        private TuningAsset _tuning;
        private Transform _listener;
        // Sounds on their way to the player: when they arrive, and how.
        private readonly System.Collections.Generic.List<(float at, SourceSound sound, float loudness, bool flash)> _travelling =
            new System.Collections.Generic.List<(float, SourceSound, float, bool)>();
        private SpriteRenderer _dot;
        private SpriteRenderer _glow;
        private AudioSource _audio;
        private Color _colour;
        private float _flashAt = float.NegativeInfinity;
        private readonly System.Collections.Generic.List<VisibleInterval> _intervals = new System.Collections.Generic.List<VisibleInterval>();

        public int Plays { get; private set; }
        // Times the light flashed: the wave reached the player in sight.
        public int Flashes { get; private set; }

        public static Color ColourOf(SourceSound sound)
        {
            switch (sound)
            {
                case SourceSound.Bell: return new Color(1f, 0.82f, 0.4f, 1f);
                case SourceSound.Tick: return new Color(0.9f, 0.95f, 1f, 1f);
                case SourceSound.Hum: return new Color(0.7f, 0.55f, 1f, 1f);
                default: return new Color(0.45f, 0.8f, 1f, 1f); // drip
            }
        }

        public static SoundSourceMarker Create(string name, Transform parent, Vec2 center, SourceSound look, RoomBuilder room, TuningAsset tuning, Transform listener)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = center.ToUnity();
            var m = go.AddComponent<SoundSourceMarker>();
            m._center = center;
            m._room = room;
            m._tuning = tuning;
            m._listener = listener;
            m._colour = ColourOf(look);
            m._glow = MakeSprite(go.transform, "Glow", ProceduralSprites.SoftGlow(), 1.4f, 4);
            m._dot = MakeSprite(go.transform, "Dot", ProceduralSprites.SoftDot(), 0.16f, 6);
            m._audio = go.AddComponent<AudioSource>();
            m._audio.playOnAwake = false;
            m._audio.spatialBlend = 0f;
            m.Apply();
            return m;
        }

        private static SpriteRenderer MakeSprite(Transform parent, string name, Sprite sprite, float size, int order)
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

        // Sounds once from here. It is heard, and (flash) lights the dot,
        // when its wave reaches the player.
        public void Sound(SourceSound sound, float loudness = 1f, bool flash = true)
        {
            Plays++;
            float travel = 0f;
            if (_listener != null && _tuning != null)
                travel = Vector2.Distance(_listener.position, _center.ToUnity()) / Mathf.Max(0.01f, _tuning.waveSpeed);
            _travelling.Add((Time.time + travel, sound, loudness, flash));
        }

        public void Update()
        {
            for (int i = _travelling.Count - 1; i >= 0; i--)
            {
                var s = _travelling[i];
                if (Time.time < s.at) continue;
                _travelling.RemoveAt(i);
                Arrive(s.sound, s.loudness, s.flash);
            }
            Apply();
        }

        private void Arrive(SourceSound sound, float loudness, bool flash)
        {
            if (_listener == null) return;
            Vector2 from = _listener.position;
            Vector2 to = _center.ToUnity();
            float d = Vector2.Distance(from, to);
            float life = _tuning != null ? _tuning.LifeDistance : 7.5f;
            var poly = Visibility.Compute(from.ToCore(), _room.Segments, Mathf.Max(d + 1f, 1f), _intervals);
            bool inSight = Visibility.IsVisible(poly, _center);
            if (flash && inSight && d <= life)
            {
                _flashAt = Time.time;
                Flashes++;
            }
            float volume = 0.5f * loudness * Mathf.Lerp(1f, 0.1f, Mathf.Clamp01(d / 14f));
            if (!inSight) volume *= 0.45f;
            _audio.panStereo = Mathf.Clamp((to.x - from.x) / 5f, -0.85f, 0.85f);
            _audio.PlayOneShot(SourceClips.Get(sound), volume);
        }

        private void Apply()
        {
            float f = Mathf.Exp(-(Time.time - _flashAt) * 2.5f);
            var c = _colour;
            _dot.color = new Color(c.r, c.g, c.b, 0.95f * f);
            _glow.color = new Color(c.r, c.g, c.b, 0.5f * f);
        }
    }

    // The sounds, synthesized once (no audio files).
    public static class SourceClips
    {
        private static readonly AudioClip[] Clips = new AudioClip[4];

        public static AudioClip Get(SourceSound sound)
        {
            int i = (int)sound;
            if (Clips[i] == null) Clips[i] = Build(sound);
            return Clips[i];
        }

        private static AudioClip Build(SourceSound sound)
        {
            const int rate = 44100;
            float seconds = sound == SourceSound.Bell ? 1.4f : sound == SourceSound.Hum ? 0.9f : sound == SourceSound.Tick ? 0.08f : 0.35f;
            int n = (int)(rate * seconds);
            var data = new float[n];
            var rng = new System.Random(11);
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float v;
                switch (sound)
                {
                    case SourceSound.Bell: // soft bell: a fundamental and two bell partials
                    {
                        float env = Mathf.Clamp01(t * 300f) * Mathf.Exp(-t * 3f);
                        v = env * (0.55f * Mathf.Sin(2f * Mathf.PI * 659.25f * t)
                                 + 0.25f * Mathf.Sin(2f * Mathf.PI * 659.25f * 2.76f * t) * Mathf.Exp(-t * 3f)
                                 + 0.15f * Mathf.Sin(2f * Mathf.PI * 659.25f * 5.4f * t) * Mathf.Exp(-t * 6f));
                        break;
                    }
                    case SourceSound.Tick: // clock tick: a click with a woody ring
                    {
                        float env = Mathf.Exp(-t * 90f);
                        v = env * (0.5f * (float)(rng.NextDouble() * 2 - 1) + 0.6f * Mathf.Sin(2f * Mathf.PI * 2400f * t));
                        break;
                    }
                    case SourceSound.Hum: // low hum swelling in and out
                    {
                        float env = Mathf.Sin(Mathf.PI * t / seconds);
                        v = env * (0.6f * Mathf.Sin(2f * Mathf.PI * 110f * t) + 0.3f * Mathf.Sin(2f * Mathf.PI * 220f * t)
                                 + 0.1f * Mathf.Sin(2f * Mathf.PI * 330f * t));
                        break;
                    }
                    default: // drip: a short rising "plip"
                    {
                        float f = 700f + 1600f * Mathf.Clamp01(t / 0.06f);
                        phase += 2f * Mathf.PI * f / rate;
                        float env = Mathf.Clamp01(t * 400f) * Mathf.Exp(-t * 25f);
                        v = env * Mathf.Sin(phase);
                        break;
                    }
                }
                data[i] = v;
            }
            var clip = AudioClip.Create("Source" + sound, n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
