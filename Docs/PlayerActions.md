# Terrain-aware arena combat

Main uses the arena's 24 Hz copied-state combat model, displayed at 12 frames per
second. Primary moves, cooldowns, knockback, counters, frontal blocking, launching,
and automatic enemy decisions retain the arena's rules. One golem starts near
the blue rectangle player. Victory or defeat stops combat until Reset.

| Move | Startup | Duration | Recharge |
| --- | --- | --- | --- |
| Move | Immediate | 8f | None |
| Punch | 4f | 9f | 12f |
| Uppercut | 6f | 15f | 15f |
| Kick | 7f | 16f | 16f |
| Dash kick | 8f | 21f | 24f |
| Block | Immediate | 8f | 4f |
| Wait | Immediate | 0f | None |
| Dash | Immediate | 6f | 12f |
| Jump | Immediate | 12f | 16f |

Select a move and click left/right in the world to choose facing. Watch preview
rehearses the next player decision interval without committing it. Go plays the
same cached snapshots; copies protect the plan from later mutations. Unavailable
moves stay selected and explain the cooldown/ground requirement. Next frame
advances one action frame, or one idle combat frame when selection is unavailable.
Wait advances one combat tick without adding recovery or recharge.
Pause preserves the current action and bone pose. R/Reset restores the encounter
and the seed's original unbroken terrain. Enter commits outside text entry.

Dash, Jump, and Dash Kick show a movement dial at the top left. Drag around the
dial to aim and outward to increase launch speed. The inner ring at 30% marks
the previous launch speed. Each move starts at 60% power and remembers its aim
and power until Reset. Clicking the world changes aim while keeping power.
Jump can launch in midair once its cooldown clears. Dash Kick still strikes
forward after the rush. Terrain, gravity, and fighters shape the resulting path,
which the preview traces before commitment. Ground movement can step up one
block. Bodies stop at terrain, tunnel ceilings, each other, and map boundaries.
Solid rock blocks melee. Vertically clear airborne bodies can pass.

The arena code is in `Assets/Scripts/Arena` and uses the
`WelpTimeToDie.RectanglePrototype` assembly.

| Folder | Responsibility | Start here |
| --- | --- | --- |
| `Encounter` | Input, action selection, playback and preview lifecycle | `RectangleArena` connects the scene to `ArenaActionSelection` and `ArenaPreview`. |
| `Simulation` | Combat frames, move rules, enemy decisions and copied terrain state | `RectangleCombat.Step` shows the order of operations. The other `RectangleCombat.*.cs` files hold rules by responsibility. |
| `Presentation` | HUD controls, actor drawing, attack effects and ghost rendering | `ArenaHud` builds the controls. `RectangleStage` draws live snapshots. |
| `Animation` | Character poses and spring rigs | `PlayerPhysicsAnimator.Poses.cs` contains the player's move poses. `GolemPhysicsAnimator` owns the golem rig. |

To trace a move, start at `RectangleArena.Select`. The action selection builds
a `RectanglePlan` by running the simulation on a copy of the live encounter.
The preview draws that plan, and Go applies copies of those same frames to the
live encounter. Terrain generation and camera input live in
`Assets/Scripts/Gameplay`.

The Golem in Main has 10 HP and a 2.7-unit-tall collision body. It moves at
150% of its previous speed and advances during melee windups. Windup duration
is multiplied by 1.2 and attack damage by 1.5, rounded down to whole frames
and HP. The golem's imported Animator is disabled, and the scaled physics rig
is aligned to the logical feet.
MainCharacter, Mimic, and Stick_Figure art remains under `Assets/Sprites`.

`RectangleArena.Presentation.cs` updates the live HUD. The arena binds the seed
and recenter controls and gives `MapCameraInput` the HUD hit test.

`Assets/Tests/Arena/EditMode` covers original combat rules, stepped terrain,
tall walls, fast knockback, tunnel ceilings, solid-rock occlusion, pit-preview
isolation, and seeded rehearsal/commit agreement. The Play Mode arena test
checks that preview and frame stepping use the same plan in Main.
`AgentScripts/VerifyMergedMain.cs`
exercises real UI submission, bone freeze/restoration, Go agreement, frame stepping,
seed controls, golem alignment, and camera controls in the live Editor.
