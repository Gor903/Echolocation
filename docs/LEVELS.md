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

  // Win point: a square on the floor. Dark until a wave reaches it with a
  // clear line, then it glows warm white and chimes. Walking onto it
  // finishes the level. "exit": [x, y] also works (size 0.8).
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
  "doors": [{ "at": [1, 0], "size": [0.16, 1.84], "key": "pink" }],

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
outline itself (see `06-the-key.json`) rather than as wall objects, so there
are no cracks for the wave to slip through. The level tests check that every
door is needed: the exit can't be reached or seen from the spawn with all
doors shut.

How it works in the game: door edges are the last segments; an open door's
edges are parked far outside the room (`RoomSegments.ParkedAt`), so segment
ids never change (`RoomBuilder.SetDoorOpen`).

## Shipped levels

| File | What it teaches |
| --- | --- |
| `01-first-echo` | one wave shows the exit in a plain room |
| `02-around-the-corner` | walls hide things; move and send another wave |
| `03-furniture` | objects have their own colours; exit in a nook behind an inner wall |
| `04-red-walls` | a silent red wall in a U-shaped corridor |
| `05-hotel` | the old hotel corridor, exit in the far top room |
| `06-the-key` | find the key, open the pink door |
| `07-pressure-plate` | a plate opens the door for good |
| `08-hurry` | a timed plate: 6 s to reach the door |
| `09-deadly-red` | red now kills; weave between red blocks |
| `10-red-key` | key guarded by red blocks, red wall past the door |
