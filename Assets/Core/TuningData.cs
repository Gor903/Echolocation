namespace EchoLocation.Core
{
    // Every tunable number from the design doc, in one place ("settings are
    // code"). Game/TuningAsset.cs wraps this as a ScriptableObject.
    public struct TuningData
    {
        public float WaveSpeed;
        public int RayCount;
        public int RingCount;
        public float[] RingStrengths;
        public float RingSpacingPx;
        public float LineWidthPx;
        public float LifeDistanceFactor;
        public float BounceKeep;
        public int MaxDrawnBounces;
        public float HoldSeconds;
        public float FadeSeconds;
        public float VoiceCooldown;
        public float MoveSpeed;
        public float PlayerRadius;
        public int ObjectCountMin;
        public int ObjectCountMax;
        public float SampleSpacing;
        public float MaxSegment;
        public int BisectSteps;
        public int FanCount;
        public int MaxDiffractionGenerations;
        public int MaxExtraRays;
        public int MaxConcurrentWaves;
        public int AudioVoiceCap;
        public int MaxLineCastsPerFrame;
        public float DistanceFadeStart;

        public static TuningData Default => new TuningData
        {
            WaveSpeed = 4f,
            RayCount = 1500,
            RingCount = 4,
            RingStrengths = new[] { 1f, 0.6f, 0.35f, 0.18f },
            RingSpacingPx = 7f,
            LineWidthPx = 1.5f,
            LifeDistanceFactor = 1.5f,
            BounceKeep = 0.6f,
            MaxDrawnBounces = 2,
            HoldSeconds = 4f,
            FadeSeconds = 3f,
            VoiceCooldown = 0.5f,
            MoveSpeed = 2.2f,
            PlayerRadius = 0.3f,
            ObjectCountMin = 5,
            ObjectCountMax = 8,
            SampleSpacing = 0.25f,
            MaxSegment = 1.5f,
            BisectSteps = 8,
            FanCount = 16,
            MaxDiffractionGenerations = 2,
            MaxExtraRays = 3000,
            MaxConcurrentWaves = 4,
            AudioVoiceCap = 24,
            MaxLineCastsPerFrame = 64,
            DistanceFadeStart = 0.6f,
        };
    }
}
