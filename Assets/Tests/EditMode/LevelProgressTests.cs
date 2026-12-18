using NUnit.Framework;
using EchoLocation.Core;

namespace EchoLocation.Tests
{
    public class LevelProgressTests
    {
        private static System.Func<int, bool> Passed(params int[] levels) =>
            i => System.Array.IndexOf(levels, i) >= 0;

        [Test]
        public void NewGame_OnlyLevelOneIsOpen()
        {
            var none = Passed();
            Assert.AreEqual(LevelState.Open, LevelProgress.StateOf(0, none));
            for (int i = 1; i < 40; i++) Assert.AreEqual(LevelState.Locked, LevelProgress.StateOf(i, none), $"level {i + 1}");
        }

        [Test]
        public void PassingALevel_OpensTheNextOne()
        {
            var p = Passed(0, 1, 2);
            Assert.AreEqual(LevelState.Passed, LevelProgress.StateOf(2, p));
            Assert.AreEqual(LevelState.Open, LevelProgress.StateOf(3, p));
            Assert.AreEqual(LevelState.Locked, LevelProgress.StateOf(4, p));
            Assert.AreEqual(3, LevelProgress.FirstUnpassed(40, p));
        }

        [Test]
        public void ALevelPassedOutOfOrder_OpensNothing_UntilThePlayerGetsThere()
        {
            // Before the level select, any level could be picked.
            var p = Passed(0, 6);
            Assert.AreEqual(LevelState.Open, LevelProgress.StateOf(1, p));
            Assert.AreEqual(LevelState.Locked, LevelProgress.StateOf(2, p));
            Assert.AreEqual(LevelState.Locked, LevelProgress.StateOf(6, p));
            Assert.AreEqual(LevelState.Locked, LevelProgress.StateOf(7, p));
            Assert.IsFalse(LevelProgress.CanPlay(5, p));
            Assert.AreEqual(1, LevelProgress.FirstUnpassed(40, p));

            var caughtUp = Passed(0, 1, 2, 3, 4, 5, 6);
            Assert.AreEqual(LevelState.Passed, LevelProgress.StateOf(6, caughtUp));
            Assert.AreEqual(LevelState.Open, LevelProgress.StateOf(7, caughtUp));
        }

        [Test]
        public void AllPassed_FirstUnpassedIsLevelOne()
        {
            Assert.AreEqual(0, LevelProgress.FirstUnpassed(3, Passed(0, 1, 2)));
        }
    }
}
