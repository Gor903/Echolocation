using UnityEngine;
using EchoLocation.Core;

namespace EchoLocation.Game
{
    // Every tunable number in the game, edited as one asset
    // (Assets/Settings/Tuning.asset).
    [CreateAssetMenu(fileName = "Tuning", menuName = "EchoLocation/Tuning")]
    public class TuningAsset : ScriptableObject
    {
        public float waveSpeed = 2f;
        public float[] ringStrengths = { 1f, 0.6f, 0.35f, 0.18f };
        public float ringSpacingPx = 7f;
        public float lineWidthPx = 1.5f;
        public float lifeSeconds = 1f;
        public float bounceKeep = 0.6f;
        public float holdSeconds = 4f;
        public float fadeSeconds = 3f;
        public float voiceCooldown = 0.5f;
        public float moveSpeed = 2.2f;
        public float playerRadius = 0.15f;
        public int objectCountMax = 8;
        public int audioVoiceCap = 16;
        public float distanceFadeStart = 0f;

        // How far a wave travels in its life (metres).
        public float LifeDistance => WaveMath.LifeDistance(waveSpeed, lifeSeconds);

        // Perceptual exponent on the shared visual/audio fade curve so
        // distant echoes don't go silent too fast (one shared fadeStart,
        // see Assets/Core/EchoAudioMath.cs).
        public float audioFadeGamma = 0.5f;

        // The revealed-wall stripe (SurfaceReveal.shader): a wide band from
        // the room-facing edge (crisp, full brightness) out across this
        // width, fading to 0 along an exponential curve - a glow, not a
        // tape-measure line.
        public float revealStripeWidthPx = 30f;
        public Color revealColor = new Color(0.25f, 0.85f, 0.95f, 1f);
        public float revealGradientDecay = 4.5f;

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
        // No-echo walls (reflectivity 0): drawn red, never lit by the wave
        // from afar. A press made close to one lights it as the wave touches
        // it, then it holds and fades like any wall, with no trail (Gor,
        // 17 Dec). Full within noEchoNearFull metres of the press point,
        // fading to nothing at noEchoNearRadius.
        public Color noEchoWallColor = new Color(0.95f, 0.15f, 0.12f, 1f);
        public float noEchoNearFull = 0.5f;
        public float noEchoNearRadius = 1.2f;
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

        // How far the player must move before EchoScheduler recomputes its
        // own visibility polygon for the RevealAt check - recomputing
        // every frame regardless of movement would repeat Visibility.Compute's
        // own cost for nothing.
        public float playerMoveEpsilon = 0.1f;
        // Number of pre-filtered echo-clip variants EchoAudio bakes in
        // Awake() (one-pole low-pass at a fixed cutoff each), selected per
        // echo by EchoAudioMath.ClipVariant instead of a live AudioLowPassFilter.
        public int clipVariantCount = 4;

    }
}
