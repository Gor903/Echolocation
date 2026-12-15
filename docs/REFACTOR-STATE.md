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
| 2 — GPU wall reveal | `stage2-surface-memory` @ `f1575b4` | **WIP, not green.** EditMode 216/216; 3 PlayMode failures with the flag OFF. |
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
