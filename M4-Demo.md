# Welp Time To Die | M4 demo

## Opening pitch

In this turn-based tactics game, two players can see the future and still get each other hurt. Pick a class, predict the enemy’s move, then decide whether to commit. Both orders resolve together, so a perfect attack can catch your teammate in the blast.

## Three-minute walkthrough

1. **Start at the title screen.** Open Credits, show the scrollable asset notices, then return. Toggle the synthesized soundtrack under Audio. Choose Two Players with a Barbarian and a Wizard.
2. **Start the tutorial.** Point out enemy intent, HP and the action wheel. Lock the first order, then change the second player’s aim. Show how the forecast changes before committing. Explain why friendly fire makes positioning matter.
3. **Pause during movement.** Press Esc. Show that the action stops and resumes at the same frame. Open the advanced controls to distinguish single-frame inspection from a full game pause.
4. **Play Level 1.** Show how the golem pair splits pressure and ranged attacks. Demonstrate the laser windup, impact effects and a character animation. Defeat the golems and move a surviving hero to the exit.
5. **Enter the dungeon.** A frontal hit to an exposed turret visor knocks it loose. Its trajectory depends on the strike. A fighter in its path can trigger an early explosion. Show the gate and Boss Mage encounter if time permits.

## Technical questions

- **Why trust the preview?** RectanglePlan records commands, copies the combat state and simulates frames. Playback consumes those frames. Audio reacts only to committed frames.
- **What drives the AI?** RectangleCombat.Enemies evaluates distance, readiness, attack timing and terrain. Dungeon enemies also react to visibility, gate progression and the boss waking up.
- **What uses Unity physics?** VisorPhysics advances a dynamic Rigidbody2D in a separate 2D physics scene against kinematic actor colliders. Terrain contact uses the same terrain query as combat. The main fighter movement is custom simulation.
- **Where is the design pattern?** The HUD and scene navigator use the Observer pattern through button callbacks and arena events. The navigator owns pause and scene changes. The arena owns combat state.
- **How are visuals made?** Animated bone rigs drive fighter poses. The CombatGhost shader renders forecasts. Procedural particles, beam flashes and impact cues show timing and contact.

## Before submitting

- Replace TBD entries in Credits and Assets/Resources/AssetNotices.txt with the team names, source links, authors and applicable license terms. Check redistribution rights for all imported art.
- Bring actual M2 and M3.5 evidence for the progress comparison. Rehearse the live demo and keep a backup recording.
- Submit individual peer evaluations. Check the separate M4 document for bonus requirements.
