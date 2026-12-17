# Store listing

> Template. The fenced blocks below are the **only** copy of this text.
> `check-listing.py` finds them by the `### Heading` immediately above a
> fence, so keep that shape — rename a heading and the check silently
> stops measuring that field.

Draft for the console. Every text block is copied verbatim into the
console — they stay inside fenced blocks so they can be diffed
programmatically rather than retyped.

Character counts in this document are **measured**, not estimated.
Re-run `python3 docs/publishing/check-listing.py` after any edit.

## Platform limits

| Field | Limit | Required |
| --- | --- | --- |
| App name | 30 characters | yes |
| Short description | 80 characters | yes |
| Full description | 4000 characters | yes |
| Release notes | 500 characters per language | yes |
| App icon | 512×512 PNG, no real transparency | yes |
| Feature graphic | 1024×500 PNG or JPEG | yes |
| Phone screenshots | 2–8, side 320–3840 px, ratio at most 2:1 | yes |
| Video | YouTube link | no |

Read the current limits off the console if anything here is refused —
they move.

## Files

In `~/Desktop/games/game-artifacts/EchoLocation/` (outside the repo).

- `store-art/store-icon-512.png` — 512×512
- `store-art/feature-graphic-1024x500.png` — 1024×500
- `store-art/screenshots/` — 6 frames, 960×540 each

## Default locale — en-US

### App name

```
Echolocation
```

### Short description

```
Voice a wave, hear the room, watch what you learned fade from memory.
```

> One line: what the player does, plus the one thing that sets it apart.

### Full description

```
Echolocation is a sound-first exploration game played mostly in the dark.

Stand in a room you cannot see. Press the voice button. A wave of sound spreads out, bends around corners, and folds back from every wall and object it touches. The instant an echo returns to you, that surface lights up — then slowly fades from memory, the way it would if you were really listening instead of looking.

HOW IT PLAYS
Move with a thumbstick, WASD or a gamepad. Press to voice. Watch the wave ripple outward in real time, weakening with distance and with every bounce. Each room drops its furniture — boxes, tables, a round pillar, a chair, a shelf — in a different spot every time you play, so no two rounds sound the same.

WHAT STAYS DARK
Nothing is shown to you that your own echo hasn't earned. A wall hidden behind an object stays dark until its echo finds a way around it. What you remember fades the way real memory does, so standing still and listening again is part of the game, not a chore.

HEADPHONES RECOMMENDED
Echo direction and distance are rendered around your head, not just left and right. The picture tells you what came back; the sound tells you where it came from.

This is an early build, made to answer one question: does listening to a room feel good? There are no goals, levels or collectibles yet — just a room, a voice, and whatever comes back.

PRIVACY
No personal data is collected, no ads, no in-app purchases, no account, and no network access. Full privacy policy linked from the store page.
```

> Shape that has worked twice: what the game is in plain words; how it
> plays in two or three sentences of verbs, not adjectives; what it does
> *not* do — no account, no network, no ads — if true; then a CAPS
> heading per feature with a short paragraph each; then a closing
> paragraph on privacy and permissions that matches the privacy policy in
> substance. If those two disagree, one of them is a false declaration.
>
> Keep any genre keyword to **at most one** mention. Repeating a
> well-known game's name through a listing is what triggers impersonation
> takedowns, and `KEYWORD_CAPS` in `check-listing.py` counts it.

## Release notes — en-US, 1.0 (1)

The console presents this field already wrapped in `<en-US>` tags. Paste
the text between them and leave the tags alone; they are how the console
assigns notes to a language, not part of what players read.

Rewrite this block for each release — it describes one release, not the
app.

### Release notes

```
First internal testing build. One hand-varied room, randomly furnished, with move and voice controls. No goals or levels yet — this build exists to find out whether listening to a room feels good. Headphones recommended.
```

No version number in the text. The console shows it beside the notes
already, and a number repeated by hand is a number that goes stale.

## Screenshots

Uploaded in this order:

| File | What is on the frame |
| --- | --- |
| `store_0_start_screen.png` | Start screen — title and the headphones-required notice |
| `gameplay_1_start.png` | The room in total darkness before the first voice |
| `gameplay_2_wave_0.15s.png` | The wave 0.15s after voicing — the expanding ring |
| `gameplay_3_wave_0.6s.png` | 0.6s later — the front folding back off the near wall |
| `gameplay_4_notch_arc_1.2s.png` | 1.2s later — the wave bending as an arc around the room's inner corner |
| `gameplay_5_memory_fade_5s.png` | 5s after voicing — revealed surfaces fading back to black |

Captured by code through the editor seams in `CaptureTool.cs`, not
played by hand. Each frame uses the same forced seed and the debug seams
(`ForceSeed`, `ForcePlayerAt`, `ForceVoice`, `AdvanceClock`) so every
position shown is one the rules can actually produce. Regenerate the
whole set headlessly with
`-executeMethod EchoLocation.EditorTools.CaptureTool.CIShotSet`.

Seeds and timings are defined at the top of `CaptureTool.CIShotSet` —
edit there, not in the images.

**What the set does not show:** the pause overlay, and any single still
frame cannot show the binaural audio or the live fade animation — both
are gameplay-only, described instead in the full description. Store
screenshots of menus sell nothing.

Editor captures have no status bar, no cutout and no gesture bar. That
does not violate store rules, and it is not a substitute for the device
run in Phase 13.

## Additional locales

> Delete this section when shipping one locale. Otherwise repeat the
> four `###` blocks per locale, same headings, same fences. The icon and
> feature graphic are shared across locales; screenshots are per-locale
> when the interface carries text.

## Countries and languages

Default listing language **en-US**. The interface picks its language
from the system locale at startup and falls back to English for
anything not shipped (there is only English in v1), so releasing to all
countries is safe — a player on any locale gets a working interface
rather than missing text.

Android does not localise the launcher label. It reads
**Echolocation** in every locale, which is intended, not a bug.
