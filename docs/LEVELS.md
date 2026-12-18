# Levels: world files

Every level is one JSON file in `Assets/Resources/Levels/`. The order they are
played in is `Assets/Resources/Levels/levels.json`. To add a level, write a new
file there and add its name (without `.json`) to that list. Nothing else
changes: no scene edits, no code.

The reader is `Core/JsonLite.cs` + `Core/LevelData.cs` (`LevelParser`). It
accepts `//` and `/* */` comments and trailing commas, and its errors name the
file, line and field. `Tests/EditMode/LevelFileTests.cs` checks every shipped
file: it parses, it is listed in `levels.json`, everything is inside the room,
and the player (radius 0.3 m) can walk from the spawn onto the exit
(`Core/LevelCheck.cs`).

## Format (version 1)

Units are metres. +x is right, +y is up. A wave travels 7.5 m
(`waveSpeed` 5 x `lifeSeconds` 1.5 in `Tuning.asset`), so a wall further than
that from where the player sends a wave never lights.

```jsonc
{
  "format": 1,                 // optional; files newer than the game are refused
  "name": "Around the corner", // shown at the start and on the level button
  "hint": "Move, then listen again",  // optional, shown under the name

  // Room outline, one corner per entry, in order around the room
  // (either direction). Each entry also sets the wall from that corner
  // to the next one:
  //   [x, y]            echoing wall (cyan), reflectivity 1
  //   [x, y, 0.4]       echoing wall with reflectivity 0.4 (dimmer, quieter)
  //   [x, y, "silent"]  silent wall: red, never echoes, shows only when a
  //                     wave is sent within ~1.2 m of it
  "room": [[-4, -1.5], [3, -1.5], [3, 5], [0.5, 5], [0.5, 1.5], [-4, 1.5]],

  "spawn": [-3, 0],

  // Win point: a warm square on the floor. Dark until a wave reaches it
  // with a clear line AND its echo gets back to the player (in sight,
  // within the wave's reach); then it lights, chimes, holds and fades
  // like a wall. Its light beats like a heart (Core.HeartBeat); only the
  // light pulses, not the size. From the start it gives a soft twinkle
  // every 2.5 s (louder when near, panned, muffled behind walls), and
  // with each twinkle a small warm light shows beside the player on the
  // exit's side for a moment (dimmer when the exit is behind walls).
  // Walking onto it finishes the level. "exit": [x, y] also works (size 0.8).
  "exit": { "at": [1.75, 4], "size": 0.8 },

  // Optional. Solid things inside the room.
  "objects": [
    // kind: wall, box, table, pillar, chair, shelf. Each kind has its own
    // colour, echo pitch and reflectivity; "wall" lights cyan like the room.
    // "at" is the centre; "size" [width, height] is optional except for walls.
    { "kind": "table", "at": [-1.5, 1.5] },
    { "kind": "wall", "at": [3.0, 1.6], "size": [2.8, 0.2] },
    // "type": "silent" (red) or a reflectivity 0..1 overrides the kind's own.
    { "kind": "box", "at": [0, -1.5], "type": "silent" },
    // Any shape: list its corners instead of "at"/"size".
    { "kind": "wall", "points": [[1, 1], [2, 1], [1.5, 2]] }
  ],

  // Optional. Keys: walk over one to pick it up (pink diamond on the
  // floor, shown by a wave like the exit). Its "id" opens doors with the
  // same "key".
  "keys": [{ "id": "pink", "at": [-2.5, 2.3] }],

  // Optional. Pressure plates (teal squares). Stepping on one opens every
  // door with that "plate". "seconds": 0 or left out = stays open for
  // good; "seconds": 6 = shuts 6 s after you step off (never on you).
  "plates": [{ "id": "p1", "at": [-3.8, -2.2], "size": 0.8, "seconds": 0 }],

  // Optional. Doors: a pink block ("at" + "size", or "points") that stops
  // the player and the wave until it opens. Needs "key" or "plate".
  // Let it sink ~2 cm into the walls either side so no sound leaks past.
  // A key door opens when you walk up to it holding the key.
  // A clock door opens on its own: "every": 8, "open": 3, "offset": 4
  // = open from 4 s to 7 s, 12 s to 15 s, ... It ticks 3 times before
  // it opens and rings a bell as it opens. Never shuts on the player.
  // Each door needs exactly one of "key", "plate" or "every".
  "doors": [{ "at": [1, 0], "size": [0.16, 1.84], "key": "pink" }],

  // Optional. Sound sources: something that sounds on a beat (every
  // "every" seconds, min 2, default 3; the first one "offset" seconds in).
  // Each sound sends out a wave from where it is: it lights walls (as
  // seen by the player), the exit, keys and plates, and shows red walls
  // within ~1.2 m - for free, it doesn't count as a wave. The sound is
  // heard, and its small light flashes, when the wave reaches the player;
  // the light only if the player can see the source and it is in reach.
  // "sound": "drip" (default, blue), "bell" (gold), "tick" (white) or
  // "hum" (violet).
  "sources": [{ "at": [4.2, 2.4], "sound": "drip", "every": 3, "offset": 1 }],

  // Optional, default false. Danger: touching any red (silent) wall or
  // object kills, and the level starts over.
  "redKills": true,

  // Optional. Waves allowed for 3 stars and for 2 stars; more is 1 star.
  // Default { "three": 3, "two": 6 }.
  "stars": { "three": 2, "two": 4 }
}
```

Shapes: keep objects square or polygonal. Round objects only reveal as a
faceted outline, so don't use them (Gor, 17 Dec).

To wall off part of a room with a doorway, put the dividing wall in the room
outline itself (see `17-the-key.json`) rather than as wall objects, so there
are no cracks for the wave to slip through. The level tests check that every
door is needed: the exit can't be reached or seen from the spawn with all
doors shut.

How it works in the game: door edges are the last segments; an open door's
edges are parked far outside the room (`RoomSegments.ParkedAt`), so segment
ids never change (`RoomBuilder.SetDoorOpen`).

## Shipped levels

Forty levels in four packs of ten (Gor, 18 Dec). Each file's top comment
says what it teaches. `LevelFileTests.FortyLevels_InFourPacks` keeps the
packs honest (no red before 21, no sounds before 31, and so on).

| # | File | Name |
| --- | --- | --- |
| | **1-10: find the exit** (walls, furniture, soft walls; no red, no doors) | |
| 1 | `01-first-echo` | First echo |
| 2 | `02-long-hall` | Long hall |
| 3 | `03-around-the-corner` | Around the corner |
| 4 | `04-zigzag` | Zigzag |
| 5 | `05-furniture` | Furniture |
| 6 | `06-soft-walls` | Soft walls |
| 7 | `07-pillar-hall` | Pillar hall |
| 8 | `08-two-doorways` | Two doorways |
| 9 | `09-serpent` | Serpent |
| 10 | `10-four-rooms` | Four rooms |
| | **11-20: plates, keys and doors** | |
| 11 | `11-pressure-plate` | Pressure plate |
| 12 | `12-hidden-plate` | Hidden plate |
| 13 | `13-two-plates` | Two plates |
| 14 | `14-hurry` | Hurry |
| 15 | `15-pick-a-plate` | Pick a plate |
| 16 | `16-long-run` | Long run |
| 17 | `17-the-key` | The key |
| 18 | `18-plate-then-key` | Plate, then key |
| 19 | `19-quick-key` | Quick key |
| 20 | `20-locked-hotel` | Locked hotel |
| | **21-30: red walls** (deadly in all of them) | |
| 21 | `21-red-walls` | Red walls |
| 22 | `22-hotel` | The hotel |
| 23 | `23-deadly-red` | Deadly red |
| 24 | `24-slalom` | Slalom |
| 25 | `25-red-pillars` | Red pillars |
| 26 | `26-red-plate` | Red plate |
| 27 | `27-red-key` | Red key |
| 28 | `28-red-run` | Red run |
| 29 | `29-red-serpent` | Red serpent |
| 30 | `30-red-hotel` | Red hotel |
| | **31-40: sounds on a beat** (sound sources, clock doors) | |
| 31 | `31-dripping-tap` | Dripping tap |
| 32 | `32-follow-the-drips` | Follow the drips |
| 33 | `33-clock-door` | Clock door |
| 34 | `34-ticking-danger` | Ticking danger |
| 35 | `35-two-clocks` | Two clocks |
| 36 | `36-dark-hall` | Dark hall |
| 37 | `37-bell-and-plate` | Bell and plate |
| 38 | `38-red-rhythm` | Red rhythm |
| 39 | `39-orchestra` | Orchestra |
| 40 | `40-last-echo` | Last echo |

## Downloaded level packs (41 and on)

Levels after the shipped forty reach installed games without a store update
(Gor, 18 Dec). They live in `cloud/levels/` in this repo: `index.json` lists
the packs in order, and each level is a world file in the same format as
above. Because the repo is public, the game reads them straight from
`https://raw.githubusercontent.com/Gor903/Echolocation/main/cloud/levels/`
(`CloudLevels.DefaultBaseUrl`). Merging to main publishes them; no build is
needed. If the repo ever goes private, move the folder to another https host
(GitHub Pages works) and change that one address.

How a player gets them:

1. MORE LEVELS is always in the level select (top right), and replaces
   NEXT LEVEL on the last level's LEVEL COMPLETE panel (Gor, 18 Dec: no need
   to reach level 40 first).
2. Tapping it downloads every pack the phone doesn't have yet. From the
   level select it opens the page of the first new level; from the complete
   panel it plays it. New levels stay locked until the ones before are
   passed, as usual.
3. The files are kept on the phone (`persistentDataPath/cloud-levels`), so
   they play offline and keep their stars. Locking works as before.

The game checks every downloaded file (parse + `LevelCheck`) and skips the
whole pack if any is broken, so a bad upload can't break the game. Packs can
only use what the installed build knows; a pack whose `"format"` is newer
than the game's shows "Update the game". A pack already on a phone is fetched
again when its `"version"` goes up, so raise it after fixing a level or
adding levels at the end. Never reorder or remove levels in a published
pack: progress is by position. `CloudLevelFileTests` checks the folder on
every push (names carry their level number: `41-...`).

The level select shows forty levels a page, with `<` and `>` at the sides.
With no internet, MORE LEVELS opens a small box (ConnectionPrompt: turn on
Wi-Fi or mobile data, TRY AGAIN / OK), and the start menu shows CONNECTED or
NO CONNECTION in its top-left corner (ConnectionLabel).
