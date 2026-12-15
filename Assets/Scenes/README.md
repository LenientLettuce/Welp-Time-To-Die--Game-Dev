# Level flow

The game starts in `LevelSelect.unity` in builds and interactive Editor Play Mode.
Choose a level, then select Solo or Two Players and a class for each player.
Credits and Controls are available on the title screen and in the pause menu.

Press **Esc** or use **Pause** to freeze combat and camera input. Resume continues
the same turn. Restart begins a new run with the current party. The results screen
offers a rematch, progression after a win, or a return to Level Select after a loss
or the final boss. The advanced playback controls still allow single-frame review.

| Menu option | Scene | Gameplay |
| --- | --- | --- |
| Tutorial | `Tutorial.unity` | Guided controls and class tips against one golem |
| Level 1 | `Main.unity` | Existing procedural map and arena combat |
| Final Boss | `FinalBoss.unity` | Branching caves leading to the Boss Mage's room |

Build Profiles controls the startup scene and which scenes are included in the
build. The selector buttons store their destination scene paths in their On Click
events. `Assets/Scripts/LevelFlow/SceneNavigator.cs` loads those scenes
asynchronously and ignores repeat clicks while a transition is in progress.
Each level has an instance of `Assets/UI/LevelFlow/ReturnToLevelSelect.prefab`.

To use the shared player and HUD, add **Arena Level** to the same GameObject as
`ProceduralTerrainMap` and assign the level's `MapCameraController`. Enable
**Practice** for solo movement, or assign the encounter's opponent renderers,
rigs, and optional goblin prefabs. The shared player keeps the selected class
between scenes and spawns with fresh health and cooldowns on each level.

In **Final Boss**, jump across the first opening to take the upper passage
or drop through it into the lower cave. Both routes lead to the same boss
room and each has a short dead-end passage. Use **Step** to line up and
**Jump** to clear the spikes.

Keep the return prefab and a single EventSystem in each level. For a new
level, add its scene to Build Profiles and wire a button in `LevelSelect.unity`
to the scene path.

## Level 1 controls

Main combines procedural terrain, the arena combat moves and AI, the rectangle
player, and Abbas's rigged golem.

Choose Move, Punch, Uppercut, Kick, Dash kick, Block, or Wait. Click the world to
face left/right, Watch preview to rehearse, and Go to commit the same snapshots.
The preview returns to unchanged live combat, terrain, and bone state. Combat and
the golem's spring physics freeze immediately at the next player decision.

Expand **Map & advanced controls** for seeds, regeneration, camera recentering,
Dash, Jump, dash strength, Pause / Resume, and Next frame. Right-drag browses the
map; scroll zooms. Enter commits and R resets outside text entry.
Reset restores both fighters and the initial terrain state for the current seed.

See `Docs/PlayerActions.md` and `Docs/ProceduralMaps.md`. The retired scenes,
controllers, UI, and tests are preserved outside Assets in
`Archives/PreMerge-2026-11-05/OriginalScenesAndSystems.unitypackage`.
