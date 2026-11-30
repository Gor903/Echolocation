using System.Collections.Generic;
using UnityEngine;
using EchoLocation.Core;

namespace EchoLocation.Game
{
    // Turns the wave's reduced sample hits into timed reveal + audio events:
    // for each, the return time per EchoTiming, gated on line-of-sight to the
    // player at the moment it would fire. A due-list scanned once a frame,
    // capped per frame rather than a literal heap - simple and, at the scale
    // of a few hundred pending points per wave, cheap enough.
    public class EchoScheduler : MonoBehaviour
    {
        public TuningAsset tuning;
        public RoomBuilder room;
        public WaveSystem waveSystem;
        public SurfaceMemory surfaceMemory;
        public EchoAudio echoAudio;
        public Transform player;

        private struct Pending
        {
            public float RevealAt;
            public int SampleIndex;
            public int Bounces;
            public float Outbound;
        }

        private readonly List<Pending> _pending = new List<Pending>();
        public int BackfaceCulledCount { get; private set; }
        public int LineCastsIssuedThisFrame { get; private set; }

        public void Awake()
        {
            waveSystem.OnVoiceEmitted += OnVoiceEmitted;
        }

        public void OnDestroy()
        {
            waveSystem.OnVoiceEmitted -= OnVoiceEmitted;
        }

        private void OnVoiceEmitted(Vector2 origin, WaveSystem.SampleHit[] hits)
        {
            float pressTime = ClockDriver.EchoClock.Now;
            foreach (var hit in hits)
            {
                var samplePos = room.Samples.Positions[hit.SampleIndex];
                float straightReturn = Vector2.Distance(samplePos, origin);
                float returnTime = EchoTiming.ReturnTime(hit.Outbound, straightReturn, tuning.waveSpeed);
                _pending.Add(new Pending
                {
                    RevealAt = pressTime + returnTime,
                    SampleIndex = hit.SampleIndex,
                    Bounces = hit.Bounces,
                    Outbound = hit.Outbound,
                });
            }
        }

        public void Update()
        {
            LineCastsIssuedThisFrame = 0;
            float now = ClockDriver.EchoClock.Now;

            for (int i = _pending.Count - 1; i >= 0; i--)
            {
                if (_pending[i].RevealAt > now) continue;
                var entry = _pending[i];
                _pending.RemoveAt(i);
                TryReveal(entry);
                if (LineCastsIssuedThisFrame >= tuning.maxLineCastsPerFrame) break;
            }
        }

        private void TryReveal(Pending entry)
        {
            var samplePos = room.Samples.Positions[entry.SampleIndex];
            var normal = room.Samples.Normals[entry.SampleIndex];
            var playerPos = (Vector2)player.position;

            if (Vector2.Dot(normal, playerPos - samplePos) <= 0f)
            {
                BackfaceCulledCount++;
                return;
            }

            LineCastsIssuedThisFrame++;
            var castFrom = samplePos + normal * 0.02f;
            var hit = Physics2D.Linecast(playerPos, castFrom, Layers.SurfacesMask);
            bool clear = hit.collider == null || hit.collider == room.Samples.Owner[entry.SampleIndex];
            if (!clear) return;

            surfaceMemory.Reveal(entry.SampleIndex);
            float distance = Vector2.Distance(playerPos, samplePos);
            echoAudio.TriggerEcho(samplePos, entry.Bounces, distance, room.Samples.MaterialId[entry.SampleIndex]);
        }
    }
}
