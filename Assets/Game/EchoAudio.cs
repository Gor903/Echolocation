using UnityEngine;
using EchoLocation.Core;

namespace EchoLocation.Game
{
    // One pooled, position-driven AudioSource per concurrent echo. Volume and
    // low-pass come from Core.EchoAudioMath; direction/distance perception
    // comes from Unity's built-in spatialBlend panner (docs/CONTRACT.md §5 -
    // the deliberate Steam-Audio simplification), via the listener rig on
    // CameraRig.
    public class EchoAudio : MonoBehaviour
    {
        public TuningAsset tuning;
        public RoomBuilder room;

        // index 0 = wall; 1..5 = Box, Table, Pillar, Chair, Shelf (RoomBuilder's enum order).
        private static readonly float[] MaterialReflectivity = { 1.0f, 0.8f, 0.7f, 0.9f, 0.5f, 0.6f };
        private static readonly float[] MaterialPitch = { 1.0f, 0.9f, 0.95f, 1.15f, 1.3f, 1.05f };
        // Same index convention - index 0 is never actually drawn with this
        // colour (SurfaceMemoryGpu uses tuning.revealColor for a wall edge
        // instead, see RoomSegmentsFactory's MaterialId 0), kept here only
        // so the table stays index-aligned with the other two.
        private static readonly Color[] MaterialColor =
        {
            new Color(0.25f, 0.85f, 0.95f, 1f),
            new Color(0.95f, 0.55f, 0.25f, 1f),
            new Color(0.80f, 0.70f, 0.30f, 1f),
            new Color(0.60f, 0.60f, 0.65f, 1f),
            new Color(0.55f, 0.35f, 0.85f, 1f),
            new Color(0.35f, 0.75f, 0.45f, 1f),
        };

        private AudioSource[] _pool;
        private AudioLowPassFilter[] _lowPass;
        private AudioClip _clickClip;
        private AudioSource _ownVoiceSource;

        public int EventsPlayed { get; private set; }

        // Table lookup for callers resolving an OBJECT edge's reflectivity
        // (wall edges now get their real per-edge value from RoomBuilder
        // instead - index 0 here is only the "no layout value supplied"
        // fallback, see TriggerEcho's own comment).
        public static float ReflectivityOf(int materialId) =>
            MaterialReflectivity[Mathf.Clamp(materialId, 0, MaterialReflectivity.Length - 1)];

        // SurfaceMemoryGpu's per-material hue for an object edge (a wall
        // edge, materialId 0, uses tuning.revealColor instead - see the
        // mesh COLOR channel comment on SurfaceMemoryGpu.ColorFor).
        public static Color ColorOf(int materialId) =>
            MaterialColor[Mathf.Clamp(materialId, 0, MaterialColor.Length - 1)];

        public void Awake()
        {
            _clickClip = GenerateClickClip();

            int cap = Mathf.Max(1, tuning.audioVoiceCap);
            _pool = new AudioSource[cap];
            _lowPass = new AudioLowPassFilter[cap];
            for (int i = 0; i < cap; i++)
            {
                var go = new GameObject($"EchoVoice_{i}");
                go.transform.SetParent(transform, false);
                var src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 1f;
                src.dopplerLevel = 0f;
                src.spread = 20f;
                src.minDistance = 1f;
                src.maxDistance = Mathf.Max(10f, WaveMath.LifeDistance(tuning.waveSpeed, tuning.lifeSeconds));
                src.rolloffMode = AudioRolloffMode.Linear;
                src.clip = _clickClip;
                _pool[i] = src;
                _lowPass[i] = go.AddComponent<AudioLowPassFilter>();
            }

            var ownGo = new GameObject("OwnVoice");
            ownGo.transform.SetParent(transform, false);
            _ownVoiceSource = ownGo.AddComponent<AudioSource>();
            _ownVoiceSource.playOnAwake = false;
            _ownVoiceSource.spatialBlend = 0f;
            _ownVoiceSource.clip = _clickClip;
        }

        public void PlayOwnVoice()
        {
            _ownVoiceSource.pitch = 1f;
            _ownVoiceSource.volume = 0.8f;
            _ownVoiceSource.Play();
        }

        // reflectivity is now always resolved by the caller (the real
        // per-edge value for a wall, EchoAudio.ReflectivityOf(materialId)
        // for an object edge) instead of being looked up here purely from
        // materialId - a wall's audio volume can no longer disagree with
        // its visual reveal strength.
        public void TriggerEcho(Vector2 position, int bounces, float distance, int materialId, float reflectivity, float interferenceGain = 1f)
        {
            float life = WaveMath.LifeDistance(tuning.waveSpeed, tuning.lifeSeconds);
            // One shared fadeStart with the visual fade (docs/ECHO-WAVE-LIFECYCLE.md
            // "Заметки": audio used to fade on a different curve than the
            // ring), with a perceptual gamma on top so distant echoes don't
            // go silent too fast - see Assets/Core/EchoAudioMath.cs.
            float volume = EchoAudioMath.Volume(baseVolume: 1f, bounces, distance, life, reflectivity,
                tuning.distanceFadeStart, tuning.audioFadeGamma, interferenceGain);
            if (volume < 0.01f) return;

            int slot = FindVoiceSlot(volume);
            if (slot < 0) return;

            var src = _pool[slot];
            src.transform.position = position;
            src.pitch = MaterialPitch[Mathf.Clamp(materialId, 0, MaterialPitch.Length - 1)];
            src.volume = Mathf.Clamp01(volume);
            _lowPass[slot].cutoffFrequency = EchoAudioMath.CutoffHz(distance, life, bounces);
            src.Play();
            EventsPlayed++;
        }

        private int FindVoiceSlot(float incomingVolume)
        {
            int quietestIdx = -1;
            float quietestVol = float.MaxValue;
            for (int i = 0; i < _pool.Length; i++)
            {
                if (!_pool[i].isPlaying) return i;
                if (_pool[i].volume < quietestVol)
                {
                    quietestVol = _pool[i].volume;
                    quietestIdx = i;
                }
            }
            return quietestVol < incomingVolume ? quietestIdx : -1;
        }

        private static AudioClip GenerateClickClip()
        {
            const int sampleRate = 44100;
            const float durationSeconds = 0.08f;
            int samples = Mathf.CeilToInt(sampleRate * durationSeconds);
            var clip = AudioClip.Create("EchoClick", samples, 1, sampleRate, false);

            var data = new float[samples];
            var rng = new System.Random(1);
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float envelope = Mathf.Exp(-t * 18f);
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                data[i] = noise * envelope;
            }
            clip.SetData(data, 0);
            return clip;
        }
    }
}
