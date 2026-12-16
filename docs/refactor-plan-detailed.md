# Architect plan — visibility-polygon refactor of the wave/echo system

Spec: `План упрощения системы волны и эха.md` (the user's plan; not redesigned here).
Baseline: HEAD 6e3000f, EditMode 181/181, PlayMode 58 tests, console 0 errors.
Editor: `/home/gor/Unity/Hub/Editor/6000.6.4f1/Editor/Unity`.

All paths absolute from the repo root `/home/gor/Desktop/games/unity/EchoLocation`.

---

## 0. Decisions the implementer must NOT re-litigate

**D1 — Side-by-side, not in-place.** Stages 2, 3, 4 each add a NEW component next
to the old one and pick between them with one bool on `TuningAsset`. The game is
playable at every commit; rollback is flipping the bool. The three flags are
deleted in Stage 6. Flags (all `public bool`, default **false**, on
`Assets/Game/TuningAsset.cs`, NOT mirrored into `TuningData`):
`useGpuSurfaceMemory`, `useGpuWaveRenderer`, `useVisibilityGating`.
`Assets/Game/GameBootstrap.cs:Start()` enables exactly one of each pair
(`component.enabled = flag` / `!flag`), and `SceneBuilder` wires both.

**D2 — The CPU keeps a reveal ledger, and that ledger is the test surface.**
The plan already requires it ("CPU хранит объединение уже подсвеченных интервалов
по каждому отрезку"). It is also the only way the ~15 PlayMode tests that assert
"this wall stayed dark" survive the loss of `room.Samples` indices. New engine-free
`Assets/Core/RevealLedger.cs`. `SurfaceMemoryGpu` exposes a **point query**
`MemoryState StateAt(Vector2 world)` / `float BrightnessAt(Vector2 world)` /
`int RevealedSegmentCount` on top of it. Test rewrites go
`StateOf(sampleIndex)` -> `StateAt(worldPoint)`.

**D3 — `MemoryTimer` becomes a stateless curve, not a deletion.** The hold/fade
contract must still be shared by the shader, the ledger query and the audio volume
("одна общая кривая"). `Assets/Core/MemoryTimer.cs` -> `Assets/Core/MemoryCurve.cs`,
keeping `enum MemoryState` and adding
`static MemoryState State(float age, float hold, float fade)` and
`static float Brightness(float age, float hold, float fade)`.
`MemoryTimerTests.cs` is rewritten as `MemoryCurveTests.cs`, not deleted.

**D4 — `k` is split.** The plan packs `k = bounceKeep × reflectivity` into a vertex
attribute. `bounceKeep` is constant across the whole mesh, so it ships as the
uniform `_BounceKeep` and the per-vertex attribute carries `reflectivity` alone;
the shader reconstructs the product where the plan uses it. Deliberate deviation,
zero behaviour difference.

**D5 — the reach cutoff keeps today's semantics.** Shader cutoff is
`d <= R·bk/(1+bk)` using **bounceKeep only**, exactly reproducing
`WaveMath.EchoReturnBudget` / `RevealGate.EchoReachesPlayer`; `reflectivity` stays a
brightness multiplier plus the hard `> 0.01` gate (`RevealGate.PassesReflectivity`).
Taking the plan's literal `d <= R·k/(1+k)` with `k = bk·reflectivity` would cut a
0.2-reflectivity wall's reach from `0.6·(7.5-d) >= d` to `0.12·(7.5-d) >= d`
(reach 2.81 m -> 0.80 m) and silently break
`PlayMode/ReflectivityRevealTests.PartialReflectivityWall_Reveals_ButAtMeasurablyLowerStrength`.
See Open Question Q1.

**D6 — `SurfaceSampling.EdgeNormal` survives.** Only `Subdivide` is deleted
(verified live call sites: `WallRuler.cs:71`, `RoomBuilder.cs:221`,
`EchoScheduler.cs:141`).

**D7 — `AudioListener_SharesThePlane_WithEveryEchoSource`
(`Assets/Tests/PlayMode/GameplayTests.cs:83-102`) is not touched.** It depends on
nothing being deleted. Any diff hunk inside those lines is a review failure.

**D8 — every new `.shader` ships behind a committed `.mat`.** Follow
`SceneBuilder.LoadOrCreateVertexColorMaterial()` (`Assets/Editor/SceneBuilder.cs:107-116`)
exactly: `Shader.Find` at **editor** time inside SceneBuilder, `AssetDatabase.CreateAsset`,
material assigned to the component's serialized `material` field. Never `Shader.Find`
at runtime (`SceneBuilder.cs:90-92`).

---

## 1. Sequencing

```
Stage 1 (Core/, no Game changes)              <- independent, lands first
   |
   +--> Stage 2 (SurfaceMemoryGpu + shader)   <- needs Stage 1 intervals
   |        |
   |        +--> Stage 4 (EchoScheduler + audio)  <- needs Stage 2 chunks to gate
   |
   +--> Stage 3 (WaveRendererGpu + shader)    <- needs Stage 1 polygon only;
   |                                             INDEPENDENT of Stage 2 and 4
   +--> Stage 5 (SurfaceAcoustics / level data) <- needs Stage 1 RoomSegments only;
                                                  INDEPENDENT of 2/3/4
Stage 6 (deletions)                           <- only after 2, 3 and 4 are flag-on and green
```

Stages 2 and 3 may be built in either order or in parallel worktrees. Stage 5 may be
deferred entirely without blocking Stage 6 if the colour-by-material attribute is
sourced from the existing `materialId` table instead (it is, in Stage 2).

**Playability between stages** is guaranteed by D1: with all three flags `false` the
game is byte-for-byte today's game. A stage is "landed" when its flag is flipped to
`true` in `Tuning.asset` and the suite is green; it is "rolled back" by flipping that
one bool, with no code revert.

---

## 2. Stage 1 — visibility polygon in `Core/`

### Files
- NEW `Assets/Core/RoomSegments.cs`
- NEW `Assets/Core/Visibility.cs`
- NEW `Assets/Core/RevealLedger.cs`
- NEW `Assets/Game/RoomSegmentsFactory.cs`
- MOD `Assets/Game/RoomBuilder.cs` (add `public RoomSegments Segments { get; private set; }`, filled at the end of `Build()`)
- NEW `Assets/Tests/EditMode/VisibilityTests.cs`
- NEW `Assets/Tests/EditMode/RoomSegmentsTests.cs`
- NEW `Assets/Tests/EditMode/RevealLedgerTests.cs`
- NEW `Assets/Tests/PlayMode/VisibilityVsRaysTests.cs`

Zero `UnityEngine` types in the three `Core/` files — they must compile under
`noEngineReferences: true`. Use `Vec2` (`Assets/Core/Vec2.cs`), `System.MathF`,
`System.Collections.Generic`.

### Types — exact

```csharp
// Assets/Core/RoomSegments.cs
namespace EchoLocation.Core
{
    public readonly struct Segment
    {
        public readonly int Id;              // index into RoomSegments.All
        public readonly Vec2 A, B;
        public readonly float Reflectivity;  // 0..1
        public readonly int MaterialId;      // 0 = wall, 1..5 = Box/Table/Pillar/Chair/Shelf
        public readonly bool InteriorIsLeft; // feeds SurfaceSampling.EdgeNormal
        public Segment(int id, Vec2 a, Vec2 b, float reflectivity, int materialId, bool interiorIsLeft);
        public Vec2 Normal { get; }          // SurfaceSampling.EdgeNormal(A, B, InteriorIsLeft)
        public float Length { get; }
        public Vec2 PointAt(float t);        // Vec2.Lerp(A, B, t), t in [0,1]
    }

    public readonly struct SegmentSource     // one closed polygon
    {
        public readonly Vec2[] Points;
        public readonly bool InteriorIsLeft;
        public readonly float[] EdgeReflectivity; // null => all 1f; else Points.Length entries
        public readonly int MaterialId;
    }

    public sealed class RoomSegments
    {
        public IReadOnlyList<Segment> All { get; }
        public static RoomSegments From(IReadOnlyList<SegmentSource> sources);
        public static Vec2[] Ngon(Vec2 centre, float radius, int sides); // pillar, sides = 16
    }
}
```

```csharp
// Assets/Core/Visibility.cs
namespace EchoLocation.Core
{
    public readonly struct VisibleInterval
    {
        public readonly int SegmentId;
        public readonly float T0, T1;   // 0 <= T0 < T1 <= 1, along Segment.A -> Segment.B
        public readonly float D0, D1;   // |Origin - PointAt(T0)| and |Origin - PointAt(T1)|
    }

    public readonly struct VisibilityPolygon
    {
        public readonly Vec2 Origin;
        public readonly Vec2[] Vertices; // CCW by angle around Origin, fan-ready, >= 3
        public readonly float[] Angles;  // Vertices[i].Angle() relative to Origin, ascending, for the O(log n) query
    }

    public static class Visibility
    {
        public const float Epsilon = 1e-4f;

        // Sweeps the segment endpoints by angle (Red Blob Games). maxRadius clamps
        // open directions. intervals is cleared and refilled (caller-owned, reused).
        public static VisibilityPolygon Compute(Vec2 origin, RoomSegments segments,
                                                float maxRadius, List<VisibleInterval> intervals);

        // O(log n): binary-search Angles for the wedge containing point, then test
        // the point is on the Origin side of that wedge's chord.
        public static bool IsVisible(in VisibilityPolygon poly, Vec2 point);

        // Nudge an origin that sits within Epsilon of one or more segments off them,
        // along the sum of their interior normals. Called at the top of Compute.
        public static Vec2 Unstick(Vec2 origin, RoomSegments segments);

        // Deterministic cost counter for the perf test; set by Compute, not asserted on time.
        public static int LastSegmentTestCount { get; }
    }
}
```

```csharp
// Assets/Core/RevealLedger.cs
namespace EchoLocation.Core
{
    // Union of revealed sub-intervals per segment, with the newest reveal time
    // per sub-interval. Backs both the residual trail mesh and StateAt/BrightnessAt.
    public sealed class RevealLedger
    {
        public RevealLedger(int segmentCount);
        public void Record(int segmentId, float t0, float t1, float revealTime);
        public int IntervalCount(int segmentId);
        public (float t0, float t1, float revealTime) IntervalAt(int segmentId, int i);
        public bool TryGetRevealTime(int segmentId, float t, out float revealTime);
        public void Clear();
    }
}
```

Merge rule for `Record`: overlapping or touching (gap <= `Visibility.Epsilon`)
sub-intervals merge, and the merged entry keeps `max(revealTime)`.

### `RoomSegmentsFactory` (Game layer, the only place that knows Unity types)

`public static RoomSegments From(RoomBuilder room, int pillarSides = 16)`:
1. room polygon -> `SegmentSource(room.RoomPolygon points, InteriorIsLeft: true, room.WallEdgeReflectivity, MaterialId: 0)`
2. each `room.ObjectEchoSources` with `IsCircle == false` ->
   `SegmentSource(source.Polygon points, InteriorIsLeft: false, null, source.MaterialId)`
   with `EdgeReflectivity` filled from `EchoAudio.ReflectivityOf(source.MaterialId)`
3. each `IsCircle == true` -> `RoomSegments.Ngon(source.Center, source.Radius, 16)`,
   `InteriorIsLeft: false`, same reflectivity rule, `MaterialId: 3`
Segment ids are assigned in that order, contiguous from 0.

### Ordered steps (test first every time)

1. **RED** `EditMode/RoomSegmentsTests.cs`:
   `From_Heptagon_ProducesSevenSegments_WithInteriorNormalsPointingInward`,
   `From_WithPerEdgeReflectivity_CarriesEachEdgesOwnValue`,
   `Ngon_SixteenSides_PutsEveryVertexOnTheCircle_AndClosesTheLoop`.
   GREEN: implement `Segment`, `SegmentSource`, `RoomSegments`.
2. **RED** `EditMode/VisibilityTests.cs` happy path (names in §4 below),
   GREEN: implement the angular sweep + interval emission.
3. **RED** the degenerate list (§4), GREEN: `Epsilon`, `Unstick`, collinear/coincident handling.
4. **RED** `IsVisible` tests, GREEN: the wedge binary search.
5. **RED** `EditMode/RevealLedgerTests.cs`:
   `Record_DisjointIntervals_StaysSeparate`,
   `Record_OverlappingIntervals_MergesAndKeepsTheNewerRevealTime`,
   `Record_TouchingWithinEpsilon_Merges`,
   `TryGetRevealTime_InsideAGap_ReturnsFalse`.
   GREEN: implement `RevealLedger`.
6. **RED** `EditMode/VisibilityPerfTests.cs`
   `Compute_SegmentTestCount_GrowsSubQuadratically_WhenSegmentCountDoubles`:
   build 32 / 64 / 128-segment rooms, assert
   `count(128) < 4 * count(32)` (an O(n^2) sweep would be >= 16x). GREEN by construction.
7. **RED** `PlayMode/VisibilityVsRaysTests.cs`
   `VisibilityIntervals_CoverEveryDirectRayTouch_ExceptWithinOneSampleOfACorner`:
   loads `RevealGatingTest` scene, for each of the four positions used by
   `RevealGatingTests` (`(2.6,0.6)`, `(1.3,0.85)`, `(1.1,0.7)`, `(-2.8,-2.8)`)
   captures `WaveSystem.OnVoiceEmitted` hits with `Bounces == 0`, and asserts every
   hit's sample position lies within `0.05` of some visible interval **unless** it is
   within `tuning.sampleSpacing` (0.25) of a room-polygon vertex. Vacuity guard:
   `Assert.Greater(hits.Length, 0)`.
   GREEN: wire `RoomBuilder.Segments` in `Build()`.

### Acceptance criteria
`Given` the heptagon or `HotelCorridor` room and any legal player position,
`when` `Visibility.Compute` runs, `then` the returned polygon is a simple fan
around the origin with no self-intersections, every emitted interval lies on a real
segment with `T0 < T1`, and every direct ray touch from the old `WaveSystem` at the
same origin is covered except within one `sampleSpacing` of a polygon vertex.
No `UnityEngine` symbol appears in `Assets/Core/*.cs`.

### Validation
```sh
U=/home/gor/Unity/Hub/Editor/6000.6.4f1/Editor
$U/Unity -batchmode -projectPath . -runTests -testPlatform EditMode \
  -testResults /tmp/edit.xml -logFile /tmp/edit.log
```
plus `grep -c 'result="Failed"' /tmp/edit.xml` must print `0`.

---

## 3. Stage 2 — wall reveal in the shader (`SurfaceMemoryGpu`)

### Files
- NEW `Assets/Shaders/SurfaceReveal.shader` (`EchoLocation/SurfaceReveal`)
- NEW `Assets/Materials/SurfaceReveal.mat`, `Assets/Materials/SurfaceTrail.mat` (same shader, `_TrailMode` 0 / 1)
- NEW `Assets/Game/SurfaceMemoryGpu.cs`
- NEW `Assets/Core/MemoryCurve.cs` (D3; `Assets/Core/MemoryTimer.cs` stays until Stage 6)
- MOD `Assets/Game/TuningAsset.cs` (+`useGpuSurfaceMemory`, `revealChunkMeters = 0.5f`, `trailFloor = 0.12f`, `pillarSegmentCount = 16`)
- MOD `Assets/Editor/SceneBuilder.cs` (`LoadOrCreateSurfaceRevealMaterials()`, wire `SurfaceMemoryGpu` into all three scene builders next to `SurfaceMemory`)
- MOD `Assets/Game/GameBootstrap.cs` (enable one of the pair)
- NEW `Assets/Tests/EditMode/MemoryCurveTests.cs` (rewrite of `MemoryTimerTests.cs`)
- NEW `Assets/Tests/PlayMode/SurfaceMemoryGpuTests.cs`

### Mesh — exact channel layout (this is the part that must not be invented)

Per visible interval, chunked into pieces of at most `revealChunkMeters` (0.5 m).
Each chunk emits **4 vertices** (2 cross-pairs: chunk start inner/outer, chunk end
inner/outer) and 2 triangles. `Mesh.SetVertices` / `SetColors` / `SetUVs(0, ...)` /
`SetUVs(1, ...)` / `SetTriangles`, built with `List<>` fields reused across presses
(same pattern as `SurfaceMemory._verts/_colors/_tris`).

| Channel | C# API | Type | Contents |
|---|---|---|---|
| POSITION | `SetVertices(List<Vector3>)` | float3 | the point **on the wall**, `z = 0`. Identical for the inner and outer vertex of a cross-pair — the outward offset is applied in the vertex shader, so the mesh is resolution-independent and never rebuilt on a resolution change. |
| COLOR | `SetColors(List<Color>)` | float4 | `rgb` = material colour (Stage 5 `SurfaceAcoustics`, otherwise `tuning.revealColor` for `materialId == 0` and the `EchoAudio` material table hue otherwise); `a` = **gate**, 1 = allowed, 0 = suppressed by Stage 4. |
| TEXCOORD0 | `SetUVs(0, List<Vector4>)` | float4 | `x` = `crossT` (0 = room-facing edge, 1 = outer edge); `y` = 0 (reserved); `zw` = outward unit direction (`-Segment.Normal`). |
| TEXCOORD1 | `SetUVs(1, List<Vector4>)` | float4 | `x,y` = source position `S` (the press origin); `z` = `tPress`; `w` = `reflectivity` (D4). |

No normals, no tangents, no UV2+. Four channels total.

### Shader — exact

```
Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
Cull Off  ZWrite Off  Lighting Off  Fog { Mode Off }
BlendOp Max
Blend One One
```
Properties: `_TrailMode` (float, 0 or 1).
Globals, set once per frame by `SurfaceMemoryGpu.Update()` via `Shader.SetGlobalFloat`:
`_EchoTime`, `_WaveSpeed`, `_LifeDistance`, `_BounceKeep`, `_HoldSeconds`,
`_FadeSeconds`, `_StripeWidthPx`, `_WorldPerPixel`, `_GradientDecay`, `_TrailFloor`.

Vertex: `world = v.vertex.xy + v.uv0.zw * (_StripeWidthPx * _WorldPerPixel * v.uv0.x)`;
pass through `wallPos = v.vertex.xy`, `src = v.uv1.xy`, `tPress = v.uv1.z`,
`refl = v.uv1.w`, `crossT = v.uv0.x`, `color`.

Fragment:
```
d = distance(wallPos, src);
clip(_LifeDistance * _BounceKeep / (1 + _BounceKeep) - d);   // D5
revealTime = tPress + 2 * d / _WaveSpeed;
age = _EchoTime - revealTime;
clip(age);                                                    // not yet returned
m = (age <= _HoldSeconds) ? 1 : saturate(1 - (age - _HoldSeconds) / _FadeSeconds);
m = lerp(m, _TrailFloor, _TrailMode);                         // trail material is flat
cross = exp(-_GradientDecay * crossT) * step(crossT, 0.999);  // GradientFalloff, in-shader
a = color.a * refl * m * cross;
clip(a - 0.002);
return float4(color.rgb * a, a);
```

### Ring buffer + trail
`SurfaceMemoryGpu` owns **5 child GameObjects**, each `MeshFilter` + `MeshRenderer`
with probes off (`SceneBuilder.DisableProbes`): slots 0..3 use `SurfaceReveal.mat`
and are written round-robin, one per press; slot 4 uses `SurfaceTrail.mat` and is
rebuilt once per press from `RevealLedger`. No `LateUpdate` on any of them.
`MeshRebuildCount` is a public counter incremented on every `Mesh.SetVertices`.

### Ordered steps
1. **RED** `EditMode/MemoryCurveTests.cs` — port all 10 `MemoryTimerTests` cases to
   `MemoryCurve.State(age, hold, fade)` / `Brightness(age, hold, fade)`.
   GREEN: `Assets/Core/MemoryCurve.cs`.
2. **RED** `PlayMode/SurfaceMemoryGpuTests.cs`
   `Press_BuildsOneChunkedStrip_PerVisibleInterval_WithNoChunkLongerThanHalfAMetre`
   (reads the mesh back, checks every chunk's POSITION span).
   GREEN: the mesh builder.
3. **RED** `..._WritesSourceTPressAndReflectivity_IntoUv1`
   (reads `mesh.GetUVs(1, ...)`, asserts `xy == press origin`, `z == press time`,
   `w == the segment's reflectivity`). GREEN.
4. **RED** `..._StateAt_FollowsHoldThenFadeThenForgotten`
   (ledger-backed `StateAt(point)` over an advanced manual clock). GREEN.
5. **RED** `..._MeshRebuildCount_DoesNotIncrease_OverThirtyIdleFrames_AfterAPress`.
   GREEN — this is the "`LateUpdate` для памяти не нужен" acceptance criterion made executable.
6. **RED** `..._RingBuffer_KeepsAtMostFourPresses_AndTheTrailMeshSurvivesTheFifth`. GREEN.
7. Shader + the two `.mat` assets + `SceneBuilder` wiring; regenerate scenes
   (`-executeMethod EchoLocation.EditorTools.SceneBuilder.CIBuildScenes`).
8. Flip `useGpuSurfaceMemory` to `true` in `Assets/Settings/Tuning.asset` only after
   the screenshot gate below passes.

### Acceptance criteria
`Given` a press from any of the four reference positions, `when` the echo return time
passes, `then` the lit stretch of wall matches the Stage-0 reference frame to the eye
(same walls lit, same extent, hard cut at corners); `and` a wall revealed more than
`hold+fade` ago still shows at `_TrailFloor`; `and` `MeshRebuildCount` is constant
across idle frames; `and` nothing in the scene calls `Shader.Find` at runtime.

### Validation
EditMode + PlayMode as in Stage 1, plus the **visual gate** (the plan's own
"сравнение с эталоном"), which is a manual human check — see §7:
```sh
$U/Unity -batchmode -projectPath . \
  -executeMethod EchoLocation.EditorTools.CaptureTool.CIShotSet -logFile /tmp/shots.log
```
captures into `Logs/shots`. Capture once with the flag `false` (reference), once with
it `true`, and put both sets in front of the user.

---

## 4. Stage 1 degenerate-geometry test list (`Assets/Tests/EditMode/VisibilityTests.cs`)

Happy path first:
- `Rectangle_FromTheCentre_SeesAllFourWallsEndToEnd` — 4 intervals, each `T0 ~ 0`, `T1 ~ 1`.
- `ConcaveNotch_FromOutsideTheNotch_LeavesTheHiddenWallUnlisted` — the heptagon's
  `D(1,1)-E(1,3)` notch from `(2.6,0.6)`: no interval on `E-F` or `F-G`.
- `Pillar_CastsAHardShadow_SplittingTheWallBehindItIntoTwoIntervals` — exactly two
  intervals on that wall, with a gap whose angular width matches the pillar's.

Degenerate, one test each, matching the plan's risk table:
| Test name | Asserts |
|---|---|
| `CoincidentVertices_ProduceNoDuplicateOrZeroLengthIntervals` | square with vertex 2 duplicated; every emitted interval has `T1 - T0 > Epsilon`, polygon vertex count unchanged vs the clean square |
| `CollinearWalls_MergeIntoOneContinuousSweep_WithNoSpuriousSpike` | three collinear segments forming one straight wall; three intervals covering `[0,1]` each, and the polygon has no vertex that pokes past the wall line by more than `Epsilon` |
| `PlayerExactlyOnAnEdge_IsNudgedInward_AndStillSeesTheWholeRoom` | origin at `(0,-3)` on the heptagon's bottom wall; `Compute` returns a non-degenerate polygon with `SignedArea != 0` and at least 5 intervals; no NaN in any vertex |
| `PlayerExactlyOnAVertex_IsNudgedAlongTheBisector_AndProducesASimplePolygon` | origin at `(3,-3)`; polygon is simple (`new Polygon(vertices).IsSimple()`), no NaN |
| `PlayerFlushInACorner_SeesBothAdjacentWalls_AndNeitherDisappears` | origin at `(-3+1e-5, -3+1e-5)`; intervals exist on both `G-A` and `A-B`, each with `T1-T0 > 0.5` |
| `SixteenGonPillar_ProducesSixteenSegments_AndAtMostNineAreVisibleFromOutside` | strictly fewer than 16 visible, at least 7 (a convex 16-gon shows at most half plus one) |
| `NestedObjectInsideTheRoom_IsOccludedByItsOwnFarSide` | box object inside the heptagon: visible intervals exist on the two near faces and none on the two far faces |

Plus the query:
- `IsVisible_PointOnAVisibleWall_IsTrue`
- `IsVisible_PointBehindThePillar_IsFalse`
- `IsVisible_PointOutsideTheRoom_IsFalse`
- `IsVisible_TheOriginItself_IsTrue`

Every one of these runs in EditMode with pure `Core` types. Confirm each fails for
the right reason (missing type / wrong count), never with a compile error alone.

---

## 5. Stage 3 — wave rings in the shader (`WaveRendererGpu`)

### Files
- NEW `Assets/Shaders/WaveRing.shader` (`EchoLocation/WaveRing`)
- NEW `Assets/Materials/WaveRing.mat`
- NEW `Assets/Game/WaveRendererGpu.cs`
- MOD `Assets/Game/WaveSystem.cs` — ADD (do not yet remove anything) a per-press
  visibility pass behind `useGpuWaveRenderer`: compute the polygon + intervals, store
  them on a new `public readonly List<VisibilityWave> ActiveVisibilityWaves`
  (`struct VisibilityWave { float StartTime; Vec2 Origin; Vec2[] Fan; VisibleInterval[] Intervals; MirrorWave[] Mirrors; }`).
- MOD `Assets/Game/TuningAsset.cs` (+`useGpuWaveRenderer`, `mirrorStrengthScale = 0.5f`)
- MOD `Assets/Editor/SceneBuilder.cs`, `Assets/Game/GameBootstrap.cs`
- NEW `Assets/Tests/PlayMode/WaveRendererGpuTests.cs`

### Mesh — exact channel layout
One triangle fan per wave: vertex 0 = `Origin`, vertices 1..n = `VisibilityPolygon.Vertices`,
triangles `(0, i, i+1)` plus the closing `(0, n, 1)`.

| Channel | C# API | Contents |
|---|---|---|
| POSITION | `SetVertices` | fan vertex world xy, `z = 0` |
| TEXCOORD0 | `SetUVs(0, List<Vector4>)` | `xy` = the wave's source `S` (the real origin, or the mirror source `S'`); `z` = `tPress`; `w` = `strengthScale` (1.0 direct, `bounceKeep * reflectivity * mirrorStrengthScale` for a mirror fan) |

No colour channel: ring colour is the uniform `_RingColor`.

Mirrors: for each visible interval with `reflectivity > 0.01`, mirror `S` across that
segment's line to get `S'`, run `Visibility.Compute(S', segments, remainingBudget, ...)`
and clip the resulting fan to the angular window subtended by the interval as seen from
`S'`. Budget: `remainingBudget = bounceKeep * reflectivity * (lifeDistance - D0)`.
Cap at `tuning.maxLineCastsPerFrame`-equivalent: at most 8 mirror fans per press,
chosen by largest `reflectivity * (T1 - T0) * Segment.Length`.

### Shader
`Blend One One`, `BlendOp Add`, `ZWrite Off`, `Cull Off`.
Globals: `_EchoTime`, `_WaveSpeed`, `_RingSpacingWorld`, `_HalfWidthWorld`,
`_LifeDistance`, `_FadeStart`, `_RingStrengths` (float4 = `1.0, 0.6, 0.35, 0.18`),
`_RingColor`.
Fragment: `d = distance(world, src)`; `front = _WaveSpeed * (_EchoTime - tPress)`;
`a = max` over `r = 0..3` of `_RingStrengths[r] * saturate(1 - abs(d - (front - r*_RingSpacingWorld)) / _HalfWidthWorld)`;
then `a *= DistanceFalloff(front, _LifeDistance, _FadeStart) * strengthScale`;
`clip(a - 0.003)`. Everything outside the thin band is discarded, which is the
plan's own answer to the fill-rate risk.

### Ordered steps
1. **RED** `PlayMode/WaveRendererGpuTests.cs`
   `Press_BuildsOneTriangleFan_WhoseVertexCountMatchesTheVisibilityPolygon`. GREEN.
2. **RED** `..._MeshRebuildCount_IsOnePerPress_NotOnePerFrame` (30 idle frames). GREEN.
3. **RED** `..._EveryFanVertex_CarriesTheSourceAndPressTime_InUv0`. GREEN.
4. **RED** `..._ReflectiveWall_AddsAMirrorFan_AndAZeroReflectivityWallDoesNot`
   (HotelCorridor top room 2, `cx = 13.75`, the 0.0 wall). GREEN.
5. **RED** `..._MirrorFanCount_IsCappedAtEight_InTheHotelCorridor`. GREEN.
6. Shader + `.mat` + `SceneBuilder`; regenerate scenes; flip `useGpuWaveRenderer`.

### Acceptance criteria
`Given` a press, `when` the wave expands, `then` the ring stack is cut hard at every
corner (no ring pixel in the shadow region), reflected rings appear off walls with
`reflectivity > 0`, no mesh is rebuilt after the press frame, and
`Voice_RespectsCooldown...` / `ExpiredWave_IsPruned_FromActiveWaves` still pass.

---

## 6. Stage 4 — scheduler, gating and audio

### Files
- MOD `Assets/Game/EchoScheduler.cs` — behind `useVisibilityGating`, replace
  `_pending` / `_pendingWallEcho` with:
  ```csharp
  private struct RevealChunk { public float RevealAt; public int SegmentId;
      public float T0, T1; public int MeshSlot, VertexStart, VertexCount; public bool Settled; }
  private struct AudioEvent { public float RevealAt; public Vector2 Point;
      public float Distance; public int MaterialId; public float Reflectivity; }
  ```
  plus `private VisibilityPolygon _playerPoly; private Vector2 _playerPolyOrigin;`
  recomputed in `Update()` only when
  `Vector2.Distance(player.position, _playerPolyOrigin) > tuning.playerMoveEpsilon` (0.1).
  At `RevealAt`: `Visibility.IsVisible(_playerPoly, chunkMidpoint)` — **no
  `Physics2D.Raycast`, no `RevealGate.FacesPlayer`**. Invisible chunk ->
  `surfaceMemoryGpu.SuppressChunk(slot, vertexStart, vertexCount)` (writes COLOR.a = 0)
  and the paired `AudioEvent` is dropped.
- MOD `Assets/Game/EchoAudio.cs` — pool `tuning.audioVoiceCap` (16), remove
  `AudioLowPassFilter` creation, generate `tuning.clipVariantCount` (4) pre-filtered
  clips in `Awake()` via a one-pole low-pass at 18000 / 8000 / 3000 / 900 Hz,
  select with the new `EchoAudioMath.ClipVariant`.
- MOD `Assets/Core/EchoAudioMath.cs` — drop the `interferenceGain` parameter; add
  `public static int ClipVariant(float cutoffHz, int variantCount)`.
- MOD `Assets/Game/TuningAsset.cs` (+`useVisibilityGating`, `playerMoveEpsilon = 0.1f`,
  `clipVariantCount = 4`; `audioVoiceCap` 24 -> 16).
- MOD `Assets/Game/SurfaceMemoryGpu.cs` (+`SuppressChunk`).

### Ordered steps
1. **RED** `EditMode/EchoAudioMathTests.cs` add
   `ClipVariant_PicksTheNearestBakedCutoff` and
   `ClipVariant_IsClampedToTheVariantRange`; delete
   `Volume_ScalesWithInterferenceGain` (:58) and
   `Volume_IsClampedToOne_WhenConstructiveGainWouldOvershoot` (:66). GREEN.
2. **RED** `PlayMode/RevealGatingTests.cs` rewrite (see §7). GREEN.
3. **RED** `PlayMode/GameplayTests.cs`
   `VoicePress_ProducesAtLeastOneAudioEvent` must still pass with the 16-voice pool;
   add `EchoAudio_Pool_HasNoAudioLowPassFilter_AndSixteenVoices`. GREEN.
4. **RED** `PlayMode/EchoSchedulerVisibilityTests.cs`
   `PlayerWalksBehindAWall_BeforeTheEchoReturns_ChunkIsSuppressed_AndNoClickPlays`
   (`DebugSeams.ForcePlayerAt` mid-flight, manual clock) and
   `Scheduler_IssuesNoPhysics2DRaycast_DuringAFullVoiceCycle` (assert
   `scheduler.LineCastsIssuedThisFrame == 0` every frame of the drain loop). GREEN.
5. Flip `useVisibilityGating`.

### Acceptance criteria
Clicks fire at the same instant the matching chunk lights; a surface the player can no
longer see produces neither light nor sound; `LineCastsIssuedThisFrame` stays 0 for a
whole voice cycle; `AudioListener_SharesThePlane_WithEveryEchoSource` untouched and green.

---

## 7. Stage 5 — levels as data (smallest viable version)

Deliberately scoped down: the plan's "prefab or ScriptableObject level" is a feature,
not a refactor, and nothing in Stages 1-4 needs it.

- NEW `Assets/Game/SurfaceAcoustics.cs` — `MonoBehaviour` with
  `public float reflectivity = 1f; public int materialId = 0; public float pitch = 1f; public Color color = Color.white;`
- MOD `Assets/Game/RoomSegmentsFactory.cs` — if the source `GameObject` carries a
  `SurfaceAcoustics`, its fields win over the hardcoded tables.
- MOD `Assets/Game/RoomBuilder.cs` — `BuildObject` attaches a `SurfaceAcoustics`
  populated from today's tables, so behaviour is identical on day one.
- NEW `Assets/Tests/PlayMode/SurfaceAcousticsTests.cs`
  `SurfaceAcousticsOverride_WinsOverTheMaterialIdTable`,
  `WithoutSurfaceAcoustics_TheMaterialIdTableStillApplies`.
`RoomBuilder` / `HotelLayout` stay as the editor generator, per the plan.
A ScriptableObject level format is **not** planned — see §10.

---

## 8. Stage 6 — deletion order, and the decision for every invalidated test file

Nothing here starts until `useGpuSurfaceMemory`, `useGpuWaveRenderer` and
`useVisibilityGating` are all `true` in `Assets/Settings/Tuning.asset` and the full
suite is green with them on.

### Deletion order
1. **After Stage 4 proves out** — interference, everywhere at once (it has no other
   dependents): `Assets/Core/Interference.cs`, `WaveSystem.ComputeInterferenceGains` +
   `TryAddMirrorContribution` + `OnSegment` + `SegmentsIntersect` + `Cross`,
   `RevealGate.PassesInterference`, `SampleHit.InterferenceGain`,
   `EchoScheduler.NearestInterferenceGain`, the `interferenceGain` argument in
   `EchoAudioMath.Volume` and `SurfaceMemory.Reveal`, and the six `interference*`
   tuning fields.
2. **After Stage 3 proves out** — `Assets/Core/WaveFront.cs`,
   `Assets/Core/FrontTopology.cs`, `Assets/Core/RayPath.cs`,
   `Assets/Game/WaveRenderer.cs`, and from `WaveSystem`: `CastRay`,
   `RefineSplitEdge`, `BucketProxy`, `ReduceToSamplePoints`, `ToVec2Array`,
   `WaveData`, `ActiveWaves`, `LastCastRayCount`, `SampleHit`, `OnVoiceEmitted`.
   `WaveSystem` keeps `EmitVoice`, `VoiceBlockedUntil`, `PruneExpired`,
   `PixelsToWorldRingSpacing` and now only calls `Visibility.Compute`.
3. **After Stage 2 proves out** — `Assets/Game/SurfaceMemory.cs`,
   `Assets/Game/SurfaceSampleSet.cs`, `Assets/Core/MemoryTimer.cs`,
   `SurfaceSampling.Subdivide` (keep `EdgeNormal` — D6),
   `RoomBuilder.Samples` / `AddPolygonSamplesWithCorners`'s subdivision /
   `AddPillarSamples`, `GapBridgeFactor`.
   `Assets/Core/GradientFalloff.cs` is **kept** — `WallRuler` does not use it, but
   `GradientFalloffTests` pins the curve the shader now implements; keeping the Core
   function and the shader's `exp(-decay*t)` in sync is cheaper than losing the test.
4. **Last** — the three feature flags, the dead `TuningAsset` fields
   (`rayCount`, `maxExtraRays`, `bisectSteps`, `sampleSpacing`, `maxSegment`,
   `maxDrawnBounces`), and `AgentScripts/CheckRayBudget.cs` +
   `AgentScripts/CheckGaOcclusion.cs` + `AgentScripts/VerifyVisualLifeDistance.cs`.

### `AgentScripts/` — the decision the plan did not make
These three files live **outside `Assets/`**, are not compiled by Unity, and exist only
to be pasted into a live Editor via the pipeline's eval. All three read APIs that die:
`CheckRayBudget.cs:30` (`WaveSystem.LastCastRayCount`),
`CheckGaOcclusion.cs:52-68` (`room.Samples` + `SurfaceMemory.StateOf`),
`VerifyVisualLifeDistance.cs:38` (`EchoScheduler._pending`).
**Decision: delete all three in step 4.** They are diagnostics for subsystems that
cease to exist; nothing references them; `BuildScenesRunner.cs`, `DiagExecute.cs` and
`DiagRaycast.cs` are untouched and stay.

### Per-file decision for every affected test

| File | Decision | Note |
|---|---|---|
| `EditMode/WaveFrontTests.cs` (23) | **DELETE** | tests `WaveFront.BuildRuns` + `FrontTopology.IsSplit` + `RayPath.TryEvaluate`, all three types deleted. Replaced in spirit by `WaveRendererGpuTests`. |
| `EditMode/InterferenceTests.cs` (12) | **DELETE** | the feature is removed by the plan. |
| `EditMode/MemoryTimerTests.cs` (10) | **REWRITE** -> `EditMode/MemoryCurveTests.cs` | same 10 hold/fade/forgotten assertions against the stateless `MemoryCurve` (D3). Do not drop a single case. |
| `EditMode/SurfaceSamplingTests.cs` (4) | **REWRITE** | delete `Subdivide_ShortEdge_KeepsBothEndpoints` (:9), `Subdivide_SpacingNeverExceedsRequested` (:19) and `SampleCount_ForTheRoomPolygon_IsAboutTwoEighty` (:39). **KEEP** `Normals_PointIntoTheRoomInterior` (:31) — `EdgeNormal` lives on. |
| `EditMode/FullVoiceCycleTests.cs` (1) | **REWRITE** | the "whole cycle in Core with no scene" gate survives; swap `SurfaceSampling.Subdivide` (:36) for `Visibility.Compute` on a `RoomSegments` built from the same polygon, and `new MemoryTimer` (:45) for `MemoryCurve`. |
| `EditMode/RevealGateTests.cs` (12) | **REWRITE** | delete the three `PassesInterference_*` (:40-63); keep the other 9. |
| `EditMode/EchoAudioMathTests.cs` (10) | **REWRITE** | delete the 2 interference cases (:58, :66); add the 2 `ClipVariant` cases. Net 10. |
| `EditMode/TuningDataTests.cs` (4) | **REWRITE** | delete `Defaults_IncludeTheInterferenceFields` (:40-48); in `Defaults_MatchTheDesignDocTable` drop the `RayCount` (:13) and `MaxDrawnBounces` (:23) assertions and change `WaveSpeed` 2f -> **5f** (:12) and `LifeSeconds` 1f -> **1.5f** (:21), per §9. The other two tests are untouched. |
| `EditMode/GradientFalloffTests.cs` (4) | **KEEP UNCHANGED** | pins the curve the shader implements. |
| `EditMode/WaveMathTests.cs` (28) | **KEEP** | audit only: anything asserting `MaxDrawnBounces == 2` or `IsDrawn` with a bounce cap moves with step 2 of the deletion order; `IsDrawn` itself is deleted only if it ends up with no caller. |
| `PlayMode/SurfaceSampleSetTests.cs` (3) | **DELETE** | `SurfaceSampleSet` is deleted. |
| `PlayMode/SurfaceMemoryLoopTests.cs` (2) | **REWRITE** -> `PlayMode/SurfaceMemoryGpuRingTests.cs` | the contract ("a fully revealed closed surface renders with no seam at its own start vertex") survives; re-express as: reveal every interval of the pillar's 16 segments, assert the strip's chunk endpoints form a closed cycle (first chunk's start point == last chunk's end point within 1e-3). Do **not** delete the contract. |
| `PlayMode/RevealGatingTests.cs` (7) | **REWRITE, 6 of 7** | see the table below — this is the file to be most careful with. |
| `PlayMode/GameplayTests.cs` (32) | **REWRITE 2 of 32, DELETE 2** | DELETE `ConcaveCorner_ProducesBothConstructiveAndDestructiveSamples` (:603) and `VoicePress_WallEchoAudio_CarriesNonTrivialInterferenceGain` (:637). REWRITE `VoicePress_FromRoomCentre_RevealsAtLeastOneObjectSample` (:135) and `ZeroReflectivityWall_NeverReveals_FromInsideItsOwnRoom` (:728) onto `StateAt(worldPoint)`. REWRITE the mechanics-only parts of `ReflectedRay_EndsAtItsTruncatedBudget...` (:322), `ChangingBounceKeep_MovesAReflectedRaysEndDistance` (:362), `Reflections_AreNeverSecondOrder` (:412), `Split_IsLeftAsAHardCutoff_NoFanRaysSeeded` (:451), `Wave_VisualLifeDistance_CoversTheSlowestPendingReveal` (:472) against the mirror-fan data of Stage 3 (`ActiveVisibilityWaves[..].Mirrors`). **Lines 83-102 are not to be touched (D7).** |
| `PlayMode/ReflectivityRevealTests.cs` (3) | **REWRITE** | the contract (0.0 never reveals, 0.2 reveals dimmer, 1.0 reveals full) is the hotel feature's whole point. Replace `SamplesOnSegment` with probe points every 0.25 m along the same wall and `StateOf(i)`/`RevealStrengthOf(i)` with `StateAt(p)`/`BrightnessAt(p)`. Drop the `interferenceDepth = 0` setup lines. |
| `PlayMode/WaveReflectivityTests.cs` (2) | **REWRITE** | both reflect into the private `CastRay`, which is deleted. Re-express as: a 1.0 wall produces a mirror fan whose budget equals `WaveMath.ReflectedEndDistance(d, R, bk) - d`; a 0.0 wall produces none. Same two physical claims. |
| `PlayMode/RoomBuilderReflectivityTests.cs` (4) | **KEEP** | reads `WallEdgeReflectivity` / `ReflectivityAt`, both survive. Re-run to confirm. |
| `PlayMode/EchoAudioReflectivityTests.cs` (2) | **KEEP, audit** | if either constructs an `AudioLowPassFilter` expectation, rewrite that assertion to the baked-variant index. |
| `PlayMode/SmokeTests.cs` (1), `ScreenshotCapture.cs` (2) | **KEEP UNCHANGED** | |

### `RevealGatingTests.cs`, test by test

| Test | Decision | How |
|---|---|---|
| `FromCornerC_WallEF_AndFG_StayDark` (:108) | **REWRITE** | contract survives verbatim. `SamplesOnSegment(E,F)` -> `ProbePointsOn(E,F, step: 0.25f)`; `_surfaceMemory.StateOf(i)` -> `_surfaceMemory.StateAt(p)`; keep the `RevealedCount > 0` vacuity guard as `RevealedSegmentCount > 0`. |
| `FromWallCD_NearD_WallEF_AndFG_StayDark` (:130) | **REWRITE** | identical transformation. |
| `Occlusion_IsNotExemptedByASharedCollider` (:152) | **REWRITE, keep the name** | the shared-`EdgeCollider2D` hazard disappears (segments carry identity now), but the behavioural claim "mid-EF stays dark when DE occludes it" is exactly what the new path must honour. Keep as the regression guard that the segment-id-based occlusion did not reintroduce a self-exemption. |
| `FromWallCD_NearD_WallEF_IsOnlyHalfRevealed` (:163) | **REWRITE** | the partial-shadow claim is the single best test of the new sweep. Replace the `Physics2D.Raycast` **assumption** at :204-207 with `Visibility.IsVisible(poly, p)` — note it was only ever an `Assume.That`, never an assert on physics call counts, so nothing here hard-breaks. |
| `ScheduledReveals_AreAllDirectEchoes` (:217) | **REWRITE** | `_pending`/`Bounces` are gone, and under the new design a bounced path can never enter the reveal queue by construction. Re-express as: reflect into `_revealChunks`, assert every entry's `SegmentId` appears in the press's **direct** `VisibleInterval` list and in none of the mirror fans' interval lists. Same contract, new mechanism. |
| `BouncedOnlyTouches_NeverReveal` (:241) | **REWRITE** | `WaveSystem.SampleHit` is gone. Re-express as: from `(-2.8,-2.8)`, compute the mirror fans; assert at least one mirror fan covers a segment stretch that the direct visibility polygon does **not** cover (vacuity guard), and that `StateAt` on a point in that stretch is `Forgotten` after a full drain. This is the plan's "отражённый луч не подсвечивает" decision made executable. |
| `DestructiveNode_SuppressesAReveal_ThatWouldOtherwiseFire` (:270) | **DELETE** | interference is removed by the plan; the behaviour it guards ceases to exist. |

---

## 9. `TuningData.Default` vs `TuningAsset` vs `Tuning.asset` — one source

**Chosen source: the shipped `Assets/Settings/Tuning.asset`.** It is what the runtime
actually loads (`TuningAsset.ToCore()` is the only runtime path), so picking it makes the
reconciliation behaviour-neutral. `TuningAsset`'s C# field initialisers and
`TuningData.Default` are both moved to match it, and a new test pins them together.

Verified first-hand, three-way, at HEAD:

| Field | `TuningData.Default` | `TuningAsset` initialiser | `Tuning.asset` (ships) | Action |
|---|---|---|---|---|
| `waveSpeed` | 2 | 2 | **5** | both C# sites -> **5**. `TuningDataTests:12` changes. |
| `lifeSeconds` | 1 | 1 | **1.5** | both C# sites -> **1.5**. `TuningDataTests:21` changes. |
| `rayCount` | 1500 | 480 | 480 | **field deleted** (no ray fan). |
| `maxDrawnBounces` | 2 | 1 (clamped to [0,1]) | 1 | **field deleted** (exactly one reflection by construction). |
| `bisectSteps` | 8 | 6 | 6 | **field deleted**. |
| `maxExtraRays` | 3000 | 2000 | **3000** | **field deleted**. |
| `sampleSpacing` | 0.25 | 0.25 | 0.25 | **field deleted** (no samples); replaced by `revealChunkMeters = 0.5`. |
| `maxSegment` | 1.5 | 1.5 | 1.5 | **field deleted** (only fed `WaveFront.BuildRuns`). |
| `interference*` (6 fields) | agree | agree | agree | **all six deleted**. |
| `audioVoiceCap` | 24 | 24 | 24 | -> **16** everywhere (Stage 4). |
| everything else | agree | agree | agree | unchanged. |

**Fields whose value changes:** `waveSpeed` and `lifeSeconds` change in the two C#
sites only — the shipped asset is already 5 / 1.5, so **runtime behaviour does not
change**; only `EditMode/FullVoiceCycleTests` and `EditMode/TuningDataTests`, the only
two readers of `TuningData.Default`, see a different number.
**The one change that is observable in the game: `audioVoiceCap` 24 -> 16** (fewer
simultaneous echo voices; the quietest is evicted, as today). Call it out in the report.

Enforcement: NEW `Assets/Tests/PlayMode/TuningDefaultsAgreementTests.cs`
`TuningAsset_FieldInitialisers_MatchTuningDataDefault` — field-by-field over every
name present in both types. It must live in PlayMode, not EditMode: the EditMode test
asmdef references only `EchoLocation.Core`, not `EchoLocation.Game` (verified in
`Assets/Tests/EditMode/EchoLocation.Tests.EditMode.asmdef`), which is the same reason
`SurfaceSampleSetTests` already sits in PlayMode.
A second test `ShippedTuningAsset_MatchesTheFieldInitialisers_ForEveryCoreField` loads
`Assets/Settings/Tuning.asset` via `AssetDatabase` — **EditMode-only API**, so instead
assert it from `Assets/Editor/ReleaseTool.Verify()`, which already returns a problem
list and already gates the build. Add the check there.

---

## 10. Risks, each with the check that closes it

| Risk | Check that closes it |
|---|---|
| **`BlendOp Max` unsupported on the target** | **Closed by inspection.** `ProjectSettings/ProjectSettings.asset:182` `AndroidMinSdkVersion: 26` (Android 8.0) — GLES 3.0 is guaranteed from API 18, and `glBlendEquation(GL_MAX)` is core in GLES 3.0 (it was extension-only in GLES 2.0). `m_BuildTargetGraphicsAPIs: []` (:346) means Auto, which on Unity 6 / Android is Vulkan then GLES3; `openGLRequireES31/31AEP/32` are all 0, so no higher floor is imposed and no GLES 2.0 path exists. The plan's fallback (four presses in one material, max taken in the shader) is **not needed**. Re-verify on the first device build by eye: overlapping stripes must not read brighter than a single one. |
| **Built-in RP + `Sprites/Default` cannot do what Stages 2-3 need** | `Sprites/Default` reads only POSITION/COLOR/UV0 and blends `SrcAlpha OneMinusSrcAlpha`, so it is replaced, not extended — that is why both stages ship their own `.shader`. Built-in RP itself imposes no limit here: `BlendOp Max`, `clip()`, 4 UV channels and `Shader.SetGlobalFloat` are all plain ShaderLab/CG. Check: `GameplayTests.WaveRendererAndSurfaceMemory_HaveAnAssetBackedMaterial` (:57) extended to assert the new materials' `shader != null` and `shader.isSupported`. |
| **Release-build shader stripping returns null on device** | D8 + `managedStrippingLevel: Android: 4` and `stripEngineCode: 1` make this real. Check: every new `.mat` is committed, referenced from a `SceneBuilder` wiring call, and assigned to a serialized `material` field; the extended test above runs in PlayMode on the real scenes. Belt and braces: add both shaders to `ProjectSettings/GraphicsSettings.asset:29 m_AlwaysIncludedShaders`. |
| **Degenerate geometry (coincident/collinear/on-edge/in-corner)** | The 7 named EditMode tests in §4, written before any renderer work. |
| **Faceted pillar highlight** | 16-gon (`pillarSegmentCount`), and the shader's brightness is a function of `d` (continuous), not of facet index — `SixteenGonPillar_...` plus the visual gate. |
| **Fill rate on a weak GPU** | One wave at a time (`maxConcurrentWaves = 1`), ring band `clip()`ed to `_HalfWidthWorld`, stripe `clip()`ed at `a < 0.002`. Check: the `MeshRebuildCount` tests prove the CPU side; the GPU side has no device check available (see §11) — report the Editor's own frame time from `CIShotSet` as the proxy. |
| **The reach-cutoff semantics change (D5)** | `ReflectivityRevealTests` rewritten but keeping its three numeric expectations (1.0 full, 0.2 dim, 0.0 never). If the implementer follows the plan literally instead of D5, that file goes red — which is the detector. |
| **Changing `TuningData.Default`'s `waveSpeed`/`lifeSeconds` shifts a PlayMode test that relied on the old initialiser** | Several PlayMode suites do `ScriptableObject.CreateInstance<TuningAsset>()` and override only some fields (e.g. `SurfaceMemoryLoopTests` sets neither). Check: run the **full** PlayMode suite after the §9 change alone, as its own commit, before any other Stage-6 deletion. |
| **`RevealGatingTest.unity` drifts** | It is code-built (`SceneBuilder.BuildRevealGatingTestScene`). Every stage that adds a component must add it in **all three** builders (`BuildGameplayScene`, `BuildRevealGatingTestScene`, `BuildEchoEquationTestScene`) and re-run `CIBuildScenes`; otherwise `RevealGatingTests` loads a scene missing the new component and dies in `SetUp`. |
| **Feel changed** | The plan's own answer: blind playtest. Not automatable; raised in §11. |

---

## 11. What this plan does NOT cover, and why

1. **Stage 0 Android profiling — impossible here.** No device on this machine
   (`AndroidKeystoreName` exists but no adb target; this is a headless Linux box).
   **Replacement perf gate, all three automatable and all three in this plan:**
   (a) `VisibilityPerfTests.Compute_SegmentTestCount_GrowsSubQuadratically...` — a
   deterministic operation-count budget instead of a wall-clock one;
   (b) `..._MeshRebuildCount_DoesNotIncrease_OverThirtyIdleFrames_AfterAPress` for
   `SurfaceMemoryGpu` and `..._IsOnePerPress_NotOnePerFrame` for `WaveRendererGpu` —
   these *are* the plan's performance claim, stated as behaviour;
   (c) the implementer additionally **reports** (does not assert) a `Stopwatch` mean
   over 1000 `Visibility.Compute` calls on the `HotelCorridor` segment set.
   The real device measurement stays an open item for the user.
2. **Reference-screenshot comparison is a manual gate.** `CaptureTool.CIShotSet` into
   `Logs/shots` gives before/after PNGs; nothing in this repo does image diffing and
   adding an image-diff dependency is out of scope. **This is the stated TDD
   exception** for all shader/visual work: shaders are not unit-testable here, so each
   shader stage is covered by (i) mesh-level PlayMode tests on the data the shader
   consumes, (ii) `shader.isSupported` + asset-backed-material tests, and (iii) a human
   look at the two screenshot sets. Say so in the final report.
3. **Blind playtest on 3-5 people** (the plan's "изменилось ощущение игры" mitigation)
   — a human activity, not plannable.
4. **A ScriptableObject/prefab level format** (Stage 5's larger half). It is new
   product surface, not a simplification of the wave system, and nothing in Stages 1-4
   depends on it. `SurfaceAcoustics` — the part Stages 2 and 5 genuinely share — is
   planned; the level-asset format is left as a follow-up.
5. **Moving objects** — the plan itself defers the decision until such a level exists.
6. **`docs/CONTRACT.md` §2** still describes "~1500 rays" and "not drawn past 2
   bounces". It is the project's contract document and rewriting it is a user call;
   the plan adds only a dated `docs/DECISIONS.md` entry (this repo's convention) and
   flags the §2 drift.

---

## 12. Open questions for the user

- **Q1 (answer before Stage 2 ships).** D5 keeps the echo reach cutoff on `bounceKeep`
  alone, so a 20%-reflective hotel wall still reveals (dimly) from 2.81 m. Taking the
  plan's literal `k = bounceKeep × reflectivity` in the cutoff cuts that to 0.80 m and
  effectively makes the graded hotel walls invisible. The plan is implemented per D5
  by default; say the word if the literal reading was intended as a gameplay change.
- **Q2 (answer before Stage 6).** `audioVoiceCap` 24 -> 16 is an audible change the
  plan asks for. Confirm 16, or pick 12.
- **Q3 (non-blocking).** `docs/CONTRACT.md` §2 and §6 will be factually stale after
  Stage 6. Rewrite them, or leave the contract as the historical record of v1 with a
  `DECISIONS.md` entry pointing forward?

---

## 13. Validation commands (what the validator runs, verbatim)

```sh
cd /home/gor/Desktop/games/unity/EchoLocation
U=/home/gor/Unity/Hub/Editor/6000.6.4f1/Editor

# 1. regenerate the three code-built scenes (required after any SceneBuilder change)
$U/Unity -batchmode -nographics -projectPath . \
  -executeMethod EchoLocation.EditorTools.SceneBuilder.CIBuildScenes -logFile /tmp/scenes.log
grep -nE "error CS|Exception" /tmp/scenes.log   # must be empty

# 2. EditMode  (NO -nographics)
$U/Unity -batchmode -projectPath . -runTests -testPlatform EditMode \
  -testResults /tmp/edit.xml -logFile /tmp/edit.log

# 3. PlayMode  (NO -nographics - ScreenshotCapture.cs segfaults under it)
$U/Unity -batchmode -projectPath . -runTests -testPlatform PlayMode \
  -testResults /tmp/play.xml -logFile /tmp/play.log

# 4. results - exit code alone is not proof
grep -c 'result="Failed"' /tmp/edit.xml /tmp/play.xml      # both must print 0
grep -nE "error CS[0-9]+" /tmp/edit.log /tmp/play.log      # must be empty
grep -nE "^\s*(Assets/Core/.*UnityEngine)" -r Assets/Core/ # Core engine-free gate: must be empty

# 5. reference frames for the visual gate (stages 2 and 3 only)
$U/Unity -batchmode -projectPath . \
  -executeMethod EchoLocation.EditorTools.CaptureTool.CIShotSet -logFile /tmp/shots.log
ls -l Logs/shots
```

Per-step targeted runs during the TDD loop: add
`-testFilter "EchoLocation.Tests.VisibilityTests"` (or the relevant class) to the
EditMode command. Run the broad suite once per stage, at that stage's validation.

**Green bar per stage:** EditMode and PlayMode both 0 failures, 0 `error CS`,
0 console errors, and the counts never drop below the stage's own expected total
(start 181 EditMode / 58 PlayMode; each stage's rewrite table above states the delta).
