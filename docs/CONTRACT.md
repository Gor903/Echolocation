# Contract — Echolocation

Derived from `design/Echolocation_Game_Plan.pdf` (in the game-artifacts folder, see README), which is not edited.
Scope here is **stage 1 (MVP)** only: phases 0, 2–5 of the ship-game
skill — "one room with some objects to test," per the user's own framing,
matching the design doc's own "First version (MVP)" section exactly.

## 1. Genre and core loop

Sound-first top-down exploration. No win/lose condition in v1 — the only
question it answers is whether listening to a room feels good.

Loop: move in the dark -> press voice -> a wave of 4 rings spreads, bends
at corners, folds at walls, shadows behind objects -> each surface lights
up the instant its echo returns *and* has line-of-sight to the player ->
revealed surfaces hold, then fade, then forget -> voice again.

## 2. Entities and rules — the pure logic layer

- **Room** — one non-square polygon, 6–8 edges, at least one reflex
  (inward) corner.
- **Objects** — 5–8 per run, dropped at random non-overlapping positions
  inside the room: box, table, square pillar, chair, shelf. Re-randomised
  every run (no persistence).
- **Player** — position, facing, walk speed, collision radius.
- **Wave** — one per voice press: ~1500 rays, 4 connected ring strengths
  (100/60/35/18%), travelling together. Each ray bounces off colliders,
  loses 60% strength per bounce, is not drawn past 2 bounces, and dies at
  life distance (1.5× room width).
- **Reveal** — a surface point lights up at `t = 2 × distance ÷ waveSpeed`
  after the voice, gated on (1) a clear line of sight to the player at that
  moment (occluded points stay dark even if a ray touched them, with no
  exemption for a shared collider - wall-occludes-wall counts) and (2) no
  intervening reflection: a ray that struck a second surface before this one
  does not register as a reveal at all, even if that second surface has its
  own clear line of sight back to the player.
- **Memory** — per revealed point: Hold (4s, full) -> Fade (3s, to black)
  -> Forgotten. A new echo resets the timer to full.
- **Voice cooldown** — one wave active at a time; a press while the current
  wave is still visible is ignored. The next press is accepted 0.5s after
  the current wave has fully faded (its trailing ring has left the screen),
  not 0.5s after the previous press.

Engine-free (`Core`, no engine reference): bounce-attenuation curve,
life-distance cutoff, the memory state machine and its timer math, the
cooldown gate, the echo return-time formula, and the non-overlapping
random object-placement sampler (polygon + existing footprints in,
accepted positions out). Everything that needs a physics query —
ray-casting the wave, line-of-sight checks, rendering — is engine code by
necessity and is tested in play mode instead.

## 3. Screens and transitions

- **Start** — "Echolocation", a start button, and a fixed line: headphones
  required. First launch and every later launch look identical — nothing
  persists.
- **Gameplay** — the room, always-visible player silhouette, voice/move
  controls.
- **Pause** — overlay, resume or quit; reachable from gameplay only.

No game-over, no menus beyond these, no settings screen in v1.

## 4. Player-visible strings

| Key | Text |
| --- | --- |
| `title` | Echolocation |
| `start_button` | Start |
| `headphones_notice` | Headphones required |
| `pause_resume` | Resume |
| `pause_quit` | Quit |

Five strings. English only for v1; the localisation table (phase 6) is
stage-3 scope, but the table itself is built now so no literal ships in
presentation code.

## 5. What the design documents do not say — resolved

| Gap | Decision | Who |
| --- | --- | --- |
| Backgrounding/resume | Auto-pause on background (`OnApplicationPause`), stays paused on return — same as the explicit pause state | Agent (safest default) |
| Screen rotation | Landscape, locked for now — matches the two-handed touch layout (joystick bottom-left, voice button bottom-right). **Reversible but expensive**; carried into the phase-1 batch for confirmation, not finalised here | Agent assumption, flagged open |
| Progress on close/kill | None — v1 has no saving, by explicit scope. Each run starts fresh | Design doc (explicit) |
| Sound mute | No in-game mute toggle in v1; respects system volume/silent switch only | Agent (safest default, logged as left out) |
| First vs later launch | Identical — no persistence to differ on | Design doc (explicit) |
| 3D audio technology | **Simplified for v1**: Unity's built-in spatial `AudioSource` (`spatialBlend = 1`, distance rolloff, an `AudioLowPassFilter` for distance/bounce dulling), not Steam Audio. The design doc treats "3D echo sound" as its own later stage (stage 4) in its own development-stage ordering, after room/movement, wave and reveal — stage 1 here covers room + wave + reveal + objects, which is exactly what was asked for. Steam Audio integration is deferred to stage 2 (Shape) if native spatialisation doesn't read as directional enough once played | Agent, logged as a deliberate scope cut |
| Material-based echo timbre | Approximated with a per-object-type pitch/clip variant rather than Steam Audio's material/occlusion model | Agent, logged as a deliberate scope cut |

## 6. Architecture, made concrete

```
Assets/
  Core/      (no UnityEngine reference)
    Visibility.cs         exact visibility polygon / visible intervals from a point (the heart of the game)
    RoomSegments.cs       the room + objects flattened into numbered segments with reflectivity
    HotelLayout.cs        the shipped hotel-corridor room layout
    MirrorFan.cs          reflection (echo) strips drawn off a reflective wall
    EchoReach.cs, RevealGate.cs, SightCheck.cs   who hears which echo
    RevealLedger.cs, MemoryCurve.cs              what has been revealed and how bright it is now
    WaveMath.cs, EchoTiming.cs, EchoAudioMath.cs, EchoSounds.cs   numbers for wave, timing and audio
    VoiceCooldown.cs, ObjectPlacement.cs, Polygon.cs, Vec2.cs, GameClock.cs, StarPulse.cs
  Game/
    GameBootstrap.cs      wires the scene together at Start
    RoomBuilder.cs        builds walls/objects (colliders) and RoomBuilder.Segments
    WaveSystem.cs         one visibility polygon per voice press (+ mirror strips)
    WaveRendererGpu.cs    draws the rings (WaveRing.shader)
    EchoScheduler.cs      queues reveal chunks + echo sounds, gates them on the player's sight
    SurfaceMemoryGpu.cs   draws revealed walls and their fading trail (SurfaceReveal.shader)
    EchoAudio.cs          echo/voice sounds, 16-voice pool
    PlayerController.cs, PlayerStar.cs, CameraRig.cs, TouchUiSource.cs, InputSystemSource.cs
    StartScreen.cs, PauseOverlay.cs, SoundChoiceButton.cs, SafeAreaFitter.cs
  Editor/
    SceneBuilder.cs       builds the scenes from code (scenes are now also hand-edited: diff first)
    ReleaseTool.cs        Apply/Verify/Build, menu + CLI entry points
    StoreArtTool.cs, CaptureTool.cs
  Tests/
```

`Core` has zero `UnityEngine` references and compiles standalone — this is
the phase-2 gate. No game system raycasts any more (Physics2D is only the
player colliding with walls); `WaveSystem`/`EchoScheduler`
are tested in play mode per phase 5.

## 7. Non-goals for v1 (stage 1)

Matches the design doc's own "not in this version" list, plus the audio
simplification above: no levels, enemies, goals, story, extra menus,
saving, voice variation, controller/vibration feedback, or Steam Audio
material modelling. Multiple rooms and a tuning-values settings UI are
also out — the tuning values exist as one `ScriptableObject` so they can
still be edited between runs, per the skill's "settings are code" rule.

## 8. Open decisions requiring a human

None block stage 1 — it proceeds without asking, per the skill. Batched
for the phase-1 gate (before any real build): orientation lock (see §5),
plus the five irreversible decisions (name, application id, monetisation,
signing key, default store language) and the two expensive-but-reversible
ones (min API, orientation) — research for these happens in the gaps of
stage 1/2 and arrives as one proposal, not an interview.
