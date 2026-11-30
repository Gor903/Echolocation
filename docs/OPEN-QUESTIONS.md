# Open questions — Echolocation

> Template, filled continuously during stage 1. The gate is: **nothing
> here stopped the build.** Every row is a question that was met, not
> answered, and worked around — so the run kept going and the human
> answers it with the game in their hands.
>
> A question that belonged in `DECISIONS.md` has no place here. The
> difference: if it was reversible and could be settled by a
> measurement, it was decided and measured. If it changes what the game
> *is*, it is here.

## How to read this

Each row says what was assumed meanwhile, so playing the MVP is enough
to answer it. Nothing here needs the design documents reopened.

The last column is the honest part: what it costs to change the
assumption later. A cheap row can be answered casually. An expensive one
is worth looking at on purpose while the game is in hand.

## Open

| # | Question | What the input said | Assumed meanwhile | Cost to change later |
| --- | --- | --- | --- | --- |
| 1 | Orientation: locked landscape, or free rotation? | Not stated; controls table implies two-handed touch | Landscape, locked | Moderate — rebuilds the UI layout and every screenshot angle, but no gameplay code depends on it |
| 2 | Should voicing have a mute/volume toggle in-game? | Not stated | None in v1; system volume only | Cheap — one UI button and a `PlayerPrefs` flag |
| 3 | Is native Unity spatial audio directional enough, or is Steam Audio's HRTF needed? | Design doc specifies Steam Audio explicitly | Built-in `AudioSource` spatialisation for v1 (see CONTRACT.md §5) | Moderate — isolated to `EchoAudio.cs`, no other script references the audio backend |

## Answered

> Moved here with the answer and the date, never deleted. A question
> that was asked once will be asked again by whoever reads the code in
> six months, and the answer is worth more than the tidiness.

| # | Question | Answer | When |
| --- | --- | --- | --- |

## Deliberately left out of the MVP

> Not questions — decisions already made about scope. Listed so that
> "this is missing" and "this is not built yet" are never confused while
> the human is playing.

- Steam Audio (full HRTF binaural rendering, material/occlusion model) — see question 3
- Material-specific echo tone differences beyond a per-object pitch/clip variant
- Light controller / phone vibration on echo return (marked optional in the design doc)
- Voice variation (short click vs. long call with different reach)
- Multiple rooms, goals, story, save/progress, settings screen
- Custom AndroidManifest.xml stripping INTERNET/ACCESS_NETWORK_STATE (ship-game phase 7, stage 3 scope) - the MVP APK ships with Unity's default manifest and will show the network permission; harmless for a sideloaded test build, must be fixed before any real submission
