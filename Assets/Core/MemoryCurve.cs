namespace EchoLocation.Core
{
    // Stateless hold/fade curve (D3): the same contract MemoryTimer used to
    // carry as mutable per-point state (full brightness for holdSeconds,
    // then a linear fade to black over fadeSeconds, then forgotten), now a
    // pure function of age so it can be shared by the shader, the
    // RevealLedger-backed StateAt/BrightnessAt query, and the audio volume
    // without each needing its own copy of the timing. Reuses MemoryTimer's
    // own MemoryState enum (Assets/Core/MemoryTimer.cs) rather than
    // redeclaring it - MemoryTimer itself is only deleted in Stage 6.
    public static class MemoryCurve
    {
        public static MemoryState State(float age, float hold, float fade)
        {
            if (age < 0f || age >= hold + fade) return MemoryState.Forgotten;
            return age <= hold ? MemoryState.Hold : MemoryState.Fade;
        }

        public static float Brightness(float age, float hold, float fade)
        {
            if (age < 0f || age >= hold + fade) return 0f;
            if (age <= hold) return 1f;
            double fadeElapsed = age - hold;
            return (float)(1.0 - fadeElapsed / fade);
        }
    }
}
