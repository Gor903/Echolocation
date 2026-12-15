using UnityEngine;
using EchoLocation.Core;

namespace EchoLocation.Game
{
    // The one place Time.deltaTime is read for gameplay timing. Everything
    // else - memory, cooldown, echo scheduling - reads EchoClock.Now instead,
    // so a test can advance it directly instead of waiting on real frames.
    public class ClockDriver : MonoBehaviour
    {
        public static GameClock EchoClock { get; } = new GameClock();

        public void Update()
        {
            if (EchoClock.Manual) return;
            EchoClock.Tick(Time.deltaTime);
        }
    }
}
