namespace EchoLocation.Core
{
    // Single source of "now" for everything time-dependent, so a test can
    // advance it in one call instead of waiting on real frames.
    public class GameClock
    {
        public float Now { get; private set; }

        public void Tick(float dt)
        {
            if (dt <= 0f) return;
            Now += dt;
        }
    }
}
