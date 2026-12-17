namespace EchoLocation.Core
{
    public enum MemoryState { Forgotten, Hold, Fade }

    // Hold/fade curve of a revealed surface, as a pure function of age:
    // full brightness for holdSeconds, then a linear fade to black over
    // fadeSeconds, then forgotten. SurfaceReveal.shader mirrors it.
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
