# Wave/echo refactor — state as of 17 Dec 2026

Plan being implemented: `План упрощения системы волны и эха.md`.
Worked plan with exact types, mesh layouts and shaders: `refactor-plan-detailed.md`.
Before/after frames for the visual gate: `refactor-compare/`.
All three now live in the game-artifacts folder under `refactor-history/` (see docs/README.md).

Baseline before any work, at `6e3000f`: EditMode 181/181, PlayMode 60/60, console clean.

## Where each stage stands

Stages 1-4 are merged into `main` (PR #2, PR #3). Stage 6 is in progress on
`claude/project-thread-glt79n`, see "Stage 6 — what landed" below.

**Flags, as shipped:** since PR #3, `Assets/Settings/Tuning.asset` has all three flags
**on**. Stage 6 deleted two of them outright (`useGpuSurfaceMemory`,
`useVisibilityGating`): the GPU reveal and the visibility-gated scheduler are now the
only code paths. `useGpuWaveRenderer` went with `WaveRenderer` in stage 6 part 2.

| Stage | State |
|---|---|
| 0 — baseline | Done. Android profiling not possible on this machine; see the replacement checks below. |
| 1 — visibility polygon | **Green.** Exact sweep in `Core/`, engine-free, 24 new tests. |
| 2 — GPU wall reveal | **Green.** Shader + two materials + `SurfaceMemoryGpu` + `MemoryCurve`. Visual approved. |
| 3 — GPU wave rings | **Green.** Shader + material + `WaveRendererGpu` + mirror fans. Visual approved. |
| 4 — scheduler + audio | **Green.** Visibility-polygon gating, two light queues, 16-voice pool, baked click variants. |
| 5 — levels as data | **Done** (17 Dec). JSON world files in `Assets/Resources/Levels`, see `LEVELS.md`. |
| 6 — deletions + docs | **Done** (17 Dec). Every legacy path and flag is gone; see below. |

Tree at the end of stage 4: **EditMode 216/216, PlayMode 76/76**, console clean, all GPU
components wired into the regenerated scenes. Verified independently, not taken from an
agent's report. Note that those PlayMode numbers were taken with the flags **off**: with
them on (as `Tuning.asset` has shipped since PR #3) the ~26 scene-based tests that read
the CPU `SurfaceMemory` could not pass, since nothing fed it any more. Stage 6 fixes that.

## Stage 6 — what landed (17 Dec 2026, not yet run in Unity)

Done on `claude/project-thread-glt79n`. Written and checked in a container with no Unity
Editor: every assembly (Core, Game, Editor-free test code) compiles against Unity
reference assemblies, and the EditMode suite runs under plain .NET (224 of 225 pass; the
one failure, `VisibilityTests.IsVisible_PointBehindThePillar_IsFalse`, fails identically
on untouched `main` under .NET, so it is a float difference from Unity's Mono, not this
change). **PlayMode has not been run.** Run both suites in the Editor before merging.

- **Legacy raycast path deleted.** `EchoScheduler` lost `_pending`, `_pendingWallEcho`,
  `TryReveal`, `TryPlayWallEcho`, the per-edge audio candidates, `NearestInterferenceGain`,
  `BackfaceCulledCount`, `LineCastsIssuedThisFrame` and its `surfaceMemory` field. The
  visibility-gated path is the only one; it never touches `Physics2D`.
- **Flags `useGpuSurfaceMemory` and `useVisibilityGating` deleted** from `TuningAsset`,
  `Tuning.asset` and `GameBootstrap`. `GameBootstrap` always initializes
  `SurfaceMemoryGpu` and switches the CPU `SurfaceMemory` off (it is still in the scenes).
- **The reveal ledger now matches what is drawn.** `SurfaceMemoryGpu.Press` records into
  the `RevealLedger` only the part of each chunk inside the echo-reach disc
  (`Core/EchoReach.cs`, same D5 cutoff as the shader) and only on surfaces with
  reflectivity above 0.01. `SuppressChunk` now also retracts its stretch from the ledger
  (`RevealLedger.Retract`, falling back to an earlier, already-arrived reveal) and rebuilds
  the trail. Before this, the trail (rebuilt from the ledger with zero source distance, so
  the shader's reach clip never applied) drew walls beyond echo reach and walls the
  player had walked out of view of, after hold+fade. `BrightnessAt` now includes
  reflectivity, like the shader.
- **Tests moved to `StateAt(worldPoint)`.** `RevealGatingTests`, `ReflectivityRevealTests`,
  six `GameplayTests`, `GpuSurfaceMemoryIntegrationTests` and `EchoSchedulerVisibilityTests`
  now probe `SurfaceMemoryGpu.StateAt`/`BrightnessAt` at points every 0.25 m
  (`Tests/PlayMode/RevealProbe.cs`) or reflect into `_revealChunks`/`_audioEvents`.
  Deleted, because what they guarded no longer exists: `DestructiveNode_SuppressesAReveal_ThatWouldOtherwiseFire`
  and `VoicePress_WallEchoAudio_CarriesNonTrivialInterferenceGain` (interference no longer
  affects reveals or audio), `Scheduler_IssuesNoPhysics2DRaycast_DuringAFullVoiceCycle`
  (replaced by `Scheduler_RevealsAndPlaysEchoes_WithEveryColliderDisabled`).
- **The two vacuous tests now assert something.**
  `Occlusion_IsNotExemptedByASharedCollider` checks that mid-EF is inside echo reach from
  near D (so only occlusion can keep it dark), then presses again from a clear spot and
  requires the same point to light. `BouncedOnlyTouches_NeverReveal` moved to
  `BouncedRevealTests` with a purpose-built room: the heptagon is too small for a single
  bounce to reach anything the direct wave can't (checked by brute force over its floor),
  so it could never have failed there. The new room has 15 such points at shipped tuning.
- New tests: `EchoReachTests` (EditMode), three `RevealLedger.Retract` cases,
  `Press_VisibleButOutOfReach_NeverEntersTheLedgerOrTheTrail`,
  `Press_ZeroReflectivityWall_NeverEntersTheLedger`, and a ledger check in
  `PlayerWalksBehindAWall_BeforeTheEchoReturns_ChunkIsSuppressed_AndNoClickPlays`.
- `AgentScripts/CheckGaOcclusion.cs` and `VerifyVisualLifeDistance.cs` deleted (they read
  `SurfaceMemory.StateOf` and `EchoScheduler._pending`).
- One visible change to look for in screenshots: the faint trail no longer shows walls
  outside echo reach or walls whose echo was suppressed.

### Stage 6 part 2 — landed 17 Dec 2026 (codebase audit thread)
The ray fan, `WaveRenderer`, `WaveFront`/`FrontTopology`/`RayPath`, interference
(`Interference.MirrorSource` moved to `MirrorFan`), the CPU `SurfaceMemory`,
`SurfaceSampleSet`/`SurfaceSampling`, `MemoryTimer` (only `MemoryState` survives, in
`MemoryCurve.cs`), `GradientFalloff`, `TuningData`, `RoomSegmentsFactory`, the
`useGpuWaveRenderer` flag and ~25 dead tuning fields are deleted. `WaveSystem` now
computes the press's visibility polygon once and passes the intervals to
`EchoScheduler` -> `SurfaceMemoryGpu.Press` (it used to be computed three times).
The two scenes lost their `WaveRenderer`/`SurfaceMemory` objects by YAML edit;
`SceneBuilder` builds both game scenes from one `BuildGameScene`. The dev-only
`EchoEquationTest` scene, its tuning asset and the wall ruler (`WallRuler`, `RulerMath`,
`CornerLabelMath`) are deleted at Gor's request. Compiled and EditMode-run in the cloud;
PlayMode not run there.

### Stage 4 — what landed
`EchoScheduler` gains a gated path behind `useVisibilityGating`: reveal chunks and audio
events in two light queues, the player's visibility polygon recomputed only when they move
more than `playerMoveEpsilon` (0.1 m), and the returning echo tested against that polygon.
**No `Physics2D.Raycast` in the gated path at all** — `Scheduler_IssuesNoPhysics2DRaycast_DuringAFullVoiceCycle`
asserts zero line casts across a whole voice cycle, which is «без физики в Update» made
checkable. The two remaining raycasts live in `TryReveal`/`TryPlayWallEcho`, the legacy
path D1 keeps until stage 6.

Audio: pool 24 -> **16** voices, `AudioLowPassFilter` replaced by 4 clips pre-filtered at
18000 / 8000 / 3000 / 900 Hz chosen by `EchoAudioMath.ClipVariant`. The 16-voice cap is
the one audible change of the stage.

Two judgement calls the implementer made and reported, both correct:
- It **declined** plan §6 step 2's instruction to rewrite `RevealGatingTests.cs` per the §8
  table, because that table deletes a test whose feature (interference) D1 keeps alive
  until stage 6. The plan contradicts itself there; the file was left as the guard on the
  still-shipping path and the equivalent contracts were covered in the new
  `EchoSchedulerVisibilityTests.cs`.
- It flagged that, with the flags on, `Occlusion_IsNotExemptedByASharedCollider` and
  `BouncedOnlyTouches_NeverReveal` pass **vacuously** — `SurfaceMemory` stays all-Forgotten
  so "nothing is lit" is trivially true. Those two need real assertions during stage 6.

(Historical, as of 15 Dec: at that point both GPU flags were still 0 and turning them on
was blocked on the `StateOf(sampleIndex)` -> `StateAt(worldPoint)` test rewrites. PR #3
turned all three flags on without those rewrites; stage 6 has now done them.)

The user reviewed the before/after frames in `refactor-compare/` and approved both
the stage 2 reveal and the stage 3 wave shape, including the stage 3 change where a close
wall now cuts the ring instead of the wave leaking through it.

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

Fixed (17 Dec 2026) by a reworked version of the old `stage1-fix3-WIP.patch`: **4 of
11832 pairs disagree**, worst false-positive 0.078 m (was 1.70 m), with the same accuracy
as the WIP patch. Instead of scanning the whole active set at every event (which tripled the
segment-test count and failed `VisibilityPerfTests`), `ActiveSetComparer` now compares two
segments in the middle of their shared angular span when the probe ray misses one of them,
and the nearest-hit query checks only 2 more segments after the first hit. Measured under
.NET 8 at 180 segments: ~1.35x main's time (the WIP patch was ~1.8x); the perf test ratio
is 2.9x (limit 5). Still open: 2.20 m of segment 26 missing from (2.9,1.2) and 0.50 m of
segment 9 missing near (4.7,-3).

`AgentScripts/TimeVisibility.cs` (entry `TimeVisibility.Run`) is the timing harness.

## The visual gate — settled

Both shaders were compared against the stage 0 reference frame by frame and **approved by
the user**. The frames are kept in `refactor-history/refactor-compare/` (game-artifacts) with a README explaining each
pair, because this is the only gate that works here: shaders are not unit-testable in this
project, and three times during this work a fully green suite sat over something visibly
broken.

Two differences were accepted deliberately rather than overlooked:
- **Stage 2** — the near-field around the player reads as a brighter filled block in the
  old renderer and as narrower clean edges in the shader. If the old look is ever wanted
  back it is a shader constant, not a redesign.
- **Stage 3** — at 0.6 s the wave looks clearly different. The old renderer swept arcs
  along ray paths and leaked wave through walls; the new one draws true circular
  wavefronts clipped to the visibility polygon, so a close wall cuts the ring. That is the
  plan's own goal («углы режутся резко»), in tension with its other goal («ощущение игры
  не меняется»). The user chose the sharp cut.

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

## The plan flaw (resolved in stage 6)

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

## Worktrees — removed

Stages 2 and 3 were built in parallel git worktrees with their own Editors. Both are
merged and the worktrees are gone; everything lives in the main checkout now. The
branches `stage2-surface-memory` and `stage3-wave-renderer` are kept as the per-stage
history behind the merges.

Two things learned if that is tried again: **two Editors is this machine's ceiling** (a
third filled swap and risked the OOM killer), and merging two branches that both
regenerate the same code-built `.unity` scenes is meaningless textually — regenerate with
`SceneBuilder.BuildScenes()` instead of resolving the conflict by hand.

## What to do next

See "Stage 6 — still to do" near the top. The visibility accuracy patch has landed
(see "Known gap" above). Stage 5 (levels as data) is still open.
