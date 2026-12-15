using UnityEngine;
using UnityEngine.EventSystems;
using WelpTimeToDie.Levels;

namespace WelpTimeToDie.RectanglePrototype
{
    public sealed partial class RectangleArena
    {
        private TerrainFeatureState renderedTerrain;
        private string displayedSeed;

        private string EnemyIntent(RectangleFighter enemy)
        {
            var enemyMove = RectangleCombat.Spec(enemy, enemy.Move);
            int untilStrike = enemyMove.Startup - enemy.Elapsed;
            return !enemy.IsAlive ? "Defeated" : enemy.Charmed ? $"Charmed · {enemy.CharmedUntil - world.Frame}f"
                : enemy.TauntedUntil > world.Frame && enemy.TauntedBy >= 0 && world.Fighters[enemy.TauntedBy].IsAlive
                    ? $"Taunted by {world.Fighters[enemy.TauntedBy].Name} · {enemy.TauntedUntil - world.Frame}f"
                : enemy.Stun > 0 ? $"Stunned · {enemy.Stun}f"
                : enemy.Move == CombatMove.None ? "Ready"
                : untilStrike > 0 ? $"{enemyMove.Name} · hits in {untilStrike}f"
                : enemyMove.Damage > 0 && enemy.Elapsed >= enemyMove.Startup + enemyMove.Active ? $"Recovering · {enemy.Remaining}f"
                : $"{enemyMove.Name} · {enemy.Remaining}f left";
        }


        private string SpellHint()
        {
            bool charmed = false;
            bool immuneBossInSight = false;
            for (int i = 1; i < world.Fighters.Count; i++)
            {
                var target = world.Fighters[i];
                if (target.IsPlayer || !target.IsAlive) continue;
                if (target.Charmed) charmed = true;
                if (action.Move == CombatMove.Charm && target.IsBossMage && world.CanTargetSpell(world.ActiveIndex, i))
                    immuneBossInSight = true;
                if (world.CanTargetSpell(world.ActiveIndex, i, action.Move))
                    return action.Move == CombatMove.Charm ? "Click a reticle to charm that enemy"
                        : $"{action.AssignedMissiles}/3 missiles · click to add · right-click to remove";
            }
            if (immuneBossInSight) return "The Boss Mage is immune to Charm.";
            return charmed ? "Charmed allies cannot be targeted. Choose another move."
                : "No enemy in sight. Move for a clear shot.";
        }

        private string Objective()
        {
            if (world.Finished || world.IsPractice) return string.Empty;
            if (tutorial) return "Defeat the training golem.";
            if (world.IsFinal)
            {
                if (world.GateLocked) return "Defeat the turrets and goblins to open the gate.";
                if (!world.BossAwake) return "Cross the open gate to recover health.";
                return world.Fighters.Exists(f => f.IsGolem && f.IsAlive)
                    ? "Defeat the Boss Mage and summoned golems." : "Defeat the Boss Mage.";
            }
            if (world.ExitLocked)
            {
                if (world.GoblinsPending && !world.Fighters.Exists(f => f.IsGolem && f.IsAlive))
                    return "Find the goblins in the tunnel or at the exit.";
                return "Exit locked. Defeat all golems and goblins.";
            }
            return "Reach the blue exit on the right.";
        }

        private void Render()
        {
            hud.ShowFighters(world, EnemyIntent, lockedOrder?.FighterIndex ?? -1, playing);
            RenderResult();
            bool choosing = Choosing;
            hud.ShortcutHint.text = playing ? "" : world.ActiveIndex == 0 ? "A / D Aim     S Confirm" : "J / L Aim     K Confirm";
            RenderMoveButtons(choosing);
            string command = playing && paused ? "Resume >" : !world.Player.IsReady && !world.Finished ? "Continue >"
                : WaitingForPartner ? "Lock move >" : lockedOrder.HasValue ? "Execute both >" : "Execute move >";
            ArenaHud.Label(hud.Go, world.Player.Name + "  " + command);
            hud.Go.interactable = playing ? paused : plan != null;
            ArenaHud.Label(hud.Pause, paused ? "Resume playback" : "Pause playback");
            hud.Pause.interactable = playing;
            hud.Feedback.text = playing ? (paused ? "Playback paused" : "Resolving move")
                : !world.Finished && world.Player.Stun > 0 ? $"{world.Player.Name} stunned for {world.Player.Stun}f. Press Continue."
                : choosing && world.Player.Cooldowns[(int)action.Move] > 0
                    ? $"{world.Player.Name} needs {world.Player.Cooldowns[(int)action.Move]}f to recharge. Choose another move."
                : plan != null && plan.PartnerDamage > 0 ? plan.Summary
                : choosing && action.TargetsEnemies && world.CanStart(world.ActiveIndex, action.Move)
                    ? SpellHint()
                : choosing && action.Move == CombatMove.MiniShield && plan == null ? "Aim at an open spot to place Mini Shield."
                : choosing && action.Move == CombatMove.Hide && plan == null && !world.Player.IsHidden
                    ? "Move out of enemy sight cones to Hide."
                : choosing && plan == null ? "Choose an available move" : lockedOrder is { } first
                    ? $"{world.Fighters[first.FighterIndex].Name} locked in {RectangleCombat.Spec(world.Fighters[first.FighterIndex], first.Move).Name}."
                    : world.Player.IsHidden ? "Hidden" : Objective();
            if (world.GateRecoveryUntil > world.Frame)
                hud.Feedback.text = "The arena entrance restored some health.";
            else if (world.GateNoticeUntil > world.Frame && world.GateLocked)
                hud.Feedback.text = RectangleCombat.GateMessage;
            else if (world.IsFinal && world.Fighters[world.BossIndex] is { Move: CombatMove.Summon } mage)
            {
                int remaining = RectangleCombat.Spec(mage, mage.Move).Startup - mage.Elapsed;
                if (remaining > 0) hud.Feedback.text = $"Hit the mage to stop the summon!  {remaining}f";
            }
            hud.AimLeft.interactable = hud.AimRight.interactable = choosing && !action.TargetsEnemies && !IsArcanePush;
            RenderBlockControls(choosing);
            float facing = RenderMovementControls(choosing);
            hud.FrameCount.text = $"Frame {world.Frame} / {RectangleCombat.FramesPerSecond} Hz combat";
            hud.Generate.interactable = hud.Randomize.interactable = !playing;
            hud.Recenter.gameObject.SetActive(mapCamera != null && mapCamera.IsBrowsing);
            if (terrain != null && displayedSeed != terrain.CurrentSeed)
            {
                displayedSeed = terrain.CurrentSeed;
                hud.MapInfo.text = $"{terrain.Settings.WidthInBlocks} x {terrain.Settings.HeightInBlocks} blocks  |  Current seed {displayedSeed}";
                hud.Seed.SetTextWithoutNotify(displayedSeed);
            }
            if (!Application.IsPlaying(gameObject)) return;
            RectangleCombat nextVisual = playing && playbackIndex < activePlan.Frames.Count
                ? activePlan.Frames[playbackIndex] : null;
            if (terrain != null && world.Terrain != null && renderedTerrain != world.Terrain.State)
            {
                terrain.Features.RestoreCommitted(world.Terrain.State);
                renderedTerrain = world.Terrain.State;
                preview.InvalidateTerrain();
            }
            var visualWorld = playing && playbackIndex == 0 ? activePlan.Opening : world;
            stage.Draw(visualWorld, choosing && !action.TargetsEnemies && !IsArcanePush ? facing : 0,
                nextVisual, Mathf.Clamp01((float)playbackTime * RectangleStage.PlaybackRate));
            if ((playing || plan == null) && preview.Visible) preview.Hide(stage, terrain);
        }

        private void RenderMoveButtons(bool choosing)
        {
            foreach (var pair in hud.Moves)
            {
                var player = world.Player;
                bool visible = RectangleCombat.HasClassMove(player, pair.Key);
                pair.Value.gameObject.SetActive(visible);
                var move = RectangleCombat.Spec(world.Player, pair.Key);
                int recharge = world.Player.Cooldowns[(int)pair.Key];
                int duration = pair.Key == CombatMove.Block && !world.Player.IsWizardPlayer
                    ? (int)hud.BlockDuration.value : Mathf.Max(1, move.Duration);
                string name = pair.Key == CombatMove.Wait ? "Wait" : move.Name;
                string cost = pair.Key == CombatMove.MagicHit
                    ? (action.AssignedMissiles > 0 ? $"{RectangleCombat.MissileCastFrames(action.AssignedMissiles)}f" : "7–13f")
                    : $"{duration}f";
                ArenaHud.Label(pair.Value, recharge > 0 ? $"{name}  {recharge}f CD" : $"{name}  {cost}");
                pair.Value.interactable = choosing && world.CanStart(world.ActiveIndex, pair.Key);
                ArenaHud.Selected(pair.Value, action.Move == pair.Key);
            }
        }

        private void RenderBlockControls(bool choosing)
        {
            bool shield = action.Move == CombatMove.MiniShield;
            bool showBlock = (action.Move == CombatMove.Block || shield) && !world.Finished;
            hud.Block.SetActive(showBlock);
            hud.BlockDuration.gameObject.SetActive(!IsArcanePush && !shield);
            hud.ShieldDuration.gameObject.SetActive(shield);
            hud.PushStrength.gameObject.SetActive(IsArcanePush);
            hud.Recommendation.gameObject.SetActive(!IsArcanePush && !shield);
            hud.BlockDuration.interactable = hud.ShieldDuration.interactable = hud.PushStrength.interactable = choosing;
            if (showBlock)
            {
                hud.BlockTitle.text = shield ? "SHIELD LIFETIME" : IsArcanePush ? "SHOCKWAVE STRENGTH" : "BLOCK DURATION";
                int duration = DefenseDuration;
                hud.BlockReadout.text = shield ? $"{duration}f lifetime  ·  5 HP" : IsArcanePush ? $"{hud.PushStrength.value:0}% strength"
                    : $"{duration}f guard / {RectangleCombat.BlockRecharge(duration)}f recharge";
                ArenaHud.Label(hud.Recommendation, action.RecommendedBlockFrames > 0 ? $"Use recommended {action.RecommendedBlockFrames}f"
                    : world.Player.Cooldowns[(int)CombatMove.Block] > 0 ? "Block is recharging" : "No blockable hit forecast");
                hud.Recommendation.interactable = choosing && action.RecommendedBlockFrames > 0;
            }
        }

        private float RenderMovementControls(bool choosing)
        {
            hud.Movement.SetActive(UsesMovementAim && !world.Finished);
            hud.Dial.Interactable = choosing && world.CanStart(world.ActiveIndex, action.Move);
            float facing = action.Direction;
            bool horizontalAim = true;
            if (UsesMovementAim)
            {
                Vector2 aim = action.MovementAim;
                Vector2 unit = aim.normalized;
                facing = Mathf.Abs(unit.x) > 0.01f ? Mathf.Sign(unit.x) : world.Player.Facing;
                horizontalAim = Mathf.Abs(unit.y) < 0.01f;
                int degrees = Mathf.RoundToInt(Mathf.Repeat(Mathf.Atan2(unit.y, unit.x) * Mathf.Rad2Deg, 360f)) % 360;
                hud.MovementTitle.text = RectangleCombat.Spec(world.Player, action.Move).Name;
                hud.MovementReadout.text = action.Move == CombatMove.MiniShield
                    ? $"{degrees}° / {RectangleCombat.ShieldDistance(aim.magnitude):0.0} range"
                    : $"{degrees}° / {Mathf.RoundToInt(aim.magnitude * 100f)}% power";
                hud.Dial.SetAim(aim);
            }
            ArenaHud.Selected(hud.AimLeft, horizontalAim && facing < 0);
            ArenaHud.Selected(hud.AimRight, horizontalAim && facing > 0);
            return facing;
        }

        private void RenderResult()
        {
            bool finished = world.Finished && !playing;
            if (finished == hud.Result.activeSelf) return;
            hud.Result.SetActive(finished);
            if (!finished)
            {
                if (EventSystem.current?.currentSelectedGameObject == hud.Rematch.gameObject)
                    EventSystem.current.SetSelectedGameObject(null);
                return;
            }

            ArenaHud.Label(hud.ContinueLevel, world.Lost || world.IsFinal ? "Level Select" : tutorial ? "Play Level 1" : "Final Boss");
            hud.ResultTitle.text = world.Lost ? "You Lose" : "You Win";
            hud.ResultTitle.color = world.Lost ? new Color32(255, 192, 117, 255) : new Color32(116, 228, 246, 255);
            hud.ResultDetails.text = world.Lost
                ? "You fell before completing the run."
                : world.IsFinal ? "You defeated the Boss Mage and cleared the run."
                : world.HasFinishPoint ? "You reached the exit."
                : tutorial ? "You defeated the golem."
                : $"Both golems fell. You finished with {world.Player.Health} HP.";
            hud.Rematch.Select();
        }
    }
}
