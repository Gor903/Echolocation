# Wave/echo refactor — state as of 15 Dec 2026

Plan being implemented: `План упрощения системы волны и эха.md` (repo root).
Worked plan with exact types, mesh layouts and shaders:
`/tmp/.../scratchpad/architect-plan.md` — **copy this somewhere permanent before the
scratchpad is cleared.**

Baseline before any work, at `6e3000f`: EditMode 181/181, PlayMode 60/60, console clean.

## Where each stage stands

| Stage | Branch | State |
|---|---|---|
| 0 — baseline | — | Done. Reference frames in `scratchpad/stage0-reference/`. Android profiling not possible on this machine. |
| 1 — visibility polygon | `feature/visibility-polygon-refactor` @ `bcb5b08` | **Green and committed.** EditMode 206/206, PlayMode 61/61. |
| 2 — GPU wall reveal | `stage2-surface-memory` @ `816099a` | **Green.** EditMode 216/216, PlayMode 67/67 with the flag off. Shader renders and matches the reference closely. Flag still 0 — see "Stage 2's open question". |
| 3 — GPU wave rings | `stage3-wave-renderer` @ `a8dac09` | **WIP, broken.** Fails the visual gate — draws the wave wrong. |
| 4 — scheduler + audio | — | Not started. Depends on stage 2. |
| 5 — levels as data | — | Not started. |
| 6 — deletions + docs | — | Not started. |

All three feature flags (`useGpuSurfaceMemory`, `useGpuWaveRenderer`,
`useVisibilityGating`) are **0**. The game on `main` and on
`feature/visibility-polygon-refactor` behaves exactly as it did before.

## Stage 1 — what landed

`Core/Visibility.cs` (angular sweep with a distance-ordered active set),
`Core/RoomSegments.cs`, `Core/RevealLedger.cs`, `Game/RoomSegmentsFactory.cs`,
`RoomBuilder.Segments`, and 24 new tests. `Core/` stays engine-free.

Measured, not estimated: **195 us** per `Compute` at 52 segments, **769 us** at 180.
Down from 550/5550 us before the algorithm was fixed. The plan asks for "microseconds";
769 us at 180 segments is under a millisecond but above that aspiration. It matters
because stage 4 recomputes the polygon every time the player moves 0.1 m.

### Known gap, with a reproducer
`AgentScripts/CompareToBruteForce.cs` (entry `CompareToBruteForce.Run`) compares the
sweep against a brute-force line-of-sight reference over 102 legal player positions on
HotelCorridor + 4 pillars. At `bcb5b08`: **10 of 11832 pairs disagree by >0.15 m**, worst
missing 4.95 m, worst false-positive 1.70 m.

A fix exists as `scratchpad/stage1-fix3-WIP.patch` (198 lines). It improves correctness
a lot — 10 disagreements down to 4, and the harmful false-positive case from 1.70 m to
0.078 m — but it **regresses performance** (769 -> 1269 us at 180 segments) and so fails
`VisibilityPerfTests`. It was deliberately NOT committed. Reconcile the two before
applying it; the perf test is doing its job.

`AgentScripts/TimeVisibility.cs` (entry `TimeVisibility.Run`) is the timing harness.

## Stage 2's open question

The shader renders and matches the stage 0 reference on walls lit, hue, glow and the
hard cut at corners. One difference needs a human call: the near-field immediately around
the player reads as a **brighter filled block** in the old renderer than in the shader.
Compare `scratchpad/stage0-reference/gameplay_4_notch_arc_1.2s.png` against the same file
under `EchoLocation-stage2/docs/publishing/art/screenshots/`. If the old look is wanted,
it is a shader constant, not a redesign.

Turning the flag on for real still needs the ~26 `StateOf(sampleIndex)` ->
`StateAt(worldPoint)` test rewrites described below — that is about an hour of work and is
independent of whether the shader is correct.

### Three defects found in stage 2 that the suite could not see
Worth repeating because the pattern will recur in stages 3-6:
1. An integration test loaded the Gameplay scene and never unloaded it, so the next
   fixture inherited a second set of wall colliders. Passed in isolation, failed in order.
2. `GameBootstrap` skipped `surfaceMemory.Initialize()` when the GPU flag was on, but
   `EchoScheduler` calls `surfaceMemory.Reveal()` directly — and a direct call does not
   care that a MonoBehaviour is disabled. Every echo threw.
3. `SurfaceMemoryGpu.Press()` was wired only to `player.OnVoice`. Tests and the capture go
   through `DebugSeams.ForceVoice` -> `WaveSystem.EmitVoice`, bypassing it, so the
   component built no mesh and the wall stayed black everywhere except under a real
   finger. **216 EditMode, 67 PlayMode and the screenshot test all passed while nothing
   was drawn.** Only looking at the PNG caught it.

## The plan flaw to fix before resuming

Section 8 says stage 6 cannot start until the suite is green with all flags on. The test
rewrites that would make it green (`StateOf(sampleIndex)` -> `StateAt(worldPoint)`, about
45 tests) are themselves scheduled in stage 6. That is circular.

**Each stage must carry its own test rewrites.** This is why stage 2 shows 26 failures
with its flag on — those are expected under the plan as written, and the plan is wrong,
not the code.

## Hard-won facts worth keeping

- **A green suite proved nothing here, twice.** Stage 1 passed 204 tests while silently
  dropping a visible wall; stage 3 passed its tests while drawing the wave visibly wrong.
  Shaders cannot be unit-tested in this project — the screenshot comparison is the only
  real gate (the plan's own section 11.2).
- **`CaptureTool.CIShotSet` calls `EditorApplication.Exit(0)`** and will quit a live
  Editor. Use the `ScreenshotCapture` PlayMode test instead; it writes the same frames.
- **PlayMode cannot run synchronously** over the pipeline — `--async-tests` then poll.
- **Max two Unity Editors on this machine.** Three filled swap and risked the OOM killer.
- `Tuning.asset` is the source of truth at runtime, not the C# field initialisers. Six
  fields disagree three ways, including `waveSpeed` (5 vs 2) and `lifeSeconds` (1.5 vs 1).
- The reach cutoff uses `bounceKeep` alone, never `bounceKeep x reflectivity` — confirmed
  by the user. The literal reading of the plan would cut a 20%-reflective wall's reach
  from 2.81 m to 0.80 m and make the hotel's graded walls effectively invisible.
- `SurfaceSampling.EdgeNormal` has three live callers and must survive; only `Subdivide`
  is to be deleted.
- A pre-existing cross-test scene-pollution bug is live: `GameplayTests` and
  `RevealGatingTests` load scenes and never unload them, and `ReflectivityRevealTests`
  then builds into whatever is left. Likely implicated in stage 2's 3 failures.

## Worktrees

```
/home/gor/Desktop/games/unity/EchoLocation-stage2   stage2-surface-memory
/home/gor/Desktop/games/unity/EchoLocation-stage3   stage3-wave-renderer
```
Remove with `git worktree remove <path>` when no longer needed. Their Editors are shut
down; only the main one is running.
