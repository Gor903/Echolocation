using UnityEngine;
using EchoLocation.Core;

namespace EchoLocation.Game
{
    public static class VecConvert
    {
        public static Vector2 ToUnity(this Vec2 v) => new Vector2(v.X, v.Y);
        public static Vec2 ToCore(this Vector2 v) => new Vec2(v.x, v.y);
    }
}
