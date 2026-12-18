using System;

namespace EchoLocation.Core
{
    public enum LevelState { Passed, Open, Locked }

    // Which levels the level select lets the player start. A level is
    // passed once it has been finished (any stars). The first level is
    // always open, and finishing a level opens the next one. Everything
    // else is locked.
    public static class LevelProgress
    {
        public static LevelState StateOf(int index, Func<int, bool> passed)
        {
            if (index < 0) return LevelState.Locked;
            if (passed(index)) return LevelState.Passed;
            if (index == 0 || passed(index - 1)) return LevelState.Open;
            return LevelState.Locked;
        }

        public static bool CanPlay(int index, Func<int, bool> passed) => StateOf(index, passed) != LevelState.Locked;

        // The level to offer when the saved choice is locked: the first one
        // that is open but not yet passed, or 0 when every level is passed.
        public static int FirstUnpassed(int count, Func<int, bool> passed)
        {
            for (int i = 0; i < count; i++)
            {
                if (StateOf(i, passed) == LevelState.Open) return i;
            }
            return 0;
        }
    }
}
