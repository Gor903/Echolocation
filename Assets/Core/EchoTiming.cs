using System;

namespace EchoLocation.Core
{
    // When a surface point's echo arrives back at the player: 2d/v for a direct
    // hit, generalised to (outbound + straightReturn)/v once a bounce separates
    // the two path lengths.
    public static class EchoTiming
    {
        public static float ReturnTime(float distance, float speed)
            => ReturnTime(distance, distance, speed);

        public static float ReturnTime(float outbound, float straightReturn, float speed)
        {
            if (speed <= 0f) throw new ArgumentException("speed must be positive", nameof(speed));
            return (outbound + straightReturn) / speed;
        }
    }
}
