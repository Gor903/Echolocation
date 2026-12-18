using System.Collections.Generic;
using UnityEngine;
using EchoLocation.Core;

namespace EchoLocation.Game
{
    // One voice press = one visibility polygon from the press origin
    // (Core.Visibility). This is computed once here and handed to every
    // listener (EchoScheduler, which drives SurfaceMemoryGpu) and kept for
    // WaveRendererGpu to draw: the direct ring fan plus up to
    // MaxMirrorFansPerPress reflection strips. No Physics2D raycasts.
    public class WaveSystem : MonoBehaviour
    {
        public TuningAsset tuning;
        public RoomBuilder room;

        // One reflection strip (the echo) off a visible-and-reflective wall
        // stretch. Fan[i] and Wall[i] pair up across the reflection's
        // window: Wall[i] on the reflecting wall, Fan[i] where that
        // reflected ray stops in the room (Core.MirrorFan). Visual only: a
        // reflection never reveals a surface.
        public readonly struct MirrorWave
        {
            public readonly int SegmentId;
            public readonly Vec2 Source;
            public readonly Vec2[] Fan;
            public readonly Vec2[] Wall;
            public readonly float StrengthScale;

            public MirrorWave(int segmentId, Vec2 source, Vec2[] fan, Vec2[] wall, float strengthScale)
            {
                SegmentId = segmentId;
                Source = source;
                Fan = fan;
                Wall = wall;
                StrengthScale = strengthScale;
            }
        }

        // One press' worth of ring geometry: the direct visibility fan plus
        // every mirror strip it spawned.
        public readonly struct VisibilityWave
        {
            public readonly float StartTime;
            public readonly Vec2 Origin;
            public readonly Vec2[] Fan;
            public readonly MirrorWave[] Mirrors;
            // false: sent by a sound source in the level, not the player.
            public readonly bool FromPlayer;

            public VisibilityWave(float startTime, Vec2 origin, Vec2[] fan, MirrorWave[] mirrors, bool fromPlayer = true)
            {
                StartTime = startTime;
                Origin = origin;
                Fan = fan;
                Mirrors = mirrors;
                FromPlayer = fromPlayer;
            }
        }

        public readonly List<VisibilityWave> ActiveVisibilityWaves = new List<VisibilityWave>();
        // Bumped once per press: WaveRendererGpu rebuilds its mesh only when
        // this changes, never once per frame.
        public int VisibilityWaveVersion { get; private set; }

        // Fired once per press with the origin and the press' visible
        // intervals (the list is reused on the next press: copy if kept).
        public System.Action<Vector2, IReadOnlyList<VisibleInterval>> OnVoiceEmitted;
        // Same, for a wave sent by a sound source in the level (LevelRunner).
        // It lights walls like the player's own wave but plays no echo
        // clicks (the source's own sound is played instead) and never
        // touches the player's voice gate.
        public System.Action<Vector2, IReadOnlyList<VisibleInterval>> OnSourceEmitted;

        // The plan's fill-rate cap on reflection strips per press.
        private const int MaxMirrorFansPerPress = 8;

        private readonly List<VisibleInterval> _intervals = new List<VisibleInterval>();
        private float _lastPressTime = float.NegativeInfinity;

        public void EmitVoice(Vector2 origin)
        {
            float now = ClockDriver.EchoClock.Now;
            float lifeDistance = tuning.LifeDistance;
            var poly = Visibility.Compute(origin.ToCore(), room.Segments, lifeDistance, _intervals);
            var mirrors = BuildMirrorWaves(poly.Origin, _intervals, lifeDistance);

            // One player wave at a time: the voice gate (VoiceBlockedUntil)
            // already holds the next press until this one's life is over.
            // Source waves running at the same time are kept.
            ActiveVisibilityWaves.RemoveAll(w => w.FromPlayer);
            ActiveVisibilityWaves.Add(new VisibilityWave(now, poly.Origin, poly.Vertices, mirrors));
            VisibilityWaveVersion++;
            _lastPressTime = now;

            OnVoiceEmitted?.Invoke(origin, _intervals);
        }

        // A sound source in the level sounds: one wave from there, drawn and
        // lighting walls like the player's, without the echo strips (kept
        // for the player's own voice so the screen stays readable).
        public void EmitSource(Vector2 origin)
        {
            float now = ClockDriver.EchoClock.Now;
            var poly = Visibility.Compute(origin.ToCore(), room.Segments, tuning.LifeDistance, _intervals);
            ActiveVisibilityWaves.Add(new VisibilityWave(now, poly.Origin, poly.Vertices, System.Array.Empty<MirrorWave>(), fromPlayer: false));
            VisibilityWaveVersion++;
            OnSourceEmitted?.Invoke(origin, _intervals);
        }

        // Builds up to MaxMirrorFansPerPress strips from the visible-and-
        // reflective intervals (largest reflectivity * visible length first) and builds
        // each one's reflection strip with Core.MirrorFan: from the stretch
        // of wall the wave touched back into the room, up to the next wall.
        private MirrorWave[] BuildMirrorWaves(Vec2 origin, List<VisibleInterval> intervals, float lifeDistance)
        {
            var candidates = new List<VisibleInterval>();
            foreach (var iv in intervals)
            {
                if (RevealGate.PassesReflectivity(room.Segments.All[iv.SegmentId].Reflectivity)) candidates.Add(iv);
            }

            var segments = room.Segments.All;
            candidates.Sort((a, b) => MirrorScore(segments[b.SegmentId], b).CompareTo(MirrorScore(segments[a.SegmentId], a)));

            var mirrors = new List<MirrorWave>(MaxMirrorFansPerPress);
            var wallPts = new List<Vec2>();
            var farPts = new List<Vec2>();

            // A candidate the wave reaches with no budget left to bounce (or
            // whose strip can't be built) is skipped, and the next best one
            // takes its place: the cap counts strips made, not tried.
            for (int i = 0; i < candidates.Count && mirrors.Count < MaxMirrorFansPerPress; i++)
            {
                var iv = candidates[i];
                var seg = segments[iv.SegmentId];

                float remainingBudget = WaveMath.ReflectedBudget(iv.D0, lifeDistance, tuning.bounceKeep, seg.Reflectivity) - iv.D0;
                if (remainingBudget <= 0f) continue;

                // Path length along the reflection = distance from the
                // mirror source, so the echo may run out to where the
                // direct wave hit the wall plus what the bounce left it.
                float maxRadius = Mathf.Max(iv.D0, iv.D1) + remainingBudget;
                if (!MirrorFan.Build(origin, room.Segments, iv.SegmentId, iv.T0, iv.T1, maxRadius, wallPts, farPts, out var source)) continue;

                float strengthScale = tuning.bounceKeep * seg.Reflectivity * tuning.mirrorStrengthScale;
                mirrors.Add(new MirrorWave(iv.SegmentId, source, farPts.ToArray(), wallPts.ToArray(), strengthScale));
            }

            return mirrors.ToArray();
        }

        private static float MirrorScore(Segment seg, VisibleInterval iv) => seg.Reflectivity * (iv.T1 - iv.T0) * seg.Length;

        public void Update()
        {
            float lifeDistance = tuning.LifeDistance;
            for (int i = ActiveVisibilityWaves.Count - 1; i >= 0; i--)
            {
                float travelled = (ClockDriver.EchoClock.Now - ActiveVisibilityWaves[i].StartTime) * tuning.waveSpeed;
                if (travelled > lifeDistance) ActiveVisibilityWaves.RemoveAt(i);
            }
        }

        // findings.txt rule 6: the next press is blocked until the running
        // wave has lived its whole life, plus the voiceCooldown gap. (Before
        // 17 Dec the gate lapsed as soon as the wave was pruned, so the gap
        // never actually applied.) Every echo that can reveal anything
        // returns within the wave's life: its round trip is at most
        // lifeDistance under the bounceKeep return budget.
        public float VoiceBlockedUntil => _lastPressTime + tuning.lifeSeconds + tuning.voiceCooldown;
    }
}
