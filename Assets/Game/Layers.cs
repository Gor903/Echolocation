namespace EchoLocation.Game
{
    public static class Layers
    {
        public const int Walls = 6;
        public const int Objects = 7;
        public const int Player = 8;

        public const int WallsMask = 1 << Walls;
        public const int ObjectsMask = 1 << Objects;
        public const int SurfacesMask = WallsMask | ObjectsMask;
    }
}
