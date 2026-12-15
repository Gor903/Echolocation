# Console form answers

> Template. Every answer here must follow from what the build actually
> does. An answer copied from another game is a false declaration, and
> Data safety is the form that gets apps removed.

If what the build does stops being true — an ad network appears,
analytics go in, a leaderboard is added — these answers change and Data
safety has to be resubmitted.

## Basis

Verified against the artifact, not from memory. See
`docs/publishing/release-build.md` for the commands and their output.

| Fact | How it was established |
| --- | --- |
| No network code, no `INTERNET`/`ACCESS_NETWORK_STATE` permission | `Assets/Plugins/Android/AndroidManifest.xml` strips both via `tools:node="remove"`; `bundletool dump manifest` on the signed AAB, `grep -c "permission.INTERNET"` → 0, same for `ACCESS_NETWORK_STATE` → 0 |
| No analytics, crash reporting, ads, or IAP SDK | `Packages/manifest.json` reviewed directly — only Input System, uGUI, test-framework and engine modules (audio/physics2d/ui/etc.) are dependencies; no third-party SDK package present |
| No identifier of any kind generated or stored | `grep -rn "PlayerPrefs\|SystemInfo.deviceUniqueIdentifier\|Analytics\|Firebase\|AdMob\|Unity.Ads"` across `Assets/Core`, `Assets/Game`, `Assets/Editor` → no matches |
| No save data, no persisted state | Explicit non-goal in `docs/CONTRACT.md` §7; every run re-randomises the room's objects from a fresh seed, nothing is written to disk between sessions |
| No purchases | No billing package in `Packages/manifest.json`; `docs/DECISIONS.md` #3 fixes monetisation as free, no ads, no IAP |

The save file holds exactly: nothing — there is no save file. No identifier of any kind is generated or stored, confirmed by the `grep` row above rather than asserted from memory.

## Store listing

- **Category:** Games → Puzzle (closest fit — no built-in "Exploration" or "Simulation" category matches a sound-first listening game better)
- **Tags:** audio, exploration, relaxing, accessibility
- **Contains ads:** **No** — no ad SDK is present in `Packages/manifest.json`
- **In-app purchases:** **No** — no billing package present
- **Free or paid:** **Free** — `docs/DECISIONS.md` #3; free → paid is not reversible

## App access

**All functionality is available without restriction from a clean install — no login, no account, no locked content, no credentials needed.** A reviewer presses Start and reaches gameplay immediately.

> State what a reviewer reaches from a clean install, whether anything
> starts locked and how it unlocks, and whether credentials must be
> supplied. Cosmetic unlocks that cost nothing are still "available
> without special access".

## Ads

**This app does not contain ads.** No ad SDK is compiled in, and the custom manifest leaves no network path for one to call out over.

When ads are added, the following all change together: this answer, the
ads declaration, the advertising-ID declaration, the Data safety form,
the `INTERNET` permission, and the privacy policy.

## Data safety

- **Does the app collect user data?** **No**
- **Does it share data with third parties?** **No**
- **Encryption in transit:** Not applicable — the app makes no network requests
- **Deletion on request:** Not applicable — nothing is collected or stored to delete

Data that never leaves the device and goes away with the app is not
"collection" in this form's terms. The keys involved are listed under
Basis above.

Expected result: a Data safety section reading "No data collected" and
"No data shared".

## Content rating questionnaire

Questionnaire email: the support address (see Developer contacts).
Category: **Game**.

| Question | Answer |
| --- | --- |
| Violence, blood, fear | None — no combat, no characters at risk; the dark setting is a game mechanic (echolocation), not a horror theme |
| Sexual content, nudity | None |
| Profanity | None — the only text is five UI strings (title, Start, Resume, Quit, the headphones notice) |
| Drugs, alcohol, tobacco | None |
| Gambling and simulated gambling | None |
| Real-money purchases | None — free, no IAP |
| Data sharing, location | None — no network access, no location access |
| User interaction, user-generated content | None — single-player, no chat, no UGC, no multiplayer |

Expected result: **Everyone (PEGI 3 / equivalent)**. The
rating is not applied until the questionnaire is submitted.

## Target audience and content

- **Age groups:** 13–15, 16–17, 18+ (house default, see `ACCOUNT.md`) — 13 and under deliberately excluded
- **Appeals to children by design:** No

Stark black-and-white abstract palette, no characters, no mascots, no reward loops or collection mechanics aimed at children — the whole design is built around spatial/audio reasoning, not child-oriented engagement. Selecting any under-13 age group would trigger the Families policy and a stricter SDK/ads regime that this build does not need.

> Draw the reason from the actual art and copy — palette, characters,
> reward loops, language. Selecting any group under 13 brings the
> Families policy, a stricter ads and SDK regime, and a separate content
> review.

## Declarations

| Declaration | Answer |
| --- | --- |
| Contains ads | No |
| Advertising ID | **Not used** — `com.google.android.gms.permission.AD_ID` is not in the manifest (`bundletool dump manifest \| grep -c AD_ID` → 0) |
| Restricted permissions | None requested. The only manifest entry beyond the stripped Unity defaults is `com.gor903.echolocation.DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION`, an Android-Gradle-generated self-permission for a runtime broadcast receiver — not a sensitive/restricted permission. See the Phase 11 dump in `release-build.md` |
| Background location | No |
| Health, finance, government, news | No |
| Data safety resubmission needed | No, unless scope changes (ads, analytics, network features added later) |

For restricted permissions, point at the Phase 11 permission dump rather
than asserting it from memory.

## Privacy policy

- **URL:** `https://echolocation-privacy.gor-beglaryan-rw.workers.dev/` — goes
  in both **Store listing → Privacy policy** and **App content → Privacy
  policy**. **Not deployed yet** — see `docs/publishing/privacy/DEPLOY.md`;
  deploying needs your own `npx wrangler login`, which cannot be done by an
  agent
- **Source:** `docs/publishing/privacy/index.html` plus `style.css`,
  self-contained, no scripts and no external resources, so any static
  host will serve it
- **Host:** Cloudflare Workers, project `echolocation-privacy` (same
  Cloudflare account as the other two games — `ACCOUNT.md`, slug
  `gor-beglaryan-rw`)

The page must stay reachable after publication. A 404 on the privacy
policy is grounds for removal, not merely rejection — so a host that
hands out a URL without an account does not qualify.

## Developer contacts

- **Support email:** `gor.beglaryan.rw@gmail.com` (same address used across
  the catalogue for Console login, public support, and IARC — `ACCOUNT.md`
  flags this as worth splitting eventually, but splitting it is a
  cross-game decision, not scoped to this game alone)

It is publicly visible on the listing, must match the contact in the
privacy policy, and is best kept distinct from the Console account
address.
