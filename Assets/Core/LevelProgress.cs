using System;

namespace EchoLocation.Core
{
    public enum LevelState { Passed, Open, Locked }

    // Which levels the level select lets the player start. Levels open
    // strictly one after another (Gor, 18 Dec): the first level is always
    // open, and finishing a level opens the next one. A level only counts
    // as passed when every level before it is passed too, so stars won out
    // of order (when any level could be picked) open nothing until the
    // player gets there.
    public static class LevelProgress
    {
        public static LevelState StateOf(int index, Func<int, bool> passed)
        {
            if (index < 0) return LevelState.Locked;
            for (int i = 0; i < index; i++)
                if (!passed(i)) return LevelState.Locked;
            return passed(index) ? LevelState.Passed : LevelState.Open;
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
