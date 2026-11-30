using UnityEngine;
using EchoLocation.Core;

namespace EchoLocation.Game
{
    // The ScriptableObject half of "settings are code": wraps Core.TuningData
    // so every numeric constant can be edited as an asset without a checkbox
    // anyone has to remember to tick.
    [CreateAssetMenu(fileName = "Tuning", menuName = "EchoLocation/Tuning")]
    public class TuningAsset : ScriptableObject
    {
        public float waveSpeed = 4f;
        public int rayCount = 480;
        public int ringCount = 4;
        public float[] ringStrengths = { 1f, 0.6f, 0.35f, 0.18f };
        public float ringSpacingPx = 7f;
        public float lineWidthPx = 1.5f;
        public float lifeDistanceFactor = 1.5f;
        public float bounceKeep = 0.6f;
        public int maxDrawnBounces = 2;
        public float holdSeconds = 4f;
        public float fadeSeconds = 3f;
        public float voiceCooldown = 0.5f;
        public float moveSpeed = 2.2f;
        public float playerRadius = 0.3f;
        public int objectCountMin = 5;
        public int objectCountMax = 8;
        public float sampleSpacing = 0.25f;
        public float maxSegment = 1.5f;
        public int bisectSteps = 6;
        public int fanCount = 10;
        public int maxExtraRays = 2000;
        public int maxConcurrentWaves = 4;
        public int audioVoiceCap = 24;
        public int maxLineCastsPerFrame = 64;
        public float distanceFadeStart = 0.6f;

        public TuningData ToCore() => new TuningData
        {
            WaveSpeed = waveSpeed,
            RayCount = rayCount,
            RingCount = ringCount,
            RingStrengths = ringStrengths,
            RingSpacingPx = ringSpacingPx,
            LineWidthPx = lineWidthPx,
            LifeDistanceFactor = lifeDistanceFactor,
            BounceKeep = bounceKeep,
            MaxDrawnBounces = maxDrawnBounces,
            HoldSeconds = holdSeconds,
            FadeSeconds = fadeSeconds,
            VoiceCooldown = voiceCooldown,
            MoveSpeed = moveSpeed,
            PlayerRadius = playerRadius,
            ObjectCountMin = objectCountMin,
            ObjectCountMax = objectCountMax,
            SampleSpacing = sampleSpacing,
            MaxSegment = maxSegment,
            BisectSteps = bisectSteps,
            FanCount = fanCount,
            MaxExtraRays = maxExtraRays,
            MaxConcurrentWaves = maxConcurrentWaves,
            AudioVoiceCap = audioVoiceCap,
            MaxLineCastsPerFrame = maxLineCastsPerFrame,
            DistanceFadeStart = distanceFadeStart,
        };
    }
}
