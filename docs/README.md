# Echolocation — documentation

> Template. This is the index and the only document that links to the
> others. If a document is not reachable from here, it is lost.

Everything this project documents lives under this folder. Nothing
documentary sits at the game root.

| Where | What |
| --- | --- |
| `design/` | the input documents, exactly as supplied — never edited |
| `CONTRACT.md` | what those documents actually say, made buildable |
| `DECISIONS.md` | the five irreversible choices, and the research behind them |
| `ECHO-AUDIO.md` | how echo audio is triggered, mixed, and spatialized |
| `ECHO-WAVE-LIFECYCLE.md` | the wave/echo rules (partly describes the old ray fan, see REFACTOR-STATE) |
| `REFACTOR-STATE.md` | **start here for the code**: the visibility-polygon refactor and what changed |
| `refactor-plan-detailed.md`, `refactor-compare/` | history: the refactor plan and its before/after frames |
| `publishing/` | the submission pack: store text, art, privacy site, build notes |
| `publishing/README.md` | **start here for "can we ship yet"** |

## Where the project stands

The game plays in a hotel-corridor layout (6 rooms, per-wall echo decay)
with a visibility-polygon wave and GPU-drawn reveal; see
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
