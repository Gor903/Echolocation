using UnityEngine;
using EchoLocation.Game;

public static class CheckRayBudget
{
    public static string Run()
    {
        var wave = Object.FindAnyObjectByType<WaveSystem>();
        var room = Object.FindAnyObjectByType<RoomBuilder>();
        if (wave == null || room == null)
        {
            return "wave or room not found";
        }

        var sb = new System.Text.StringBuilder();
        // Sample several points, including near the room's reflex corner (5,0)-(5,6)
        // region per RoomBuilder.RoomPoints, to stress diffraction fan seeding.
        var points = new[]
        {
            new Vector2(-4, -2),
            new Vector2(4, -1),
            new Vector2(3, 2),
            new Vector2(-2, 3),
            new Vector2(0, -6),
        };

        foreach (var p in points)
        {
            wave.EmitVoice(p);
            sb.AppendLine($"origin={p} LastCastRayCount={wave.LastCastRayCount}");
        }

        return sb.ToString();
    }
}
