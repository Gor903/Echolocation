# {{GAME}} — documentation

> Template. This is the index and the only document that links to the
> others. If a document is not reachable from here, it is lost.

Everything this project documents lives under this folder. Nothing
documentary sits at the game root.

| Where | What |
| --- | --- |
| `design/` | the input documents, exactly as supplied — never edited |
| `CONTRACT.md` | what those documents actually say, made buildable |
| `DECISIONS.md` | the five irreversible choices, and the research behind them |
| `publishing/` | the submission pack: store text, art, privacy site, build notes |
| `publishing/README.md` | **start here for "can we ship yet"** |

## Where the project stands

{{STATUS}}

> One paragraph, kept true. What is built, what is verified, and what is
> waiting on a human. The long answer lives in `publishing/README.md`;
> this is the sentence someone reads first.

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
