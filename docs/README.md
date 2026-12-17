# Echolocation — documentation

> Template. This is the index and the only document that links to the
> others. If a document is not reachable from here, it is lost.

Everything this project documents lives under this folder, apart from
`findings.txt` at the root (Gor's playtest rules, which tests cite).

Generated files and archives do **not** go in the repo. Builds, store
art, screenshots, the design PDF/GIFs and the refactor history live in
`~/Desktop/games/game-artifacts/EchoLocation/` (code: `Assets/Game/ArtifactPaths.cs`,
override with the `ECHOLOCATION_ARTIFACTS` env var):
`Build/`, `store-art/`, `shots/`, `playtest-findings/`, `design/`,
`refactor-history/`.

| Where | What |
| --- | --- |
| `CONTRACT.md` | what those documents actually say, made buildable |
| `DECISIONS.md` | the five irreversible choices, and the research behind them |
| `ECHO-AUDIO.md` | how echo audio is triggered, mixed, and spatialized |
| `ECHO-WAVE-LIFECYCLE.md` | the wave/echo rules (partly describes the old ray fan, see REFACTOR-STATE) |
| `LEVELS.md` | **world files**: how levels are written, and the shipped levels |
| `REFACTOR-STATE.md` | **start here for the code**: the visibility-polygon refactor and what changed |
| `publishing/` | the submission pack: store text, privacy site, build notes |
| `publishing/README.md` | **start here for "can we ship yet"** |

## Where the project stands

The game is played as a series of levels read from JSON world files
(`LEVELS.md`): find the exit, with stars for using few waves. The last one
is the hotel corridor (6 rooms, per-wall echo decay). Echoes use a visibility-polygon wave and GPU-drawn reveal; see
`REFACTOR-STATE.md` for the code and its test counts. The human then approved all
five irreversible decisions (`DECISIONS.md`) without changing the design
based on MVP feedback yet, and release work proceeded directly: a real
signed AAB exists (`com.gor903.echolocation`, version 1.0/1), verified
against the artifact, with debug symbols, optimisation and a submission
pack filled in. What remains is entirely human-only: a real device
test, the signing-key off-machine backup, deploying the privacy policy
(`npx wrangler login`), and the closed-testing tester recruitment —
see `publishing/README.md` for the exact list.

## Running things

| Command | What it does |
| --- | --- |
| `python3 docs/publishing/check-listing.py` | measures the submission pack against store limits |
| see `publishing/release-build.md` | apply settings, preflight, build, verify |

## Conventions

- Design input is read-only. Interpretation goes in `CONTRACT.md`, so
  the two can be compared when a rule is later disputed.
- Store text exists in exactly one place, `publishing/store-listing.md`,
  inside fenced blocks. Everything else quotes it or diffs against it.
- Numbers about the artifact are read from the artifact. A figure from a
  build log is a guess and does not belong in any of these files.
