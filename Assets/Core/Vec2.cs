using System;

namespace EchoLocation.Core
{
    // Engine-free 2D vector: Core may not reference UnityEngine.Vector2.
    public readonly struct Vec2
    {
        public readonly float X;
        public readonly float Y;

        public Vec2(float x, float y)
        {
            X = x;
            Y = y;
        }

        public static Vec2 Zero => new Vec2(0, 0);

        public static Vec2 operator +(Vec2 a, Vec2 b) => new Vec2(a.X + b.X, a.Y + b.Y);
        public static Vec2 operator -(Vec2 a, Vec2 b) => new Vec2(a.X - b.X, a.Y - b.Y);
        public static Vec2 operator -(Vec2 a) => new Vec2(-a.X, -a.Y);
        public static Vec2 operator *(Vec2 a, float s) => new Vec2(a.X * s, a.Y * s);
        public static Vec2 operator *(float s, Vec2 a) => new Vec2(a.X * s, a.Y * s);

        public static float Dot(Vec2 a, Vec2 b) => a.X * b.X + a.Y * b.Y;
        public static float Cross(Vec2 a, Vec2 b) => a.X * b.Y - a.Y * b.X;

        public float SqrLength => X * X + Y * Y;
        public float Length => MathF.Sqrt(SqrLength);

        public Vec2 Normalized()
        {
            float len = Length;
            return len < 1e-9f ? Zero : new Vec2(X / len, Y / len);
        }

        // Rotated +90 degrees.
        public Vec2 Perp() => new Vec2(-Y, X);

        public static float Distance(Vec2 a, Vec2 b) => (a - b).Length;

        public static Vec2 Lerp(Vec2 a, Vec2 b, float t) => a + (b - a) * t;

        public static Vec2 FromAngle(float radians) => new Vec2(MathF.Cos(radians), MathF.Sin(radians));

        public float Angle() => MathF.Atan2(Y, X);

        public static Vec2 Reflect(Vec2 direction, Vec2 normal)
        {
            var n = normal.Normalized();
            float d = Dot(direction, n);
            return direction - n * (2f * d);
        }
    }
}
