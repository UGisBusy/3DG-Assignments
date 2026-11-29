# Mini-exercise 4.D.1 – Environment effects on character

Walk a primitive character around a park with four special places. Each one changes how it moves:

| Place | Effect |
| --- | --- |
| **Speed Boost** lane | walking speed x2.5 (3.5 → 8.75 m/s), the character leans into a run, light streaks trail behind it, the camera widens its view |
| **Mud Pit** | walking speed x0.35 (→ 1.2 m/s), the character sinks 0.22 m and lifts its knees high, mud sprays from its feet |
| **Jump Pad** | launches the character 6 m into the air and 5 m/s forward, onto the mesa next to it |
| **Ice Rink** | grip 12 %, so it speeds up and stops slowly and slides; arms go out for balance |

Each place is surrounded by a loop of rocks and trees, and more are scattered around the park.

Entering a place plays a particle burst and a sound. Landing from a jump or fall puffs dust and plays a thud.

## Setup

1. Open the project. `Mini3_EnvironmentEffects.unity` opens automatically (editor script `Editor/OpenMini3SceneOnLoad.cs`). If it does not, open it from this folder. Press **Play**.
2. Controls:

| Key | Action |
| --- | --- |
| W A S D / arrows | move (relative to the camera) |
| Q / E, or right mouse drag | turn the camera |
| Scroll wheel | zoom |
| R | back to the start |

The panel in the top-left shows the zone under the character and its effect, the speed (with a bar in the zone's colour) and whether the character is on the ground or in the air.
Select a zone in the Hierarchy to see its footprint (and the launch direction of the jump pad) in the Scene view.

## Components

| Component | What it does | On |
| --- | --- | --- |
| `EffectZone` | A trigger area. Holds the effect values (speed multiplier, grip, sink depth, launch height / speed) that `PlayerController` reads. Plays its particle burst and sound when the character enters (the jump pad: on take-off). Pulses its emissive lights; with `pulseOffset` the phase depends on the distance along the zone's forward axis, so the boost lane's chevrons show a wave running down the lane. | each `Zone_*` |
| `PlayerController` | WASD movement with a `CharacterController`, relative to the camera. Collects the zones it is in from `OnTriggerEnter` / `OnTriggerExit`. Every frame it blends toward the zone's values and accelerates toward the wanted velocity (see below). Gravity, the jump pad launch, landing detection, respawn. | Character |
| `CharacterAnimator` | Code-driven poses: walk → run, mud, ice balance, rising / falling in the air, landing squash. Each pose has a weight that moves toward its target at a limited rate, so every change is smooth. | Character |
| `PlayerEffects` | Particle systems on the character: speed trail (boost), foot spray (mud / ice, colour from the zone), landing dust. Trail and spray use *rate over distance*, so they emit more the faster it moves. | Character |
| `FollowCamera` | Third-person orbit camera with smoothing. Field of view widens from 55° to 70° with the speed multiplier. | Main Camera |
| `StatusHud` | The top-left panel. | HUD |
| `ZoneLabel` | Floating name above a zone that turns to face the camera. | each zone's Label |
| `EnvironmentBuilder` | On Play, places rocks and trees in loops. (1) Around every zone: rocks and trees in turn, 3 m apart along its outline, 1.2 m outside its edge. The speed lane is left open at both ends; the jump pad gets low rocks only (a tree could block the jump) with its back left open as the way in. (2) 30 rocks and 25 trees at random spots that do not overlap anything already placed, stay 2 m from every zone and the mesa, and 6 m from the start. | Environment |
| `Mini3SceneBuilder` (editor) | Builds this scene and its materials. Menu **3DG > Mini-3 > Rebuild Scene**. It replaces the scene, so hand edits are lost. | – |

## How the effects work

### Speed changes are drastic but smooth

`PlayerController.Update`, each frame:

1. `SpeedMultiplier` and `Grip` move toward the zone's values with `x += (target − x) · (1 − e^(−dt / 0.2 s))`. Leaving the zone blends back to 1.
2. Wanted velocity = key direction · `walkSpeed` · `SpeedMultiplier`.
3. The velocity moves toward it by at most `acceleration · Grip · dt` (14 m/s² with full grip).

So entering the boost lane takes the character from 3.5 to 8.75 m/s in about 0.4 s, and mud brings it down to 1.2 m/s just as fast. On ice the grip is 0.12, so the acceleration is only 1.7 m/s²: the character needs about 3 s to reach full speed and keeps sliding after the keys are released.
After the move, the velocity is cut to what the `CharacterController` really moved, so obstacles stop the slide.

### Jump pad

From `v² = 2gh`, the take-off speed for an apex `h` above the pad is `v = √(2 g h)` = √(2 · 20 · 6) ≈ 15.5 m/s, and the horizontal velocity is set to the pad's forward axis · 5 m/s. The flight takes about 1.4 s, so the character lands about 7 m ahead, on the mesa (2.5 m high). In the air the keys only steer (25 % of the ground acceleration) and the take-off speed is kept.
The pad's trigger is only 0.6 m high, so the character leaves it right after take-off, and a 0.3 s lock stops a double launch.

### Animation

All in `CharacterAnimator.LateUpdate`. Angles are about the hip / shoulder's local x-axis (negative = forward):
- **Walk → run:** the cycle phase advances by `speed / strideLength · 2π · dt`, so the feet do not slide. `run = InverseLerp(3.5, 8, speed)` grows the stride (1.2 → 2.6 m), the leg swing (35° → 60°), the arm swing (30° → 75°) and the forward lean (0° → 14°).
- **Mud:** the body is lowered by `Sink` (the legs go into the mud) and the leg swinging forward gets up to 25° extra lift.
- **Ice:** when the grip drops below 0.6, the arms open sideways (about the local z-axis) up to 75°. With no keys pressed on ice the step cycle fades out, so it glides.
- **Air:** blended in at 8 per second. Legs tucked (−55° / −20°), arms up while rising, spread while falling.
- **Landing:** the body squashes by up to 25 % of its height and springs back over 0.35 s, `sin(π t)`.

## Character hierarchy

Same body as mini-2. Moving parts are empty pivots (scale 1) and the shapes hang under them. The shapes have no colliders; the `CharacterController` is the only collider.

```
Character                 CharacterController, PlayerController, CharacterAnimator, PlayerEffects, AudioSource
├── Body                  pivot: leans, bobs, sinks, squashes
│   ├── Torso / Head / Visor
│   ├── LeftHip / RightHip             pivot at y 0.6, swings about local x
│   │   └── Leg
│   └── LeftShoulder / RightShoulder   pivot at y 1.38, swings about local x and z
│       └── Arm
├── SpeedTrail            particles
├── FootSpray             particles
└── LandingDust           particles
```

## Requirement mapping

- **Control a character to move in an environment:** `PlayerController` (WASD, camera-relative).
- **Walking speed changes drastically at some locations:** Speed Boost x2.5, Mud Pit x0.35, Ice Rink (grip 12 %, slides).
- **At least three places:** four (Speed Boost, Mud Pit, Jump Pad, Ice Rink).
- **One place makes the character jump into the air:** Jump Pad, 6 m up onto the mesa.
- **Objects around the locations:** `EnvironmentBuilder` puts a loop of rocks and trees along the outline of every zone (about 20 along the lane, 12 around the mud pit, 5 rocks around the jump pad, 14 around the ice rink).
- **Smooth animation:** every speed / pose change is blended (see above); the character never teleports except with R.
- **At least 50 objects, placed in loops:** about 105 (see the Console on Play: `[Mini3] EnvironmentBuilder placed N objects in loops`).

## New vs reused

- **New for this exercise:** `EffectZone`, `PlayerController`, `CharacterAnimator` (walk cycle from mini-2, everything else new), `PlayerEffects`, `FollowCamera`, `StatusHud`, `ZoneLabel`, `Mini3SceneBuilder`, the four zones with their particle systems and lights, the mesa, all materials in `Materials/`, and the landing sound (`Audio/land_thud.wav`, from `Tools/generate_mini3_sfx.py`).
- **Reused from mini-2:** the character's shape and materials (kept at `Assets/Mini2_AStarPathfinding/Materials/`), the walk-cycle idea in `CharacterAnimator`, `EnvironmentBuilder` (changed: loops of rocks and trees along each zone's outline, keep-out boxes around the zones and the mesa instead of the grid check, no walls), `OpenMini3SceneOnLoad` (changed: on a fresh project it waits until Unity has finished importing, so the scene also opens the very first time).
- **Reused from mini-1:** Rock and Tree prefabs with their materials (kept at `Assets/Mini1_HierarchicalCrane/`).
- **Reused from assignment 1:** three sound effects in `Assets/Resources/Audio/SFX/` (`platform_enter_01`, `platform_exit_01`, `throw_01`), played at different pitches for each zone.
