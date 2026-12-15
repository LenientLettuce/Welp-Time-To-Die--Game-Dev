# Welp Time To Die | M4 demo

## Opening pitch

In this turn-based tactics game, two players can see the future and still get each other hurt. Pick a class, predict the enemy’s move, then decide whether to commit. Both orders resolve together, so a perfect attack can catch your teammate in the blast.

## Progress evidence

Use the repository history to find a before-and-after comparison for the check-in. Match the dates to the actual milestones before presenting.

| Commit | Feature to show |
| --- | --- |
| `f4fad18` | Boss Mage and turret rigs |
| `f32c7f8` | Multiplayer and guided tutorial |
| `0d95a76` | Rogue and additional move choices |
| `772acb8` | Final dungeon encounters |
| `225700e` | Bloom, vignette and combat effects |

## Three-minute walkthrough

1. **Start at the title screen.** Open Credits, show the scrollable asset notices, then return. Show the Controls page. Choose Two Players with a Barbarian and a Wizard.
2. **Start the tutorial.** Point out enemy intent, HP and the action wheel. Lock the first order, then change the second player’s aim. Show how the forecast changes before committing. Explain why friendly fire makes positioning matter.
3. **Pause during movement.** Press Esc. Show that the action stops and resumes at the same frame. Open the advanced controls to distinguish single-frame inspection from a full game pause.
4. **Play Level 1.** Show how the golem pair splits pressure and ranged attacks. Demonstrate the laser windup, impact effects and a character animation. Explain the exit condition. For a short demo, use Level Select to jump to the dungeon.
5. **Enter the dungeon.** A frontal hit to an exposed turret visor knocks it loose. Its trajectory depends on the strike. A fighter in its path can trigger an early explosion. Show the gate and Boss Mage encounter if time permits.

## Technical questions

- **Why trust the preview?** RectanglePlan records commands, copies the combat state and simulates frames. Playback consumes those frames.
- **What drives the AI?** RectangleCombat.Enemies evaluates distance, readiness, attack timing and terrain. An enemy normally targets the nearer visible player. Taunt can redirect that choice. In the dungeon, clearing the guards unlocks the gate and crossing it wakes the boss.
- **What uses Unity physics?** VisorPhysics advances a dynamic Rigidbody2D in a separate 2D physics scene against kinematic actor colliders. Terrain contact uses the same terrain query as combat. The main fighter movement is custom simulation.
- **Where is the design pattern?** The HUD and scene navigator use the Observer pattern through button callbacks and arena events. The navigator owns pause and scene changes. The arena owns combat state.
- **How are visuals made?** Animated bone rigs drive fighter poses. The CombatGhost shader renders forecasts. Show a glowing spell against the dark dungeon edges. The [combat profile](Assets/Settings/Combat%20Post%20Processing.asset) enables bloom. The [dungeon profile](Assets/Settings/Final%20Dungeon%20Post%20Processing.asset) adds a vignette. Procedural particles and impact cues show timing and contact.

## Code to open during questions

- [Turn planning](Assets/Scripts/Arena/Simulation/RectanglePlan.cs) and [combat playback](Assets/Scripts/Arena/Encounter/RectangleArena.cs)
- [Enemy decisions](Assets/Scripts/Arena/Simulation/RectangleCombat.Enemies.cs) and [boss encounter](Assets/Scripts/Arena/Simulation/RectangleCombat.Dungeon.cs)
- [Rigidbody simulation](Assets/Scripts/Arena/Simulation/VisorPhysics.cs) and [Play Mode checks](Assets/Tests/Arena/PlayMode/ArenaFlowTests.cs)
- [Menu events and pause handling](Assets/Scripts/LevelFlow/SceneNavigator.Menus.cs)

## Before submitting

- Replace TBD entries in Credits and Assets/Resources/AssetNotices.txt with the team names, source links, authors and applicable license terms. Check redistribution rights for all imported art.
- Bring actual M2 and M3.5 evidence for the progress comparison. Rehearse the live demo and keep a backup recording.
- Submit individual peer evaluations. Check the separate M4 document for bonus requirements.
