# Irreversible decisions — Echolocation

Confirmed by Gor Beglaryan on 2026-11-30, via one batched approval over the
MVP build (not a per-item interview — see ship-game `SKILL.md`'s
four-touchpoint design).

| # | Decision | Value | Reversible? |
| --- | --- | --- | --- |
| 1 | App name | Echolocation | hard after publication, impossible after a rights complaint |
| 2 | Application id | `com.gor903.echolocation` | never, once uploaded |
| 3 | Monetisation | Free, no ads, no IAP | paid → free only |
| 4 | Signing key | alias `echolocation`, `CN=Gor Beglaryan, O=Gor903, C=AM` | no key, no updates, ever |
| 5 | Default store language | English (US), no other locales for v1 | never |

Two more are reversible on paper and expensive in practice, so they were
settled here as well:

| Decision | Value | Why it is settled early |
| --- | --- | --- |
| Minimum API | 26 (target 36) | house default across the catalogue — Unity 6000.6's enum starts at 26, adaptive icons are native from there; Play requires target 36 of new submissions since 31 Aug 2026 |
| Orientation | Landscape, locked | matches the MVP's two-handed touch layout; already built this way |

## Name collision research

Store search via WebSearch against Google Play, Apple App Store, and Steam
for "Echolocation" as a game title, plus a general web search for
"Echolocation" in a trademark/commercial-software context. **This is store
search, not a trademark registry search** — no USPTO/WIPO/national registry
was queried, and none is available to an agent. The difference matters: a
takedown risk from an unregistered but prior same-genre use would not show
up in a registry search either way.

### Rejected candidates

None — no alternative name was adopted. The risk below was presented and
accepted, not avoided.

### Selected

"Echolocation" kept as-is, with the collision risk explicitly accepted by
the human rather than worked around:

- An exact-name, same-genre app ("Echolocation Game2D",
  `com.ISUCC.EcholocationGame`) existed on Google Play and was removed
  8 Mar 2024 — gone, but a prior same-name/same-genre listing is a real
  signal, not a cleared one; the original developer could resubmit, and
  Play's duplicate-content/impersonation checks are not guaranteed to treat
  a delisted app as irrelevant.
- No bare "Echolocation" title currently live on Steam or the App Store,
  but the word is heavily reused as a qualifier by live same-genre
  competitors (Stifled – *Echolocation Horror Mystery*, Muffled Warfare –
  *Echolocation Shooter*, ECHOLOCAUTION), meaning it reads as a generic
  genre descriptor in this space rather than a distinctive mark — weak
  trademark footing in both directions, but also a crowded keyword.
- No registered trademark surfaced for "Echolocation" itself in an informal
  web search (not a registry search, see above).

Alternatives researched and offered, not taken: "Echo Fade" (names the
fade/memory mechanic directly), "Afterglow: An Echolocation Game" (keeps the
keyword as a subtitle, pattern-matches every live competitor's naming).

### Listing keyword warning

"Echolocation" is a generic genre descriptor, reused across this field —
set `KEYWORD_CAPS` in `publishing/check-listing.py` so the store listing
doesn't repeat it enough times to itself read as keyword-stuffing, which is
a separate takedown trigger from the name-collision risk above.

## Publication

Published to the **Internal testing** track on Google Play Console on
2026-11-30 (release "1 (1.0)", application id `com.gor903.echolocation`,
version code 1). Tester list: the existing `InternalTesting` email list
(shared across the account's games), containing exactly
`gor.beglaryan.rw@gmail.com` and no one else — confirmed before selecting
it. Native debug symbols (`Echolocation-1.0-1-1.0-v1-IL2CPP.symbols.zip`)
attached to the release. One non-blocking warning noted by Console: no
ProGuard/R8 deobfuscation file — not applicable, this project does not use
Java-side obfuscation. Privacy policy deployed and live at
`https://echolocation-privacy.gor-beglaryan-rw.workers.dev/` before
publishing.

Two items the account's own process reserves for a human and which remain
open: the signing key has not yet been copied to a second, off-machine
disk; no real-device install/play session has happened yet (`adb devices`
has been empty throughout this project).

## 19 Dec 2026 — Paid early access, then free with one ad

Gor: the game ships 40 levels; MORE LEVELS shows the packs to come. A new
pack of 40 costs $0.99 (one-time store product) for its first 7 days, then
one rewarded ad unlocks it for good. The list is `cloud/levels/packs.json`
(release day, product id, early-access days); "now" is the Date header of
its download, not the phone's clock. Purchases go through Unity IAP 5
(Google Play, App Store); ads through AdMob 11.7 + UMP consent, copied from
2048 (IDs from `ECHOLOCATION_ADMOB_*` secrets at build time, Google's test
IDs otherwise; a release build without live Android IDs fails its
preflight). Packs are served by GitHub Pages (`pages.yml`) with
raw.githubusercontent.com as the fallback. Builds from before this read
`index.json`, which stays as it was. The store listing, privacy policy and
Data safety answers still say "no ads, no purchases" and must change before
a build with this ships.

## Corrections

- 2026-11-30: the first release build omitted `EditorUserBuildSettings.androidCreateSymbols`, so no symbols archive was produced for Play Console's native-crash deobfuscation. Added `AndroidCreateSymbols.Public` to `ReleaseTool.ApplyRelease()` plus a `VerifyRelease()` preflight check, rebuilt. `Build/Echolocation-1.0-1-1.0-v1-IL2CPP.symbols.zip` now exists alongside the AAB; cert owner and permission list re-verified unchanged after the rebuild.
- 2026-11-30: `SafeAreaFitter.cs` existed but was never attached to a Canvas in either scene, so safe-area rendering (a CHECKLIST.md item) was not actually in effect despite the component existing. Fixed in `SceneBuilder.cs`: a stretched `SafeArea` container is now created under each scene's Canvas and every interactive UI element is parented under it instead of the Canvas directly. Rebuilt scenes, reran both test suites (69 edit-mode / 14 play-mode green) and the release AAB.
- 2026-11-30: re-running the PlayMode suite with `-nographics` (copied by habit from the build commands) made it crash consistently inside the `ScreenshotCapture` tests — a pre-existing, documented constraint in that file's own comments: those tests need a real display and must run without `-nographics`, exactly as `ENVIRONMENT.md`'s own PlayMode command shows. Not a code regression; re-ran correctly and got 14/14 green. Added an explicit warning to `publishing/release-build.md` so this isn't rediscovered the hard way next time.
- 2026-12-14: consolidated every wall/object reveal visual onto a single style (glowing edge + outward gradient, `SurfaceMemory.AddRunAsStrip`) per direct request — removed `EchoFlash` (a second, newly-added flash-dot style) and `CornerMarkers`/`CornerMarkerMath` (a third, bracket-tick style) entirely, along with `RoomBuilder`'s dead always-invisible per-object `SpriteRenderer`. Added closed-loop metadata to `SurfaceSampleSet` (`BeginLoop`/`EndLoop`) so a fully revealed wall polygon or pillar circle renders as one seamless ring instead of leaving a one-sample seam at its own start vertex — `SurfaceMemory` now renders per loop instead of over one flat array with a distance heuristic. `Gameplay.unity` now spawns objects by default (`RoomBuilder.spawnObjects` override removed, matching CONTRACT.md §2 — measured 8 objects in the shipping room, within the 5–8 range); `RevealGatingTests.cs` was re-pointed at a new dedicated walls-only `RevealGatingTest.unity` scene (built by `SceneBuilder.BuildRevealGatingTestScene`, listed enabled in `EditorBuildSettings.scenes` because this Unity version's Build Profiles system refuses to `SceneManager.LoadScene` by name otherwise, even in the Editor) so its hand-verified `RevealedCount`/occlusion numbers stay valid against a known-fixed room. One test (`DestructiveNode_SuppressesAReveal_ThatWouldOtherwiseFire`) moved from `GameplayTests.cs` to `RevealGatingTests.cs` for the same reason — an object now permanently occludes the one destructive-interference sample it watches, making its before/after comparison vacuous in the now-populated Gameplay room. `EchoScheduler`'s per-edge echo-audio pass was extended from walls-only to also walk each spawned object's edges (a pillar contributes one candidate at its silhouette point nearest the voice origin) via a new `RoomBuilder.ObjectEchoSources` list, so objects are no longer visible-but-silent. 156 EditMode / 38 PlayMode (GameplayTests + RevealGatingTests + the two new loop-metadata suites) green; zero console errors.
- 2026-12-14: review of the above caught that the new per-edge wall/object echo-audio path (`AddPolygonEchoCandidates`/`AddCircleEchoCandidate`) hardcoded `interferenceGain: 1f`, decoupling audio from the same destructive/constructive interference that already modulates the visual reveal (`SurfaceMemory`'s own comment: gain is "what makes the constructive/destructive fringes visible, not just audible"; unit-tested by `EchoAudioMathTests.Volume_ScalesWithInterferenceGain`). Fixed by adding `PendingWallEcho.InterferenceGain`, derived per candidate via a new `EchoScheduler.NearestInterferenceGain` - the edge/circle closest-point isn't an exact sample index, so it looks up the gain of the nearest sample this wave actually touched (`WaveSystem.SampleHit[] hits`, the same samples `SurfaceMemory` reveals) instead of inventing an independent source. `bounces: 0` was confirmed correct as-is, not part of the bug: the per-sample visual path only ever schedules `Bounces == 0` entries (`RevealGate.IsDirectEcho` gate), so the per-edge audio candidate - always a direct geometric closest-point - represents the same case. New test `VoicePress_WallEchoAudio_CarriesNonTrivialInterferenceGain` (red against the hardcoded value, green after) plus full re-run: 156 EditMode / 39 PlayMode green, zero console errors.
- 2026-12-18: one scene only (Gor: "keep only one scene for every change"). `Start.unity` and `RevealGatingTest.unity` deleted; `Gameplay.unity` renamed `Game.unity` (same GUID) and is the only scene in the build list. The start menu is built at runtime by `GameBootstrap` (`StartScreen.Build`) when `GameBootstrap.OpenMenu` is set (true on app launch); on the menu the room, player, waves, audio and clock objects are switched off. START, Retry, Next and Quit to menu all reload `Game`. The walls-only heptagon the reveal tests need is a test-only mode of the same scene (`TestScenes.LoadWallsOnlyRoom` sets `GameBootstrap.WallsOnlyTestRoom`). New work must not add scenes.
