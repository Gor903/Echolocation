namespace EchoLocation.Core
{
    // Gates repeated voice presses so the wave cannot be spammed (design doc: ~0.5s).
    public struct VoiceCooldown
    {
        private readonly float _seconds;
        private float _lastPressAt;
        private bool _hasPressed;

        public VoiceCooldown(float seconds)
        {
            _seconds = seconds;
            _lastPressAt = 0f;
            _hasPressed = false;
        }

        public bool TryPress(float now)
        {
            if (_hasPressed && now - _lastPressAt < _seconds)
            {
                return false;
            }

            _lastPressAt = now;
            _hasPressed = true;
            return true;
        }

        // findings.txt rule 6: a new wave cannot start while one is still
        // running, and there is a gap between waves. blockedUntil is the
        // absolute time the current wave finishes fading plus that gap; the
        // fixed-cooldown spam guard above still applies on top.
        public bool TryPress(float now, float blockedUntil)
            => now >= blockedUntil && TryPress(now);
    }
}
