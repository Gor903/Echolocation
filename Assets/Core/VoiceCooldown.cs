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
    }
}
