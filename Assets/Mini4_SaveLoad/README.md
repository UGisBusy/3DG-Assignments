# Mini-exercise 4.E.1 – Save & Load

Walk the character from the **ENTRANCE** room, across a room full of wandering creatures, to the **GOAL** room.
Touching a creature freezes the game. The state of the game (character and all creatures) can be saved to a file at any time and loaded back, and a loaded game always plays out exactly the same way.

## Setup

1. Open the project. `Mini4_SaveLoad.unity` opens automatically (editor script `Editor/OpenMini4SceneOnLoad.cs`). If it does not, open it from this folder. Press **Play**.
2. Controls:

| Key | Action |
| --- | --- |
| W A S D / arrows | move (W is up on the screen) |
| Esc | pause (time freezes): **Restart from entrance / Load / Save**. Esc again resumes |

When a creature touches the character, time freezes and the **CAUGHT!** menu offers **Restart from entrance / Load**. Reaching the goal room shows **GOAL!** with the same two buttons. Load is greyed out until a save exists.

The HUD in the top-left shows the game time, the number of creatures, the character's action and speed, and when the current save was made.

The save file is `mini4_save.json` in `Application.persistentDataPath`; on Windows that is `%USERPROFILE%\AppData\LocalLow\DefaultCompany\3DG-Assignments\mini4_save.json`. The full path is printed in the Console on each save.

## What is saved

```json
{
  "savedAt": "21:41:21",
  "step": 342,                                   // simulation steps since the start (x 0.02 s)
  "player":    { "position": {x,y,z}, "yaw": 90.0, "speed": 0.0, "action": "Idle" },
  "creatures": [
    { "position": {x,z}, "facing": {x,z}, "speed": 3.30,
      "action": "Walking", "actionTime": 0.26, "walkPhase": 1.31 },
    ... one entry per creature
  ]
}
```

- **Character:** position, orientation (yaw), walking speed, action (Idle / Walking).
- **Every creature:** position, orientation (unit direction it walks in), walking speed, action (Walking / Bouncing) and how far into the action it is, and its step-cycle phase (so the feet are in the same pose).

## Why a loaded game always plays out the same

- The creatures are moved by `CreatureSwarm.Tick`, a small simulation of its own in `FixedUpdate` with a fixed step of 0.02 s. It uses **no random numbers and no Unity physics** (PhysX keeps hidden contact data that a save would not contain), so the next state depends only on the current state.
- Creatures are processed in a fixed order (list index), so collisions are always resolved the same way.
- The save holds the **whole** simulation state, and JsonUtility writes each float with enough digits to read back the identical value. Loading puts every creature back bit-for-bit.
- Random numbers are only used by **Restart**, to place new creatures.
- Time is frozen with `Time.timeScale = 0`, which stops `FixedUpdate`, so nothing moves while a menu is open, and saving happens between two steps.
- The creatures do not react to the character, so whatever the player does after loading, the creatures repeat the same paths.

Drawing never changes the state: each creature is drawn between its last two simulation positions (interpolation, smooth at any frame rate) and turns smoothly toward a new heading, but only the saved values decide what happens next.

## Creature simulation

Each step (`CreatureSwarm.Tick`):

1. Every creature moves `facing * speed * dt`. If it passes a wall, it is put back on the wall and the matching component of `facing` is mirrored (x for the west / east walls, z for the north / south walls).
2. Every pair closer than two radii is pushed apart along the line between them, and a creature walking toward the other one mirrors its direction about that line: `facing = facing − 2 (facing · n) n`.
3. Everyone is clamped into the room again (a push could move a creature past a wall).

Any bounce sets the action to **Bouncing** for 0.25 s (the creature hops and squashes), then back to **Walking**.
The area a creature may be in is the main room shrunk by its radius; the doorways are not part of it, so creatures **never leave the room**.
The character is caught when its centre is closer than (creature radius + character radius) to any creature.

## Components

| Component | What it does | On |
| --- | --- | --- |
| `GameFlow` | State machine: Playing / Paused / Caught / ReachedGoal. Esc toggles pause; touching a creature or entering `goalArea` freezes time and opens a menu. Restart (puts the character on the `Room/Start` marker), Save and Load (called by the buttons). | GameFlow |
| `SaveFile` | The save data classes (`SaveData`, `PlayerState`, `CreatureState`) and writing / reading them as JSON. | – |
| `CreatureSwarm` | Spawns the creatures in a loop (seeded, non-overlapping, away from the entrance doorway), runs the simulation above inside its `room` rectangle (the floor inside the main room's walls), checks if the character is touched, captures / restores all creature states. | Creatures |
| `Creature` | One creature's state, and how it is drawn: interpolated position, smooth turning, swinging feet, waddle, hop and squash while bouncing. | each creature |
| `PlayerMover` | WASD movement with a `CharacterController` (walls block it), smooth speed up / slow down and turning. Captures / restores its state, tints red when caught. | Player |
| `PlayerAnimator` | Code-driven walk cycle (legs and arms swing with a sine). | Player |
| `MenuUI` | HUD text, short messages, and the three menus; forwards button clicks to `GameFlow`. | Canvas |

## Requirement mapping

- **Control a character in an environment with at least two creatures:** `PlayerMover`; 40 creatures.
- **Creatures move around in the environment:** they walk and bounce around the main room.
- **Save and load at any time:** Esc opens the pause menu with Save and Load at any moment; Load is also on the caught and goal menus.
- **State includes positions, walking speeds, orientations and actions of the character and all creatures:** see "What is saved".
- **Save to a save game file:** `mini4_save.json`.
- **After loading, the states are restored, including positions:** `PlayerMover.Restore`, `CreatureSwarm.Restore`; every creature is restored bit-for-bit and replays the same movement.
- **Loop producing at least 20 objects:** 40 creatures (`CreatureSwarm.Spawn`).

## New vs reused

- **New for this exercise:** `GameFlow`, `SaveFile`, `CreatureSwarm`, `Creature`, `PlayerMover`, `MenuUI`, the creature model and prefab, the level (room, floor tiles, walls), the menus and all materials in `Materials/`.
- **Reused from mini-2:** the character's shape and materials (kept at `Assets/Mini2_AStarPathfinding/Materials/`), `PlayerAnimator` (mini-2's `WalkAnimator`; changed: the cycle speed comes from `PlayerMover` so a load does not make the legs jerk).
- **Reused from mini-3:** `OpenMini4SceneOnLoad` (waits for the first import, so the scene also opens on a fresh project).
- **Reused from assignment 1:** three sound effects in `Assets/Resources/Audio/SFX/` (`error_01` when caught, `coin_01` at the goal, `platform_enter_01` on save / load).
