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
        private AudioClip[] _clipVariants;
        private AudioSource _ownVoiceSource;
        private AudioClip _ownVoiceClip;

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
            BuildClips(SoundSettings.Current);

            int cap = Mathf.Max(1, tuning.audioVoiceCap);
            _pool = new AudioSource[cap];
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
                src.clip = _clipVariants[0];
                _pool[i] = src;
            }

            var ownGo = new GameObject("OwnVoice");
            ownGo.transform.SetParent(transform, false);
            _ownVoiceSource = ownGo.AddComponent<AudioSource>();
            _ownVoiceSource.playOnAwake = false;
            _ownVoiceSource.spatialBlend = 0f;
            _ownVoiceSource.clip = _ownVoiceClip;
        }

        public void OnEnable() => SoundSettings.Changed += OnSoundChanged;

        public void OnDisable() => SoundSettings.Changed -= OnSoundChanged;

        private void OnSoundChanged(EchoSound sound)
        {
            if (_pool != null)
            {
                foreach (var src in _pool) { src.Stop(); src.clip = null; }
            }
            if (_ownVoiceSource != null) { _ownVoiceSource.Stop(); _ownVoiceSource.clip = null; }
            BuildClips(sound);
            if (_ownVoiceSource != null) _ownVoiceSource.clip = _ownVoiceClip;
        }

        // Builds the call clip and the per-cutoff echo clips for the chosen
        // sound. Called in Awake and again whenever the player picks
        // another sound in the menu; echo voices pick their clip at each
        // TriggerEcho, so they switch over on the next echo.
        private void BuildClips(EchoSound sound)
        {
            if (_clipVariants != null)
            {
                foreach (var old in _clipVariants) if (old != null) Destroy(old);
            }
            if (_ownVoiceClip != null) Destroy(_ownVoiceClip);

            int variantCount = Mathf.Clamp(tuning.clipVariantCount, 1, EchoAudioMath.BakedCutoffsHz.Length);
            _clipVariants = new AudioClip[variantCount];
            for (int v = 0; v < variantCount; v++)
            {
                _clipVariants[v] = BuildEchoClip(sound, EchoAudioMath.BakedCutoffsHz[v]);
            }
            _ownVoiceClip = BuildCallClip(sound);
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
            float volume = EchoAudioMath.Volume(baseVolume: 1f, bounces, distance, life, reflectivity * interferenceGain,
                tuning.distanceFadeStart, tuning.audioFadeGamma);
            if (volume < 0.01f) return;

            int slot = FindVoiceSlot(volume);
            if (slot < 0) return;

            var src = _pool[slot];
            src.transform.position = position;
            src.pitch = MaterialPitch[Mathf.Clamp(materialId, 0, MaterialPitch.Length - 1)];
            src.volume = Mathf.Clamp01(volume);
            float cutoffHz = EchoAudioMath.CutoffHz(distance, life, bounces);
            src.clip = _clipVariants[EchoAudioMath.ClipVariant(cutoffHz, _clipVariants.Length)];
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

        private const int SampleRate = 44100;

        // The player's own call for the chosen sound (Core.EchoSounds).
        public static AudioClip BuildCallClip(EchoSound sound)
        {
            var data = EchoSounds.Call(sound, SampleRate);
            var clip = AudioClip.Create($"EchoCall_{sound}", data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // Stage 4: the per-distance low-pass is baked into each echo clip,
        // once per cutoff in BakedCutoffsHz, instead of a live
        // AudioLowPassFilter per voice; far/bounced echoes get the
        // lower-cutoff variants and so sound duller.
        private static AudioClip BuildEchoClip(EchoSound sound, float cutoffHz)
        {
            var data = EchoSounds.Echo(sound, SampleRate);
            EchoSounds.LowPass(data, cutoffHz, SampleRate);
            var clip = AudioClip.Create($"EchoReturn_{sound}_{cutoffHz:F0}Hz", data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
