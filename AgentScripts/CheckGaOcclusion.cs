using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using EchoLocation.Core;
using EchoLocation.Game;

// Scratch diagnostic: empirically check how much of wall GA is revealed from
// player position (7,-0.4), to ground Step 3's test thresholds in real
// behaviour instead of hand computed geometry. Not part of the shipped
// project - lives outside Assets/ so it compiles via `script run`.
public static class CheckGaOcclusion
{
    public static string Run()
    {
        SceneManager.LoadScene("Gameplay");
        return "scene load queued - call Run2 next frame via a second invocation";
    }

    public static string Run2()
    {
        var player = Object.FindFirstObjectByType<PlayerController>();
        var waveSystem = Object.FindFirstObjectByType<WaveSystem>();
        var surfaceMemory = Object.FindFirstObjectByType<SurfaceMemory>();
        var room = Object.FindFirstObjectByType<RoomBuilder>();

        if (player == null || waveSystem == null || surfaceMemory == null || room == null)
            return "FAIL: scene objects missing - is Gameplay loaded and in Play Mode?";

        ClockDriver.EchoClock.Manual = true;

        var at = new Vector2(7f, -0.4f);
        player.GetComponent<Rigidbody2D>().position = at;
        player.transform.position = at;
        waveSystem.EmitVoice(at);

        ClockDriver.EchoClock.Tick(6f);
        // Drive Update manually a few times (no real frames available from script eval).
        var echoScheduler = Object.FindFirstObjectByType<EchoScheduler>();
        for (int i = 0; i < 40; i++)
        {
            echoScheduler.Update();
            surfaceMemory.Update();
        }

        var G = new Vector2(-12, 4);
        var A = new Vector2(-12, -8);
        var dir = (A - G);
        float len = dir.magnitude;
        var dirN = dir / len;

        var gaIndices = new System.Collections.Generic.List<int>();
        for (int i = 0; i < room.Samples.Count; i++)
        {
            var p = room.Samples.Positions[i];
            var toP = p - G;
            float along = Vector2.Dot(toP, dirN);
            if (along < -0.05f || along > len + 0.05f) continue;
            var closest = G + dirN * Mathf.Clamp(along, 0f, len);
            if (Vector2.Distance(p, closest) <= 0.05f) gaIndices.Add(i);
        }

        int revealed = gaIndices.Count(i => surfaceMemory.StateOf(i) != MemoryState.Forgotten);
        int total = gaIndices.Count;

        var darkYs = gaIndices.Where(i => surfaceMemory.StateOf(i) == MemoryState.Forgotten)
            .Select(i => room.Samples.Positions[i].y).OrderBy(y => y).ToList();
        var litYs = gaIndices.Where(i => surfaceMemory.StateOf(i) != MemoryState.Forgotten)
            .Select(i => room.Samples.Positions[i].y).OrderBy(y => y).ToList();

        string darkList = string.Join(",", darkYs.Select(y => y.ToString("F2")));
        return $"GA total={total} revealed={revealed} dark={total - revealed} darkYs=[{darkList}]";
    }
}
