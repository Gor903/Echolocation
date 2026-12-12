using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using EchoLocation.Core;
using EchoLocation.Game;

// Scratch verification script for the visual-life-distance fix. Not part of
// the shipped project - lives outside Assets/ so it compiles via `script run`
// without triggering an asset import / domain reload.
public static class VerifyVisualLifeDistance
{
    public static string Run()
    {
        var waveSystem = Object.FindFirstObjectByType<WaveSystem>();
        var room = Object.FindFirstObjectByType<RoomBuilder>();
        var scheduler = Object.FindFirstObjectByType<EchoScheduler>();
        var player = Object.FindFirstObjectByType<PlayerController>();

        if (waveSystem == null || room == null || scheduler == null || player == null)
        {
            return "FAIL: missing a required scene object - is the Gameplay scene loaded and in Play Mode?";
        }

        ClockDriver.EchoClock.Manual = true;

        var origin = (Vector2)player.transform.position;
        waveSystem.EmitVoice(origin);

        float lifeDistance = WaveMath.LifeDistance(room.Width, room.tuning.lifeDistanceFactor);
        var wave = waveSystem.ActiveWaves[waveSystem.ActiveWaves.Count - 1];
        float visualLifeDistance = wave.VisualLifeDistance;
        float waveSpeed = room.tuning.waveSpeed;

        float oldVisualDurationSeconds = lifeDistance / waveSpeed;
        float newVisualDurationSeconds = visualLifeDistance / waveSpeed;

        var pendingField = typeof(EchoScheduler).GetField("_pending", BindingFlags.NonPublic | BindingFlags.Instance);
        var pending = (System.Collections.IList)pendingField.GetValue(scheduler);

        float pressTime = ClockDriver.EchoClock.Now;
        int total = pending.Count;
        int afterOldCutoff = 0;
        int afterNewCutoff = 0;
        float maxDelay = 0f;
        float worstOverrunOld = 0f;

        var revealAtField = pendingField.FieldType.GetGenericArguments()[0].GetField("RevealAt");

        foreach (var item in pending)
        {
            float revealAt = (float)revealAtField.GetValue(item);
            float delay = revealAt - pressTime;
            if (delay > maxDelay) maxDelay = delay;
            if (delay > oldVisualDurationSeconds)
            {
                afterOldCutoff++;
                float overrun = delay - oldVisualDurationSeconds;
                if (overrun > worstOverrunOld) worstOverrunOld = overrun;
            }
            if (delay > newVisualDurationSeconds) afterNewCutoff++;
        }

        return
            $"lifeDistance={lifeDistance:F3} waveSpeed={waveSpeed:F3} visualLifeDistance={visualLifeDistance:F3}\n" +
            $"OLD visual duration={oldVisualDurationSeconds:F3}s  NEW visual duration={newVisualDurationSeconds:F3}s\n" +
            $"pending reveals={total}  maxDelay={maxDelay:F3}s\n" +
            $"reveals firing AFTER OLD wave fully faded: {afterOldCutoff} ({(total > 0 ? 100f * afterOldCutoff / total : 0f):F1}%), worst overrun={worstOverrunOld:F3}s\n" +
            $"reveals firing AFTER NEW wave fully faded: {afterNewCutoff} ({(total > 0 ? 100f * afterNewCutoff / total : 0f):F1}%)";
    }
}
