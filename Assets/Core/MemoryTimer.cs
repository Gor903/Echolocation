namespace EchoLocation.Core
{
    public enum MemoryState { Forgotten, Hold, Fade }

    // Per revealed surface point: full brightness for holdSeconds, then a
    // linear fade to black over fadeSeconds, then forgotten until refreshed.
    public struct MemoryTimer
    {
        private readonly double _hold;
        private readonly double _fade;
        private double _elapsed;
        private bool _everRevealed;

        public MemoryTimer(float holdSeconds, float fadeSeconds)
        {
            _hold = holdSeconds;
            _fade = fadeSeconds;
            _elapsed = _hold + _fade;
            _everRevealed = false;
        }

        public void Refresh()
        {
            _elapsed = 0f;
            _everRevealed = true;
        }

        // Accumulated in double: thousands of small per-frame float32 deltas
        // would otherwise drift measurably by the time a wall has been known
        // for minutes of play.
        public void Advance(float dt)
        {
            if (dt <= 0f) return;
            _elapsed += dt;
        }

        public MemoryState State
        {
            get
            {
                if (!_everRevealed || _elapsed >= _hold + _fade) return MemoryState.Forgotten;
                return _elapsed <= _hold ? MemoryState.Hold : MemoryState.Fade;
            }
        }

        public float Brightness
        {
            get
            {
                if (!_everRevealed || _elapsed >= _hold + _fade) return 0f;
                if (_elapsed <= _hold) return 1f;
                double fadeElapsed = _elapsed - _hold;
                return (float)(1.0 - fadeElapsed / _fade);
            }
        }
    }
}
