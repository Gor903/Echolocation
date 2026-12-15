using NUnit.Framework;
using EchoLocation.Core;

namespace EchoLocation.Tests
{
    // One full voice-to-forgotten cycle, driven entirely through Core types,
    // with no scene and no scheduler - this is phase 3's "a full session can
    // be played start to finish in tests, with no scene" gate.
    public class FullVoiceCycleTests
    {
        [Test]
        public void FullVoiceCycle_InCore_RevealsThenForgets()
        {
            var tuning = TuningData.Default;

            var room = new Polygon(new[]
            {
                new Vec2(-12, -8), new Vec2(12, -8), new Vec2(12, 0),
                new Vec2(5, 0), new Vec2(5, 6), new Vec2(-6, 8), new Vec2(-12, 4),
            });
            var player = new Vec2(-4, -2);

            // 1. Voice cooldown gate.
            var cooldown = new VoiceCooldown(tuning.VoiceCooldown);
            Assert.IsTrue(cooldown.TryPress(0f), "first voice press must be allowed");
            Assert.IsFalse(cooldown.TryPress(0.1f), "a press inside the cooldown must be blocked");

            // 2. Object placement, clear of the player.
            var objects = ObjectPlacement.Place(room, count: 6, footprintRadius: 0.6f,
                avoid: player, avoidRadius: 1.5f, seed: 11);
            Assert.GreaterOrEqual(objects.Length, tuning.ObjectCountMin);

            // 3. Surface sampling of one known wall edge (the bottom wall).
            var wallA = new Vec2(-12, -8);
            var wallB = new Vec2(12, -8);
            var samples = SurfaceSampling.Subdivide(wallA, wallB, tuning.SampleSpacing);
            var sample = samples[samples.Length / 2]; // somewhere in the middle of the wall
            float distance = Vec2.Distance(player, sample);

            // 4. Echo timing for a direct (0-bounce) echo from that point.
            float returnTime = EchoTiming.ReturnTime(distance, tuning.WaveSpeed);
            Assert.Greater(returnTime, 0f);

            // 5. Memory timer: dark until the echo returns, then held, then forgotten.
            var memory = new MemoryTimer(tuning.HoldSeconds, tuning.FadeSeconds);
            Assert.AreEqual(MemoryState.Forgotten, memory.State, "unseen before any echo returns");

            var clock = new GameClock();
            clock.Tick(returnTime);
            memory.Refresh(); // the echo scheduler firing, in the real game
            Assert.AreEqual(MemoryState.Hold, memory.State);
            Assert.AreEqual(1f, memory.Brightness, 1e-5f);

            memory.Advance(tuning.HoldSeconds + tuning.FadeSeconds + 0.01f);
            Assert.AreEqual(MemoryState.Forgotten, memory.State);
            Assert.AreEqual(0f, memory.Brightness, 1e-5f);
        }
    }
}
