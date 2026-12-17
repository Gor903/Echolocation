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
        public float waveSpeed = 2f;
        public int rayCount = 480;
        public int ringCount = 4;
        public float[] ringStrengths = { 1f, 0.6f, 0.35f, 0.18f };
        public float ringSpacingPx = 7f;
        public float lineWidthPx = 1.5f;
        public float lifeSeconds = 1f;
        public float bounceKeep = 0.6f;
        public int maxDrawnBounces = 1;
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
        public int maxExtraRays = 2000;
        public int maxConcurrentWaves = 1;
        public int audioVoiceCap = 16;
        public int maxLineCastsPerFrame = 64;
        public float distanceFadeStart = 0f;

        // Concave-corner interference (docs/ECHO-WAVE-LIFECYCLE.md phase 1
        // "the reverse case") - see Assets/Core/Interference.cs.
        public float interferenceWavelength = 1.0f;
        public float interferenceDepth = 1.0f;
        public float interferenceRadius = 2.0f;
        public float interferenceRevealFloor = 0.35f;
        public float interferenceMinGain = 0.0f;
        public float interferenceMaxGain = 1.8f;

        // Perceptual exponent on the shared visual/audio fade curve so
        // distant echoes don't go silent too fast (one shared fadeStart,
        // see Assets/Core/EchoAudioMath.cs).
        public float audioFadeGamma = 0.5f;

        // WallRuler (always-on measurement overlay, debug scenes only - no
        // longer built into the shipping Gameplay scene): a minor tick
        // every world unit, a labelled major tick every 5th one - dense
        // enough to read precisely, sparse enough for the labels not to
        // overlap along this room's shortest wall (~4 units).
        public float rulerMinorIntervalWorld = 1f;
        public int rulerMajorEvery = 5;
        public float rulerMinorTickLengthPx = 6f;
        public float rulerMajorTickLengthPx = 14f;
        public float rulerDigitSizePx = 16f;

        // SurfaceMemory's revealed-wall stripe: a wide band (not a hairline)
        // spanning from the room-facing edge (crisp, full brightness) out
        // across this width toward the exterior side, where it fades to 0
        // along an exponential curve (Assets/Core/GradientFalloff.cs), not
        // a straight ramp - a glow, not a tape-measure line.
        public float revealStripeWidthPx = 30f;
        public Color revealColor = new Color(0.25f, 0.85f, 0.95f, 1f);
        public int revealGradientSteps = 8;
        public float revealGradientDecay = 4.5f;

        // Stage 2 (SurfaceMemoryGpu, side-by-side with SurfaceMemory - D1):
        // default false keeps the game byte-for-byte identical until a
        // human confirms the two renderers' screenshots match.
        public bool useGpuSurfaceMemory = false;
        // Longest a single reveal-strip chunk may be, in world metres - the
        // mesh is rebuilt once per press, never per frame, so this only
        // bounds how curved a long wall's lit stretch can look.
        public float revealChunkMeters = 0.5f;
        // Flat brightness the trail (slot 4, SurfaceTrail.mat) renders a
        // long-forgotten stretch at, instead of fading all the way to 0 -
        // "the wall is still there" even once its own hold+fade has lapsed.
        public float trailFloor = 0.12f;
        // How long the trail holds at trailFloor before fading to 0,
        // counted from the moment the live hold+fade cycle ends - set at
        // the user's request so an old memory doesn't linger forever.
        public float trailFadeSeconds = 15f;
        // Sides in the regular polygon RoomSegmentsFactory stands the
        // pillar's circle in for (RoomSegments.Ngon) - reserved for Stage 2's
        // own consumers; RoomSegmentsFactory.From's own default (16) already
        // matches this value.
        public int pillarSegmentCount = 16;
        // Stage 3 (visibility-polygon refactor, D1): side-by-side with the
        // ray-fan WaveRenderer, picked by GameBootstrap. Default false - the
        // game is byte-for-byte unchanged until this flips. Not mirrored
        // into Core.TuningData: only Game-layer code (WaveSystem,
        // WaveRendererGpu) reads it.
        public bool useGpuWaveRenderer = false;

        // Extra attenuation on a reflected wave's ring fan, on top of
        // bounceKeep * reflectivity - mirror rings read as visually
        // secondary to the direct wave, not just dimmer by the same amount
        // reflectivity already implies.
        public float mirrorStrengthScale = 0.5f;

        // findings.txt: a wave stays visible for its whole life, getting
        // dimmer and thinner. GPU ring only (WaveRendererGpu/WaveRing.shader,
        // via WaveMath.RingLifeAlpha/RingWidthScale): the alpha the ring
        // lands on at the end of life (never fading to nothing early), and
        // its line width at the end of life as a fraction of lineWidthPx.
        public float ringMinAlpha = 0.25f;
        public float ringEndWidthScale = 0.6f;

        // Stage 4 (visibility-polygon refactor, D1): side-by-side with the
        // raycast/FacesPlayer gating EchoScheduler still carries - default
        // false, the game is byte-for-byte unchanged until this flips. Not
        // mirrored into Core.TuningData: only Game-layer code (EchoScheduler)
        // reads it.
        public bool useVisibilityGating = false;
        // How far the player must move before EchoScheduler recomputes its
        // own visibility polygon for the gated RevealAt check - recomputing
        // every frame regardless of movement would repeat Visibility.Compute's
        // own cost for nothing.
        public float playerMoveEpsilon = 0.1f;
        // Number of pre-filtered click-clip variants EchoAudio bakes in
        // Awake() (one-pole low-pass at a fixed cutoff each), selected per
        // echo by EchoAudioMath.ClipVariant instead of a live AudioLowPassFilter.
        public int clipVariantCount = 4;

        public TuningData ToCore() => new TuningData
        {
            WaveSpeed = waveSpeed,
            RayCount = rayCount,
            RingCount = ringCount,
            RingStrengths = ringStrengths,
            RingSpacingPx = ringSpacingPx,
            LineWidthPx = lineWidthPx,
            LifeSeconds = lifeSeconds,
            BounceKeep = bounceKeep,
            // Only two values are meaningful since step 2 removed second-
            // order reflection: 0 (direct only) or 1 (single reflection).
            MaxDrawnBounces = Mathf.Clamp(maxDrawnBounces, 0, 1),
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
            MaxExtraRays = maxExtraRays,
            MaxConcurrentWaves = maxConcurrentWaves,
            AudioVoiceCap = audioVoiceCap,
            MaxLineCastsPerFrame = maxLineCastsPerFrame,
            DistanceFadeStart = distanceFadeStart,
            InterferenceWavelength = interferenceWavelength,
            InterferenceDepth = interferenceDepth,
            InterferenceRadius = interferenceRadius,
            InterferenceRevealFloor = interferenceRevealFloor,
            InterferenceMinGain = interferenceMinGain,
            InterferenceMaxGain = interferenceMaxGain,
            AudioFadeGamma = audioFadeGamma,
        };
    }
}
