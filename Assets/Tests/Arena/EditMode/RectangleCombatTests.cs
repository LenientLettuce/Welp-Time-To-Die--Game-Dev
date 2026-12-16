using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;

namespace WelpTimeToDie.RectanglePrototype.Tests
{
    public sealed class RectangleCombatTests
    {
        [Test]
        public void RehearsalEndsAtThePlayersNextDecisionInsteadOfTwentyFourFramesLater()
        {
            var live = RectangleCombat.CreateBasic(FighterClass.Barbarian);
            live.Fighters[1].Cooldowns[(int)CombatMove.Punch] = 20;
            var plan = RectanglePlan.Create(live, CombatMove.Punch, 1);
            Assert.That(plan.Frames.Count, Is.EqualTo(6));
            Assert.That(plan.Frames[5].Player.IsReady, Is.True);
            Assert.That(plan.Frames[5].Fighters[1].Health, Is.EqualTo(5));
            Assert.That(plan.Summary, Does.Contain("enemy loses 2 HP"));
            Assert.That(live.Frame, Is.Zero);
            Assert.That(live.Fighters[1].Health, Is.EqualTo(7));
        }

        [Test]
        public void RehearsalMatchesActualResolutionEveryFrameAndCopiesCannotMutateThePlan()
        {
            var live = RectangleCombat.CreateBasic(FighterClass.Barbarian);
            var plan = RectanglePlan.Create(live, CombatMove.Move, -1);
            live.Start(0, CombatMove.Move, -1, 0);
            foreach (var expected in plan.Frames)
            {
                live.Step(); live.PlanEnemies();
                Assert.That(expected.Frame, Is.EqualTo(live.Frame));
                Assert.That(expected.Player.X, Is.EqualTo(live.Player.X));
                Assert.That(expected.Player.Health, Is.EqualTo(live.Player.Health));
                Assert.That(expected.Fighters[1].Elapsed, Is.EqualTo(live.Fighters[1].Elapsed));
                var copy = expected.Copy();
                copy.Player.Health = 0;
                Assert.That(expected.Player.Health, Is.GreaterThan(0));
            }
            Assert.That(plan.Frames.Count, Is.EqualTo(8));
        }

        [Test]
        public void RechargingSelectionIsRejectedInsteadOfSilentlyBecomingWait()
        {
            var live = RectangleCombat.CreateBasic(FighterClass.Barbarian);
            live.Player.Cooldowns[(int)CombatMove.Punch] = 3;
            Assert.That(RectanglePlan.Create(live, CombatMove.Punch, 1), Is.Null);
            Assert.That(live.Player.Move, Is.EqualTo(CombatMove.None));
            Assert.That(live.Frame, Is.Zero);
        }

        [Test]
        public void PreviewWarnsWhenBlockFinishesBeforeAnIncomingAttack()
        {
            var live = RectangleCombat.CreateBasic(FighterClass.Barbarian, golemEncounter: true);
            live.Fighters[1].Armored = true;
            var plan = RectanglePlan.Create(live, CombatMove.Block, 1);
            Assert.That(plan.Frames.Count, Is.EqualTo(8));
            Assert.That(plan.Summary, Does.Contain("before the enemy strikes"));
            int recommended = RectanglePlan.RecommendBlockDuration(live, 1);
            Assert.That(recommended, Is.EqualTo(14));
            var guarded = RectanglePlan.Create(live, CombatMove.Block, 1, 0, 1, recommended);
            Assert.That(guarded.Frames[recommended - 1].Player.Health, Is.EqualTo(live.Player.MaxHealth - 1.5f));
            Assert.That(RectanglePlan.RecommendBlockDuration(live, -1), Is.Zero);
            Assert.That(live.Frame, Is.Zero);
            Assert.That(live.Player.Health, Is.EqualTo(live.Player.MaxHealth));
        }

        [Test]
        public void FatalRehearsalStopsImmediatelyWithoutKillingTheRealPlayer()
        {
            var live = RectangleCombat.CreateBasic(FighterClass.Barbarian);
            live.Player.Health = 4;
            live.Fighters[1].Elapsed = 4;
            var plan = RectanglePlan.Create(live, CombatMove.Punch, 1);
            Assert.That(plan.Frames.Count, Is.EqualTo(1));
            Assert.That(plan.Frames[0].Lost, Is.True);
            Assert.That(plan.Summary, Does.Contain("would die"));
            Assert.That(live.Player.Health, Is.EqualTo(4));
        }

        [Test]
        public void BasicEncounterHasOneEnemyAndNoHazardDamage()
        {
            var world = RectangleCombat.CreateBasic(FighterClass.Barbarian);
            Assert.That(world.Fighters.Count, Is.EqualTo(2));
            Assert.That(world.HazardsEnabled, Is.False);
            world.Player.X = 18;
            world.Fighters[1].Move = CombatMove.None;
            world.Fighters[1].Stun = 100;
            for (int i = 0; i < 48; i++)
            {
                world.Step();
                Assert.That(world.SpikesActive, Is.False);
                Assert.That(world.SpikesWarning, Is.False);
            }
            Assert.That(world.Player.Health, Is.EqualTo(world.Player.MaxHealth));
        }

        [Test]
        public void BasicForecastKeepsHazardsDisabledAndOnlyOneEnemy()
        {
            var live = RectangleCombat.CreateBasic(FighterClass.Barbarian);
            var forecast = live.Copy();
            Assert.That(forecast.Fighters.Count, Is.EqualTo(2));
            Assert.That(forecast.HazardsEnabled, Is.False);
            forecast.Start(0, CombatMove.Move, -1, 0);
            Advance(forecast, 24);
            Assert.That(live.Frame, Is.Zero);
            Assert.That(live.Player.X, Is.EqualTo(8));
        }

        [TestCase(CombatMove.Punch)]
        [TestCase(CombatMove.Uppercut)]
        [TestCase(CombatMove.Kick)]
        [TestCase(CombatMove.DashKick)]
        [TestCase(CombatMove.Sweep)]
        public void EveryAttackHitsOnceAndRehearsalMatchesPlayback(CombatMove move)
        {
            var live = RectangleCombat.CreateBasic(FighterClass.Barbarian);
            var enemy = live.Fighters[1];
            enemy.Move = CombatMove.None; enemy.Stun = 100; enemy.Health = enemy.MaxHealth = 30;
            enemy.X = live.Player.X + 2;
            var plan = RectanglePlan.Create(live, move, 1);
            Assert.That(live.Start(0, move, 1, 0), Is.True);
            foreach (var expected in plan.Frames)
            {
                live.Step(); live.PlanEnemies();
                Assert.That(live.Player.X, Is.EqualTo(expected.Player.X));
                Assert.That(live.Fighters[1].Health, Is.EqualTo(expected.Fighters[1].Health));
                Assert.That(live.Fighters[1].Y, Is.EqualTo(expected.Fighters[1].Y));
                Assert.That(live.Player.HitTargets, Is.EqualTo(expected.Player.HitTargets));
            }
            Assert.That(enemy.Health, Is.EqualTo(30 - RectangleCombat.Spec(live.Player, move).Damage));
            Assert.That(live.Player.IsReady, Is.True);
            if (move == CombatMove.Uppercut) Assert.That(enemy.Y, Is.GreaterThan(RectangleCombat.Ground));
        }

        [Test]
        public void SweepTripsGroundedFightersButPassesUnderAirborneFighters()
        {
            var world = RectangleCombat.CreateBasic(FighterClass.Barbarian, stunSeed: 4);
            var enemy = world.Fighters[1];
            enemy.X = world.Player.X + 2;
            enemy.Move = CombatMove.Wait;
            Assert.That(world.Start(0, CombatMove.Sweep, 1, 0), Is.True);
            var airborne = world.Copy();
            airborne.Fighters[1].Y += 1.2f;
            airborne.Fighters[1].VelocityY = 2;

            Advance(world, 2);
            Advance(airborne, 2);

            Assert.That(enemy.Health, Is.EqualTo(6));
            Assert.That(enemy.Stun, Is.EqualTo(11));
            Assert.That(airborne.Fighters[1].Health, Is.EqualTo(7));
        }

        [TestCase(CombatMove.Sweep, false)]
        [TestCase(CombatMove.Uppercut, true)]
        public void AttackHeightDeterminesContactWithRaisedGroundedTarget(CombatMove move, bool hits)
        {
            var world = RectangleCombat.CreateBasic(FighterClass.Barbarian);
            var enemy = world.Fighters[1];
            enemy.X = world.Player.X + 2f;
            enemy.Y = world.Player.Y + 0.9f;
            enemy.TerrainGrounded = true;
            enemy.Stun = 100;

            var plan = RectanglePlan.Create(world, move, 1);
            Assert.That(world.Start(0, move, 1, 0), Is.True);
            foreach (var frame in plan.Frames)
            {
                world.Step();
                Assert.That(world.Player.HitTargets, Is.EqualTo(frame.Player.HitTargets));
                Assert.That(enemy.Health, Is.EqualTo(frame.Fighters[1].Health));
            }
            Assert.That(enemy.Health < enemy.MaxHealth, Is.EqualTo(hits));
        }

        [Test]
        public void BackstepIsOnlyAvailableAsWizardBlink()
        {
            var barbarian = RectangleCombat.CreateBasic(FighterClass.Barbarian);
            var rogue = RectangleCombat.CreateBasic(FighterClass.Rogue);
            var wizard = RectangleCombat.CreateBasic(FighterClass.Wizard);
            Assert.That(barbarian.CanStart(0, CombatMove.Backstep), Is.False);
            Assert.That(rogue.CanStart(0, CombatMove.Backstep), Is.False);
            Assert.That(rogue.CanStart(0, CombatMove.Heavy), Is.False);
            Assert.That(rogue.CanStart(0, CombatMove.DashKick), Is.False);
            Assert.That(wizard.CanStart(0, CombatMove.Backstep), Is.True);
            Assert.That(RectangleCombat.Spec(wizard.Player, CombatMove.Backstep).Name, Is.EqualTo("Blink"));
        }

        [TestCase(CombatMove.Jump, -1)]
        [TestCase(CombatMove.Jump, 1)]
        [TestCase(CombatMove.Move, -1)]
        [TestCase(CombatMove.Move, 1)]
        public void AimedMovementReversesOpposingMomentumInPreviewAndPlayback(CombatMove move, int aim)
        {
            var world = RectangleCombat.CreateBasic(FighterClass.Barbarian);
            world.Fighters[1].Stun = 100;
            world.Player.VelocityX = -aim * 16;
            if (move == CombatMove.Move) world.Player.Y += 3f;

            float startX = world.Player.X;
            var plan = RectanglePlan.Create(world, move, aim);
            Assert.That((plan.Frames[0].Player.X - startX) * aim, Is.GreaterThan(0));
            Assert.That(plan.Frames[0].Player.Facing, Is.EqualTo(aim));
            Assert.That(world.Start(0, move, aim, 0), Is.True);
            foreach (var frame in plan.Frames)
            {
                world.Step();
                Assert.That(world.Player.X, Is.EqualTo(frame.Player.X));
            }
        }

        [Test]
        public void TacticalEnemyGuardsAThreatButPunishesRecovery()
        {
            var world = RectangleCombat.CreateBasic(FighterClass.Barbarian);
            world.TacticalEnemies = true;
            var enemy = world.Fighters[1];
            enemy.Move = CombatMove.None;
            enemy.X = world.Player.X + 2;
            System.Array.Clear(enemy.Cooldowns, 0, enemy.Cooldowns.Length);
            world.Start(0, CombatMove.Punch, 1, 0);
            var threat = world.Copy();
            threat.PlanEnemies();
            Assert.That(threat.Fighters[1].Move, Is.EqualTo(CombatMove.Block));
            Assert.That(enemy.Move, Is.EqualTo(CombatMove.None));

            world.Player.Move = CombatMove.DashKick;
            world.Player.Elapsed = 8;
            world.PlanEnemies();
            Assert.That(enemy.Move, Is.EqualTo(CombatMove.Heavy));
        }

        [Test]
        public void DashKickClosesDistanceWithoutPassingThroughTheTarget()
        {
            var world = RectangleCombat.CreateBasic(FighterClass.Barbarian);
            var enemy = world.Fighters[1];
            enemy.Move = CombatMove.None; enemy.Stun = 100;
            world.Start(0, CombatMove.DashKick, 1, 0);
            Advance(world, 4);
            Assert.That(world.Player.X, Is.LessThan(enemy.X));
            Assert.That(enemy.Health, Is.EqualTo(4));
        }

        [Test]
        public void HeavyStrikeDashesIntoRangeBeforeSwinging()
        {
            var world = RectangleCombat.CreateBasic(FighterClass.Barbarian);
            var enemy = world.Fighters[1];
            enemy.X = world.Player.X + 5;
            enemy.Stun = 100;
            Assert.That(world.Start(0, CombatMove.Heavy, 1, 0, RectangleCombat.LegacyMovementPower), Is.True);
            Advance(world, 4);
            Assert.That(enemy.Health, Is.EqualTo(7));
            Advance(world, 1);
            Assert.That(world.Player.X, Is.EqualTo(8 + 5 * 10.5f / RectangleCombat.FramesPerSecond).Within(0.001f));
            Assert.That(enemy.Health, Is.EqualTo(3));
        }

        [TestCase(CombatMove.Punch, -1)]
        [TestCase(CombatMove.Uppercut, 1)]
        [TestCase(CombatMove.Kick, -1)]
        [TestCase(CombatMove.Sweep, 1)]
        public void CloseRangeAttacksPushThePlayerForward(CombatMove move, int direction)
        {
            var world = RectangleCombat.CreateBasic(FighterClass.Barbarian);
            world.Fighters[1].X = 24;
            world.Fighters[1].Stun = 100;
            Assert.That(world.Start(0, move, direction, 0), Is.True);
            Advance(world, 1);
            Assert.That((world.Player.X - 8) * direction, Is.InRange(0.1f, 0.3f));
        }

        [TestCase(CombatMove.Uppercut)]
        [TestCase(CombatMove.Kick)]
        [TestCase(CombatMove.DashKick)]
        public void NewAttacksRespectFacingAndReportMisses(CombatMove move)
        {
            var world = RectangleCombat.CreateBasic(FighterClass.Barbarian);
            world.Fighters[1].Move = CombatMove.None; world.Fighters[1].Stun = 100;
            var plan = RectanglePlan.Create(world, move, -1);
            Assert.That(plan.Summary, Does.Contain("misses"));
            Assert.That(world.Player.Cooldowns[(int)move], Is.Zero);
            Assert.That(plan.Frames[plan.Frames.Count - 1].Fighters[1].Health, Is.EqualTo(7));
        }

        [TestCase(CombatMove.Move)]
        [TestCase(CombatMove.Dash)]
        [TestCase(CombatMove.DashKick)]
        public void ApproachingBodiesKeepTheirOrderAndSpacing(CombatMove move)
        {
            var world = RectangleCombat.CreateBasic(FighterClass.Barbarian);
            world.Player.X = 8; world.Fighters[1].X = 9.2f;
            world.Fighters[1].Move = CombatMove.None;
            world.Start(1, CombatMove.Move, -1, 0);
            world.Start(0, move, 1, 0);
            for (int i = 0; i < 8; i++)
            {
                world.Step();
                Assert.That(world.Fighters[1].X - world.Player.X,
                    Is.GreaterThanOrEqualTo(RectangleCombat.BodySpacing - 0.0001f));
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void BodySeparationRespectsBothArenaWalls(bool rightWall)
        {
            var world = RectangleCombat.CreateBasic(FighterClass.Barbarian);
            world.Player.X = rightWall ? 28.4f : 1.6f;
            world.Fighters[1].X = rightWall ? 29.4f : 0.6f;
            world.Fighters[1].Move = CombatMove.None; world.Fighters[1].Stun = 100;
            world.Start(0, CombatMove.Move, rightWall ? 1 : -1, 0);
            for (int i = 0; i < 8; i++)
            {
                world.Step();
                Assert.That(System.Math.Abs(world.Player.X - world.Fighters[1].X),
                    Is.GreaterThanOrEqualTo(RectangleCombat.BodySpacing - 0.0001f));
                foreach (var f in world.Fighters) Assert.That(f.X, Is.InRange(0.6f, RectangleCombat.Width - 0.6f));
            }
        }

        [Test]
        public void AirborneFightersCanPassAboveEachOther()
        {
            var world = RectangleCombat.CreateBasic(FighterClass.Barbarian);
            world.Player.X = 8; world.Player.Y = RectangleCombat.Ground + 4;
            world.Fighters[1].X = 9.2f;
            world.Fighters[1].Move = CombatMove.None; world.Fighters[1].Stun = 100;
            world.Start(0, CombatMove.Dash, 1, 0);
            for (int i = 0; i < 6; i++) world.Step();
            Assert.That(world.Player.X, Is.GreaterThan(world.Fighters[1].X));
        }

        private static void Advance(RectangleCombat world, int count)
        {
            for (int i = 0; i < count; i++) { world.Step(); world.PlanEnemies(); }
        }

        [Test]
        public void ForecastDoesNotChangeLiveHealthClockCooldownsOrProjectiles()
        {
            var live = RectangleCombat.Create(FighterClass.Wizard);
            var preview = live.Copy();
            preview.Start(0, CombatMove.Special, 1, 0);
            Advance(preview, 24);
            Assert.That(live.Frame, Is.Zero);
            Assert.That(live.Player.Health, Is.EqualTo(live.Player.MaxHealth));
            Assert.That(live.Player.Move, Is.EqualTo(CombatMove.None));
            Assert.That(live.Player.Cooldowns[(int)CombatMove.Special], Is.Zero);
            Assert.That(live.Projectiles, Is.Empty);
            Assert.That(live.Fighters[1].Health, Is.EqualTo(7));
        }

        [Test]
        public void ForecastAndPlaybackMatchFrameForFrameIncludingAiAndHazards()
        {
            var live = RectangleCombat.Create(FighterClass.Barbarian);
            var preview = live.Copy();
            live.Start(0, CombatMove.Heavy, 1, 0);
            preview.Start(0, CombatMove.Heavy, 1, 0);
            for (int frame = 0; frame < 24; frame++)
            {
                Advance(live, 1); Advance(preview, 1);
                Assert.That(preview.Frame, Is.EqualTo(live.Frame));
                Assert.That(preview.Projectiles.Count, Is.EqualTo(live.Projectiles.Count));
                for (int i = 0; i < live.Fighters.Count; i++)
                {
                    var a = live.Fighters[i]; var b = preview.Fighters[i];
                    Assert.That(b.X, Is.EqualTo(a.X)); Assert.That(b.Y, Is.EqualTo(a.Y));
                    Assert.That(b.Health, Is.EqualTo(a.Health)); Assert.That(b.Stun, Is.EqualTo(a.Stun));
                    Assert.That(b.Move, Is.EqualTo(a.Move)); Assert.That(b.Elapsed, Is.EqualTo(a.Elapsed));
                    Assert.That(b.Cooldowns, Is.EqualTo(a.Cooldowns));
                }
            }
        }

        [TestCase(4u, 4)]
        [TestCase(1u, 0)]
        public void PunchInterruptsHeavyAndForecastMatchesTheStunRoll(uint stunSeed, int stun)
        {
            var world = RectangleCombat.Create(FighterClass.Barbarian, stunSeed);
            var forecast = RectanglePlan.Create(world, CombatMove.Punch, 1);
            Assert.That(world.Fighters[1].Health, Is.EqualTo(7));
            world.Start(0, CombatMove.Punch, 1, 0);
            world.Step();
            Assert.That(world.Fighters[1].Health, Is.EqualTo(5));
            Assert.That(world.Fighters[1].Move, Is.EqualTo(CombatMove.None));
            Assert.That(world.Fighters[1].Stun, Is.EqualTo(stun));
            Assert.That(forecast.Frames[0].Fighters[1].Stun, Is.EqualTo(stun));
            Assert.That(world.LastEvent, Does.Contain("COUNTER"));
        }

        [Test]
        public void SixFrameDashHasExactDistanceAndRecharge()
        {
            var world = RectangleCombat.Create(FighterClass.Barbarian);
            world.Player.X = 3; world.Fighters[1].Health = 0;
            Assert.That(world.Start(0, CombatMove.Dash, 1, 0, 0.5f), Is.True);
            for (int i = 0; i < 6; i++) world.Step();
            Assert.That(world.Frame, Is.EqualTo(6));
            Assert.That(world.Player.X, Is.EqualTo(3f + 2.5f / RectangleCombat.LegacyMovementPower).Within(0.0001f));
            Assert.That(world.Player.IsReady, Is.True);
            Assert.That(world.Player.Cooldowns[(int)CombatMove.Dash], Is.EqualTo(6));
            Assert.That(world.CanStart(0, CombatMove.Dash), Is.False);
        }

        [Test]
        public void WaitCoastsAfterDashAndMatchesTheRehearsal()
        {
            var world = RectangleCombat.CreateBasic(FighterClass.Barbarian);
            var enemy = world.Fighters[1];
            enemy.X = 25;
            enemy.Move = CombatMove.None;
            enemy.Stun = 100;
            world.Start(0, CombatMove.Dash, 1, 0, 0.6f);
            Advance(world, 6);
            float dashEnd = world.Player.X;
            float dashSpeed = world.Player.VelocityX;
            Assert.That(dashSpeed, Is.GreaterThan(0));

            foreach (CombatMove move in System.Enum.GetValues(typeof(CombatMove)))
            {
                if (move != CombatMove.None && move != CombatMove.Wait)
                    world.Player.Cooldowns[(int)move] = 1;
            }
            var wait = RectangleCombat.Spec(world.Player, CombatMove.Wait);
            Assert.That(wait.Duration, Is.EqualTo(1));
            Assert.That(wait.Recharge, Is.Zero);
            var plan = RectanglePlan.Create(world, CombatMove.Wait, 1);
            Assert.That(plan.Frames.Count, Is.EqualTo(1));
            Assert.That(plan.Frames[0].Player.IsReady, Is.True);
            Assert.That(plan.Frames[0].CanStart(0, CombatMove.Dash), Is.True);
            Assert.That(world.Player.VelocityX, Is.EqualTo(dashSpeed));
            Assert.That(world.Start(0, CombatMove.Wait, 1, 0), Is.True);
            foreach (var frame in plan.Frames)
            {
                Advance(world, 1);
                Assert.That(world.Player.X, Is.EqualTo(frame.Player.X));
                Assert.That(world.Player.VelocityX, Is.EqualTo(frame.Player.VelocityX));
            }
            Assert.That(world.Player.X, Is.GreaterThan(dashEnd));
            Assert.That(world.Player.VelocityX, Is.InRange(0.1f, dashSpeed - 0.1f));
        }

        [TestCase(0, 1)]
        [TestCase(1, 1)]
        [TestCase(6, 6)]
        [TestCase(12, 12)]
        [TestCase(13, 12)]
        public void WaitDurationMatchesBetweenForecastAndSimulation(int requestedFrames, int expectedFrames)
        {
            var world = RectangleCombat.CreateBasic(FighterClass.Wizard);
            world.Fighters[1].Stun = 100;
            var plan = RectanglePlan.Create(world, CombatMove.Wait, 1, 0, 1, waitFrames: requestedFrames);
            Assert.That(plan.Frames.Count, Is.EqualTo(expectedFrames));

            Assert.That(world.Start(0, CombatMove.Wait, 1, 0, waitFrames: requestedFrames), Is.True);
            for (int elapsed = 0; elapsed < expectedFrames; elapsed++)
            {
                Assert.That(world.Player.Remaining, Is.EqualTo(expectedFrames - elapsed));
                Advance(world, 1);
                Assert.That(world.Player.Move, Is.EqualTo(plan.Frames[elapsed].Player.Move));
            }
            Assert.That(world.Player.IsReady, Is.True);
            Assert.That(world.Player.Cooldowns[(int)CombatMove.Wait], Is.Zero);
        }

        [Test]
        public void AirborneWaitKeepsHorizontalMomentumWhileGravityContinues()
        {
            var world = RectangleCombat.CreateBasic(FighterClass.Barbarian);
            world.Player.Y = RectangleCombat.Ground + 4;
            world.Player.VelocityX = -10;
            world.Start(0, CombatMove.Wait, 1, 0);
            Advance(world, 4);

            Assert.That(world.Player.VelocityX, Is.LessThan(-9));
            Assert.That(world.Player.X, Is.LessThan(7));
            Assert.That(world.Player.Y, Is.LessThan(RectangleCombat.Ground + 4));
            Assert.That(world.Player.VelocityY, Is.LessThan(0));
        }

        [Test]
        public void KnockbackCarriesAnEnemyThroughHitstun()
        {
            var world = RectangleCombat.CreateBasic(FighterClass.Barbarian, stunSeed: 4);
            var enemy = world.Fighters[1];
            world.Start(0, CombatMove.Kick, 1, 0);
            Advance(world, 3);
            float impactX = enemy.X;
            Assert.That(enemy.Stun, Is.EqualTo(9));
            Advance(world, 4);

            Assert.That(enemy.Stun, Is.EqualTo(5));
            Assert.That(enemy.X, Is.GreaterThan(impactX + 1));
            Assert.That(enemy.VelocityX, Is.GreaterThan(4));
        }

        [Test]
        public void FrontalBlockReducesHeavyDamageWithoutHitstun()
        {
            var world = RectangleCombat.Create(FighterClass.Barbarian);
            world.Fighters[1].Elapsed = 1;
            world.Start(0, CombatMove.Block, 1, 0);
            for (int i = 0; i < 4; i++) world.Step();
            Assert.That(world.Player.Health, Is.EqualTo(world.Player.MaxHealth - 1));
            Assert.That(world.Player.Stun, Is.Zero);
            Assert.That(world.Player.Move, Is.EqualTo(CombatMove.Block));
            Assert.That(world.LastEvent, Does.Contain("blocked"));
        }

        [TestCase(1, 0.75f)]
        [TestCase(-1, 3f)]
        public void BlockReducesOnlyFrontalDamageBySeventyFivePercent(int direction, float damage)
        {
            var world = RectangleCombat.CreateBasic(FighterClass.Barbarian);
            var enemy = world.Fighters[1];
            enemy.Move = CombatMove.Kick;
            enemy.Elapsed = 2;
            Assert.That(world.Start(0, CombatMove.Block, direction, 0, blockFrames: 7), Is.True);
            world.Step();
            Assert.That(world.Player.Health, Is.EqualTo(world.Player.MaxHealth - damage));
            Assert.That(world.Player.Cooldowns[(int)CombatMove.Block], Is.EqualTo(direction == 1 ? 0 : 4));
        }

        [TestCase(5, 3)]
        [TestCase(6, 3)]
        public void CustomBlockDurationRechargesForHalfItsLengthAfterGuarding(int duration, int recharge)
        {
            var world = RectangleCombat.CreateBasic(FighterClass.Barbarian);
            world.Fighters[1].Stun = 100;
            var plan = RectanglePlan.Create(world, CombatMove.Block, 1, 0, 1, duration);
            Assert.That(plan.Frames.Count, Is.EqualTo(duration));
            var result = plan.Frames[duration - 1].Copy();
            Assert.That(result.Player.IsReady, Is.True);
            Assert.That(result.Player.Cooldowns[(int)CombatMove.Block], Is.EqualTo(recharge));
            Advance(result, recharge - 1);
            Assert.That(result.CanStart(0, CombatMove.Block), Is.False);
            Advance(result, 1);
            Assert.That(result.CanStart(0, CombatMove.Block), Is.True);
        }

        [Test]
        public void UnstoppableWindupTakesDamageButCannotBeCancelled()
        {
            var world = RectangleCombat.Create(FighterClass.Barbarian);
            world.Fighters[1].Health = 0;
            var golem = world.Fighters[2];
            golem.X = 11; golem.Move = CombatMove.None;
            world.PlanEnemies();
            world.Start(0, CombatMove.Punch, 1, 0);
            for (int i = 0; i < 4; i++) world.Step();
            Assert.That(golem.Health, Is.EqualTo(golem.MaxHealth - 2));
            Assert.That(golem.Move, Is.EqualTo(CombatMove.Heavy));
            Assert.That(golem.Stun, Is.Zero);
        }

        [Test]
        public void CharmTurnsTheClickedEnemyAgainstOthersFor120FramesWith30MoreFramesOfCooldown()
        {
            var world = RectangleCombat.CreateGolemPair(FighterClass.Wizard, stunSeed: 1);
            var target = world.Fighters[1];
            world.Player.X = 4;
            target.X = 11;
            target.Move = CombatMove.CoreLaser;
            target.Elapsed = 0;
            target.VelocityX = 0;
            var enemy = world.Fighters[2];
            enemy.X = 13;
            enemy.Health = 100;
            enemy.Stun = 200;
            world.Player.Health = 100;
            var selected = new Dictionary<int, int> { [1] = 1 };

            Assert.That(world.Start(0, CombatMove.Charm, -1, 0), Is.False);
            Assert.That(world.Start(0, CombatMove.Charm, -1, 0, spellTargets: selected), Is.True);
            int startup = RectangleCombat.Spec(world.Player, CombatMove.Charm).Startup;
            Assert.That(startup, Is.GreaterThan(4));
            Advance(world, startup - 1);
            Assert.That(target.Charmed, Is.False);
            world.Step();
            Assert.That(target.Charmed, Is.True);
            Assert.That(enemy.Charmed, Is.False);
            Assert.That(target.Move, Is.EqualTo(CombatMove.None));
            Assert.That(world.Player.Cooldowns[(int)CombatMove.Charm], Is.EqualTo(150));
            Advance(world, 22);
            Assert.That(enemy.Health, Is.LessThan(100));
            Assert.That(world.Player.Health, Is.EqualTo(100));
            Advance(world, 97);
            Assert.That(target.Charmed, Is.True);
            world.Step();
            Assert.That(target.Charmed, Is.False);
            Assert.That(world.Player.Cooldowns[(int)CombatMove.Charm], Is.EqualTo(30));
            Advance(world, 30);
            Assert.That(world.CanStart(0, CombatMove.Charm), Is.True);
        }

        [TestCase(1, 7)]
        [TestCase(2, 10)]
        [TestCase(3, 13)]
        public void MagicMissilesCostTheSelectedFramesAndOnlyDamageAssignedEnemies(int count, int cost)
        {
            var world = RectangleCombat.CreateGolemPair(FighterClass.Wizard, stunSeed: 1);
            var target = world.Fighters[1];
            var unassigned = world.Fighters[2];
            target.X = world.Player.X + 6;
            unassigned.X = world.Player.X + 2;
            target.Health = 30;
            target.Stun = unassigned.Stun = 40;
            var selected = new Dictionary<int, int> { [1] = count };
            var plan = RectanglePlan.Create(world, CombatMove.MagicHit, 1, 0, 1, 8, selected);
            Assert.That(plan.Frames, Has.Count.EqualTo(cost));
            Assert.That(plan.Frames[1].Projectiles, Is.Empty);
            Assert.That(plan.Frames[2].Projectiles, Has.Count.EqualTo(count));
            var cast = plan.Frames[cost - 1];
            Advance(cast, 14);
            Assert.That(30 - cast.Fighters[1].Health, Is.InRange(count, 2 * count));
            Assert.That(cast.Fighters[2].Health, Is.EqualTo(unassigned.Health));
        }

        [Test]
        public void ArcanePushKnocksEnemiesToBothSidesAndLeavesWizardVulnerable()
        {
            var world = RectangleCombat.CreateGolemPair(FighterClass.Wizard, stunSeed: 1);
            for (int i = 1; i < world.Fighters.Count; i++)
            {
                var golem = world.Fighters[i];
                golem.X = world.Player.X + (i == 1 ? 1.5f : -1.5f);
                golem.Facing = i == 1 ? -1 : 1;
                golem.Move = CombatMove.Punch;
                golem.Stun = 20;
            }

            var push = RectanglePlan.Create(world, CombatMove.Block, -1);
            var weak = RectanglePlan.Create(world, CombatMove.Block, 1, 0.1f);
            Assert.That(push.Frames[2].Fighters[1].VelocityX, Is.GreaterThan(weak.Frames[2].Fighters[1].VelocityX));
            Assert.That(push.Frames[2].Fighters[2].VelocityX, Is.LessThan(weak.Frames[2].Fighters[2].VelocityX));
            Assert.That(push.Frames[2].Fighters[1].Health, Is.EqualTo(world.Fighters[1].Health));
            var attacker = world.Fighters[1];
            attacker.Stun = 0;
            attacker.Elapsed = RectangleCombat.Spec(attacker, CombatMove.Punch).Startup - 1;
            var duringAttack = RectanglePlan.Create(world, CombatMove.Block, 1);
            Assert.That(duringAttack.Frames[0].Player.Health, Is.LessThan(world.Player.Health));
        }

        [TestCase(CombatMove.Backstep, 5)]
        public void BlinkChargesAndThenTeleportsThroughEnemiesInOneFrame(CombatMove move, int duration)
        {
            var world = RectangleCombat.CreateBasic(FighterClass.Wizard);
            var enemy = world.Fighters[1];
            enemy.Stun = 20;
            Assert.That(world.CanStart(0, CombatMove.Dash), Is.False);
            var plan = RectanglePlan.Create(world, move, 1);
            Assert.That(plan.Frames, Has.Count.EqualTo(duration));
            for (int frame = 0; frame < duration - 1; frame++)
                Assert.That(plan.Frames[frame].Player.X, Is.EqualTo(world.Player.X));
            Assert.That(plan.Frames[duration - 1].Player.X, Is.GreaterThan(enemy.X + 1));
        }

        [Test]
        public void FlyEvadesAnIncomingHitAndAcceptsAnyDirection()
        {
            var world = RectangleCombat.CreateBasic(FighterClass.Wizard, golemEncounter: true);
            world.Fighters[1].Stun = 30;
            world.Projectiles.Add(new RectangleProjectile
            {
                Owner = 1, X = world.Player.X + 1.2f, Y = world.Player.Y + 1.25f, VelocityX = -24,
                Spec = new MoveSpec("Test projectile", 0, 1, damage: 3)
            });
            var wait = RectanglePlan.Create(world, CombatMove.Wait, 1);
            var flight = RectanglePlan.Create(world, CombatMove.FlyUp, 0, 1, 0.3f);
            var sideways = RectanglePlan.Create(world, CombatMove.FlyUp, -1, 0, 0.3f);
            var weakerFlight = RectanglePlan.Create(world, CombatMove.FlyUp, 0, 1, 0.1f);
            Assert.That(wait.Frames[0].Player.Health, Is.LessThan(world.Player.Health));
            Assert.That(flight.Frames[0].Player.Health, Is.EqualTo(world.Player.Health));
            Assert.That(flight.Frames[0].Player.Y, Is.GreaterThan(world.Player.Y));
            Assert.That(flight.Frames[0].Player.Y, Is.GreaterThan(weakerFlight.Frames[0].Player.Y));
            Assert.That(sideways.Frames[0].Player.X, Is.LessThan(world.Player.X));
            Assert.That(sideways.Frames[0].Player.Y, Is.EqualTo(world.Player.Y));
            world.Player.Y += 1;
            var down = RectanglePlan.Create(world, CombatMove.FlyUp, 0, -1, 0.3f);
            Assert.That(down.Frames[0].Player.Y, Is.LessThan(world.Player.Y));
            Assert.That(RectangleCombat.CreateBasic(FighterClass.Barbarian).CanStart(0, CombatMove.FlyUp), Is.False);
        }

        [Test]
        public void ProjectileHasChargeTimeAndTravelTimeAndCopyOwnsItsShots()
        {
            var world = RectangleCombat.Create(FighterClass.Wizard);
            world.Fighters[1].X = 16;
            world.Start(0, CombatMove.Special, 1, 0);
            Advance(world, RectangleCombat.Spec(world.Player, CombatMove.Special).Startup - 1);
            Assert.That(world.Projectiles, Is.Empty);
            world.Step();
            Assert.That(world.Projectiles.Count, Is.EqualTo(1));
            Assert.That(world.Fighters[1].Health, Is.EqualTo(7));
            var copy = world.Copy();
            copy.Projectiles[0].X = 29;
            Assert.That(world.Projectiles[0].X, Is.LessThan(10));
            Advance(world, 12);
            Assert.That(world.Fighters[1].Health, Is.LessThan(7));
        }

        [Test]
        public void FireballExplodesOnTheFirstFighterAndKnocksBackEveryoneWithinReach()
        {
            var world = RectangleCombat.CreateGolemPair(FighterClass.Wizard, stunSeed: 1);
            var first = world.Fighters[1];
            var second = world.Fighters[2];
            first.X = world.Player.X + 2.3f;
            second.X = world.Player.X + 4.1f;
            first.Stun = second.Stun = 50;
            float firstHealth = first.Health;
            float secondHealth = second.Health;

            Assert.That(world.Start(0, CombatMove.Special, 1, 0.25f), Is.True);
            Advance(world, RectangleCombat.Spec(world.Player, CombatMove.Special).Startup);
            Assert.That(world.Projectiles, Has.Count.EqualTo(1));
            float launchVelocity = world.Projectiles[0].VelocityY;
            world.Step();
            Assert.That(world.Projectiles[0].VelocityY, Is.LessThan(launchVelocity));
            world.Step();
            Assert.That(world.Projectiles, Is.Empty);
            Assert.That(world.Player.Health, Is.EqualTo(world.Player.MaxHealth - 6));
            Assert.That(first.Health, Is.EqualTo(firstHealth - 6));
            Assert.That(second.Health, Is.EqualTo(secondHealth - 6));
            Assert.That(world.Player.VelocityX, Is.Negative);
            Assert.That(first.VelocityX, Is.Positive);
            Assert.That(second.VelocityX, Is.Positive);
        }

        [Test]
        public void SpikesDamageBothTeamsOnlyWhenActiveAndNearTheGround()
        {
            var world = RectangleCombat.Create(FighterClass.Barbarian);
            world.Player.X = 18;
            for (int i = 0; i < 7; i++) world.Step();
            Assert.That(world.Player.Health, Is.EqualTo(world.Player.MaxHealth));
            world.Step();
            Assert.That(world.Player.Health, Is.EqualTo(world.Player.MaxHealth - 2));
            for (int i = 0; i < 8; i++) world.Step();
            Assert.That(world.Fighters[2].Health, Is.LessThan(world.Fighters[2].MaxHealth));
        }

        [Test]
        public void GolemClosesDistanceDuringTheLongerShoveWindup()
        {
            var world = RectangleCombat.CreateBasic(FighterClass.Barbarian, golemEncounter: true);
            var golem = world.Fighters[1];
            Assert.That(golem.Health, Is.EqualTo(10));
            Assert.That(golem.BodyHeight, Is.EqualTo(2.7f).Within(0.001f));
            golem.X = world.Player.X + 6;
            golem.Move = CombatMove.None;
            Assert.That(world.Start(1, CombatMove.Kick, -1, 0), Is.True);
            float startX = golem.X;
            var shove = RectangleCombat.Spec(golem, CombatMove.Kick);
            Assert.That(shove.Startup, Is.EqualTo(8));
            Assert.That(shove.Duration, Is.EqualTo(17));
            Assert.That(shove.Damage, Is.EqualTo(4));

            Advance(world, 7);
            Assert.That(golem.X, Is.LessThan(startX - 2.5f));
            Assert.That(golem.VelocityX, Is.EqualTo(-13.5f).Within(0.001f));
            Assert.That(world.Player.Health, Is.EqualTo(world.Player.MaxHealth));
            Advance(world, 1);
            Assert.That(world.Player.Health, Is.EqualTo(world.Player.MaxHealth - 4));
        }

        [Test]
        public void GolemPairOpensFromOppositeSidesWithPunchAndLaser()
        {
            var world = RectangleCombat.CreateGolemPair(FighterClass.Barbarian, stunSeed: 1);
            Assert.That(world.Fighters.Count, Is.EqualTo(3));
            var melee = world.Fighters[1];
            var ranged = world.Fighters[2];
            Assert.That(melee.X, Is.GreaterThan(world.Player.X));
            Assert.That(ranged.X, Is.LessThan(world.Player.X));
            Assert.That(melee.Move, Is.EqualTo(CombatMove.Punch));
            Assert.That(ranged.Move, Is.EqualTo(CombatMove.CoreLaser));

            // A ready partner can punish a player on the same frame the laser fires.
            melee.Move = CombatMove.None;
            melee.Cooldowns[(int)CombatMove.Punch] = 0;
            int punchStartup = RectangleCombat.Spec(melee, CombatMove.Punch).Startup;
            var laser = RectangleCombat.Spec(ranged, CombatMove.CoreLaser);
            ranged.Elapsed = laser.Startup - punchStartup;
            Advance(world, punchStartup - 1);
            Assert.That(world.Player.Health, Is.EqualTo(world.Player.MaxHealth));
            world.Step();
            Assert.That(world.Player.Health, Is.EqualTo(world.Player.MaxHealth - laser.Damage - RectangleCombat.Spec(melee, CombatMove.Punch).Damage));
            Assert.That(melee.Health, Is.EqualTo(melee.MaxHealth));
        }

        [Test]
        public void GolemPairForecastCountsSecondGolemAndRequiresBothToFall()
        {
            var world = RectangleCombat.CreateGolemPair(FighterClass.Barbarian, stunSeed: 1);
            var first = world.Fighters[1];
            var second = world.Fighters[2];
            first.Stun = second.Stun = 100;
            second.X = world.Player.X - 2;
            second.Move = CombatMove.None;
            var plan = RectanglePlan.Create(world, CombatMove.Punch, -1);
            var last = plan.Frames[plan.Frames.Count - 1];
            Assert.That(last.Fighters[1].Health, Is.EqualTo(first.Health));
            Assert.That(last.Fighters[2].Health, Is.EqualTo(second.Health - 2));
            Assert.That(plan.Summary, Does.Contain("golems lose 2 HP total"));

            first.Health = 0;
            Assert.That(world.Won, Is.False);
            second.Health = 0;
            Assert.That(world.Won, Is.True);
        }

        [Test]
        public void GoblinsKeepTheirWeaponsOnFirstSightAndTakeTurnsThrowing()
        {
            var world = RectangleCombat.CreateGolemPair(FighterClass.Barbarian, stunSeed: 1);
            world.Fighters[1].Health = world.Fighters[2].Health = 0;
            world.Player.X = 20;
            var spear = new RectangleFighter { Goblin = GoblinRole.Spear, X = 11, Y = RectangleCombat.Ground, Health = 6 };
            var axe = new RectangleFighter { Goblin = GoblinRole.Axe, X = 9, Y = RectangleCombat.Ground, Health = 6 };
            world.Fighters.Add(new RectangleFighter
                { Goblin = GoblinRole.Shield, X = 13, Y = RectangleCombat.Ground, Health = 8, Stun = 60 });
            world.Fighters.Add(spear);
            world.Fighters.Add(axe);

            world.PlanEnemies();
            Assert.That(spear.Move, Is.Not.EqualTo(CombatMove.ThrowWeapon));
            Assert.That(axe.Move, Is.Not.EqualTo(CombatMove.ThrowWeapon));
            spear.Move = axe.Move = CombatMove.None;
            spear.Stun = axe.Stun = 18;
            Advance(world, 17);
            var forecast = world.Copy();
            forecast.Fighters[4].Stun = forecast.Fighters[5].Stun = 0;
            Assert.That(forecast.CanStart(4, CombatMove.ThrowWeapon), Is.False);
            Assert.That(forecast.CanStart(5, CombatMove.ThrowWeapon), Is.False);

            world.Step();
            world.PlanEnemies();
            Assert.That(spear.Move, Is.EqualTo(CombatMove.ThrowWeapon));
            Assert.That(axe.Move, Is.Not.EqualTo(CombatMove.ThrowWeapon));
            Assert.That(world.CanStart(5, CombatMove.ThrowWeapon), Is.False);
        }

        [Test]
        public void ShieldFollowsTwelveFramesAfterPlayerMoveEvenWithMoreMovesQueued()
        {
            var world = RectangleCombat.CreateGolemPair(FighterClass.Barbarian, stunSeed: 1);
            world.Fighters[1].Health = world.Fighters[2].Health = 0;
            var shield = new RectangleFighter { Goblin = GoblinRole.Shield, X = 0.6f, Y = RectangleCombat.Ground, Health = 8 };
            world.Fighters.Add(shield);
            world.Fighters.Add(new RectangleFighter
                { Goblin = GoblinRole.Spear, X = 24, Y = RectangleCombat.Ground, Health = 6, Stun = 60 });
            world.Fighters.Add(new RectangleFighter
                { Goblin = GoblinRole.Axe, X = 26, Y = RectangleCombat.Ground, Health = 6, Stun = 60 });

            for (int i = 0; i < 5; i++)
            {
                world.Player.X = 8 + i;
                Assert.That(world.Start(0, CombatMove.Wait, 1, 0), Is.True);
                world.Step();
            }
            Advance(world, 7);
            world.PlanEnemies();
            Assert.That(world.Frame, Is.EqualTo(12));
            Assert.That(shield.Move, Is.EqualTo(CombatMove.None));

            var forecast = world.Copy();
            forecast.Step();
            forecast.PlanEnemies();
            Assert.That(forecast.Fighters[3].Move, Is.EqualTo(CombatMove.Move));
            Assert.That(shield.Move, Is.EqualTo(CombatMove.None));
            world.Step();
            world.PlanEnemies();
            Assert.That(world.Frame, Is.EqualTo(13));
            Assert.That(shield.Move, Is.EqualTo(CombatMove.Move));
        }

        [Test]
        public void TrailingGolemTriesToReestablishTheFlankWhenPlayerGetsPastBoth()
        {
            var world = RectangleCombat.CreateGolemPair(FighterClass.Barbarian, stunSeed: 1);
            var first = world.Fighters[1];
            var second = world.Fighters[2];
            first.X = world.Player.X + 1.8f;
            second.X = world.Player.X + 4.5f;
            second.Move = CombatMove.None;
            second.Cooldowns[(int)CombatMove.RaiseRock] = 10;

            world.PlanEnemies();

            Assert.That(first.Move, Is.EqualTo(CombatMove.Punch));
            Assert.That(second.Move, Is.EqualTo(CombatMove.Jump));
            Assert.That(second.Facing, Is.EqualTo(-1));
        }

        [Test]
        public void KickHasTwoRechargeFramesAfterRecovery()
        {
            var world = RectangleCombat.CreateBasic(FighterClass.Barbarian);
            world.Fighters[1].Stun = 100;
            Assert.That(world.Start(0, CombatMove.Kick, 1, 0), Is.True);
            Advance(world, 12);
            Assert.That(world.Player.IsReady, Is.True);
            Assert.That(world.Player.Cooldowns[(int)CombatMove.Kick], Is.EqualTo(2));
            Assert.That(world.CanStart(0, CombatMove.Kick), Is.False);
            Advance(world, 1);
            Assert.That(world.CanStart(0, CombatMove.Kick), Is.False);
            Advance(world, 1);
            Assert.That(world.CanStart(0, CombatMove.Kick), Is.True);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RaiseRockStrikesTheOriginalTileOnFrameEight(bool dodge)
        {
            var world = RectangleCombat.CreateBasic(FighterClass.Barbarian, golemEncounter: true);
            var golem = world.Fighters[1];
            golem.Move = CombatMove.None;
            golem.X = 17;
            world.Player.X = 8.5f;
            world.TacticalEnemies = true;
            world.PlanEnemies();
            Assert.That(golem.Move, Is.EqualTo(CombatMove.RaiseRock));
            if (dodge) world.Player.X += 2;

            Advance(world, 7);
            Assert.That(world.Player.Health, Is.EqualTo(world.Player.MaxHealth));
            Assert.That(golem.RockSpikeUntil, Is.Zero);
            world.Step();
            int damage = dodge ? 0 : RectangleCombat.Spec(golem, CombatMove.Punch).Damage;
            Assert.That(world.Player.Health, Is.EqualTo(world.Player.MaxHealth - damage));
            Assert.That(golem.IsReady, Is.True);
            Assert.That(golem.RockSpike.xMin, Is.EqualTo(8));
            Assert.That(golem.RockSpikeUntil, Is.EqualTo(world.Frame + 4));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void CoreLaserFiresForSixFramesAndHitsAtMostOnce(bool outOfRange)
        {
            var world = RectangleCombat.CreateBasic(FighterClass.Barbarian, golemEncounter: true);
            var golem = world.Fighters[1];
            golem.Move = CombatMove.None;
            golem.X = world.Player.X + 5;
            world.TacticalEnemies = true;
            world.PlanEnemies();
            Assert.That(golem.Move, Is.EqualTo(CombatMove.CoreLaser));
            if (outOfRange) world.Player.X -= 2;

            Advance(world, 14);
            Assert.That(world.Player.Health, Is.EqualTo(world.Player.MaxHealth));
            int damage = outOfRange ? 0 : RectangleCombat.Spec(golem, CombatMove.Heavy).Damage;
            for (int activeFrame = 0; activeFrame < 6; activeFrame++)
            {
                Advance(world, 1);
                Assert.That(golem.Move, Is.EqualTo(CombatMove.CoreLaser));
                Assert.That(world.Player.Health, Is.EqualTo(world.Player.MaxHealth - damage));
            }
            world.Step();
            Assert.That(golem.IsReady, Is.True);
        }

        [Test]
        public void CoreLaserTracksUntilTheFiringFrameAndThenLocks()
        {
            var world = RectangleCombat.CreateBasic(FighterClass.Barbarian, golemEncounter: true);
            var golem = world.Fighters[1];
            golem.Move = CombatMove.None;
            golem.X = world.Player.X + 5;
            Assert.That(world.Start(1, CombatMove.CoreLaser, -1, 0), Is.True);
            Advance(world, 13);
            Assert.That(golem.AimX, Is.LessThan(0));

            world.Player.X = golem.X + 4;
            world.Player.Y += 2;
            world.Step();
            Assert.That(golem.AimX, Is.GreaterThan(0));
            Assert.That(golem.AimY, Is.GreaterThan(0));
            Assert.That(world.Player.Health, Is.EqualTo(world.Player.MaxHealth));

            world.Player.X = golem.X - 4;
            world.Step();
            Assert.That(golem.AimX, Is.LessThan(0));
            Assert.That(world.Player.Health, Is.EqualTo(world.Player.MaxHealth - 6));
            float firingAimX = golem.AimX, firingAimY = golem.AimY;

            world.Player.X = golem.X + 4;
            world.Step();
            Assert.That(golem.AimX, Is.EqualTo(firingAimX));
            Assert.That(golem.AimY, Is.EqualTo(firingAimY));
            Assert.That(world.Player.Health, Is.EqualTo(world.Player.MaxHealth - 6));
        }

        [Test]
        public void HideChecksFacingOnEntryAndRevealsAfterSixCloseFrames()
        {
            var world = RectangleCombat.CreateBasic(FighterClass.Rogue, stunSeed: 1);
            var enemy = world.Fighters[1];
            enemy.Stun = 60;
            enemy.Facing = -1;
            Assert.That(world.CanStart(0, CombatMove.Hide), Is.False);
            enemy.Facing = 1;
            Assert.That(world.Start(0, CombatMove.Hide, 1, 0), Is.True);
            enemy.Facing = -1;
            Advance(world, 8);
            Assert.That(world.Player.IsHidden, Is.True);
            enemy.X = world.Player.X + 1.4f;
            Advance(world, 5);
            Assert.That(world.Player.IsHidden, Is.True);
            var forecast = world.Copy();
            forecast.Step();
            Assert.That(forecast.Player.IsHidden, Is.False);
            Assert.That(world.Player.IsHidden, Is.True);
            world.Step();
            Assert.That(world.Player.IsHidden, Is.False);
        }

        [Test]
        public void StabBreaksHideAndDealsSneakDamage()
        {
            var world = RectangleCombat.CreateBasic(FighterClass.Rogue, stunSeed: 1);
            var enemy = world.Fighters[1];
            enemy.Stun = 30;
            enemy.Facing = 1;
            Assert.That(world.Start(0, CombatMove.Hide, 1, 0), Is.True);
            Advance(world, 4);
            enemy.X = world.Player.X + 1.5f;
            float hp = enemy.Health;
            Assert.That(world.Start(0, CombatMove.Punch, 1, 0), Is.True);
            Assert.That(world.Player.IsHidden, Is.False);
            Advance(world, 3);
            Assert.That(hp - enemy.Health, Is.EqualTo(4.5f));
        }

        [Test]
        public void DodgeRollPassesThroughEnemyBodies()
        {
            var world = RectangleCombat.CreateBasic(FighterClass.Rogue, stunSeed: 1);
            var enemy = world.Fighters[1];
            enemy.X = world.Player.X + 1.5f;
            enemy.Stun = 30;
            Assert.That(world.Start(0, CombatMove.Dodge, 1, 0), Is.True);
            Advance(world, 9);
            Assert.That(world.Player.X, Is.GreaterThan(enemy.X + RectangleCombat.BodySpacing));
        }

        [Test]
        public void MiniShieldBlocksMovementAndBreaksAfterFiveDamage()
        {
            var world = RectangleCombat.CreateBasic(FighterClass.Rogue, stunSeed: 1);
            var enemy = world.Fighters[1];
            enemy.X = world.Player.X + 4;
            enemy.Stun = 30;
            float hp = world.Player.Health;
            Assert.That(world.Start(0, CombatMove.MiniShield, 1, 0, 0.55f, 12), Is.True);
            var shield = world.Player.MiniShieldBounds;
            enemy.VelocityX = -26;
            Advance(world, 4);
            Assert.That(enemy.X - enemy.HalfWidth, Is.EqualTo(shield.xMax).Within(0.01f));
            Assert.That(world.Player.IsReady, Is.True);

            var copy = world.Copy();
            foreach (int damage in new[] { 2, 3 })
            {
                world.Projectiles.Add(new RectangleProjectile
                {
                    Owner = 1, X = shield.xMax + 0.16f, Y = shield.center.y, VelocityX = -24,
                    Spec = new MoveSpec("Test arrow", 0, 1, damage: damage, projectile: true)
                });
                world.Step();
                Assert.That(world.Projectiles, Is.Empty);
                Assert.That(world.Player.Health, Is.EqualTo(hp));
            }
            Assert.That(world.Player.MiniShieldHealth, Is.Zero);
            Assert.That(copy.Player.MiniShieldHealth, Is.EqualTo(5));
            Assert.That(copy.Player.MiniShieldExpires, Is.EqualTo(12));
            enemy.VelocityX = -26;
            world.Step();
            Assert.That(enemy.X - enemy.HalfWidth, Is.LessThan(shield.xMax));
        }

        [Test]
        public void ArcanePushReflectsPhysicalShotsAndKeepsRepelledMeleeFromHitting()
        {
            var world = RectangleCombat.CreateBasic(FighterClass.Wizard, stunSeed: 1);
            var enemy = world.Fighters[1];
            enemy.X = world.Player.X + 1.4f;
            enemy.Facing = -1;
            enemy.Move = CombatMove.Punch;
            enemy.Elapsed = RectangleCombat.Spec(enemy, CombatMove.Punch).Startup - 3;
            float hp = world.Player.Health;
            Assert.That(world.Start(0, CombatMove.Block, 1, 0), Is.True);
            Advance(world, 3);
            Assert.That(enemy.VelocityX, Is.Positive);
            Assert.That(world.Player.Health, Is.EqualTo(hp));
            var shot = new RectangleProjectile
            {
                Owner = 1, X = world.Player.X + 1.9f, Y = world.Player.Y + 0.8f, VelocityX = -24,
                Spec = new MoveSpec("Test arrow", 0, 1, damage: 2, projectile: true)
            };
            world.Projectiles.Add(shot);
            world.Step();
            Assert.That(shot.Owner, Is.Zero);
            Assert.That(shot.VelocityX, Is.Positive);
            Assert.That(world.Player.Health, Is.EqualTo(hp));
        }

        [Test]
        public void ArcanePushDoesNotDisableCoreLaser()
        {
            var world = RectangleCombat.CreateBasic(FighterClass.Wizard, golemEncounter: true, stunSeed: 1);
            var golem = world.Fighters[1];
            golem.Move = CombatMove.None;
            golem.X = world.Player.X + 2.1f;
            Assert.That(world.Start(1, CombatMove.CoreLaser, -1, 0), Is.True);
            golem.Elapsed = RectangleCombat.Spec(golem, CombatMove.CoreLaser).Startup - 3;
            float hp = world.Player.Health;
            Assert.That(world.Start(0, CombatMove.Block, 1, 0), Is.True);
            Advance(world, 3);
            Assert.That(golem.VelocityX, Is.Positive);
            Assert.That(world.Player.Health, Is.LessThan(hp));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void DodgeOnlyEvadesPhysicalProjectiles(bool magical)
        {
            var world = RectangleCombat.CreateBasic(FighterClass.Rogue, stunSeed: 1);
            world.Fighters[1].Stun = 30;
            if (magical)
            {
                var golem = world.Fighters[1];
                golem.IsGolem = true;
                golem.Move = CombatMove.None;
                golem.Stun = 0;
                Assert.That(world.Start(1, CombatMove.CoreLaser, -1, 0), Is.True);
                golem.Elapsed = RectangleCombat.Spec(golem, CombatMove.CoreLaser).Startup - 1;
            }
            else
            {
                world.Projectiles.Add(new RectangleProjectile
                {
                    Owner = 1, X = world.Player.X + 1.2f, Y = world.Player.Y + 0.9f, VelocityX = -24,
                    Spec = new MoveSpec("Test projectile", 0, 1, damage: 3, projectile: true)
                });
            }
            float hp = world.Player.Health;
            Assert.That(world.Start(0, CombatMove.Dodge, 1, 0), Is.True);
            world.Step();
            Assert.That(world.Player.Health < hp, Is.EqualTo(magical));
        }

        [Test]
        public void TauntDrawsTheEnemyAwayFromTheActivePartner()
        {
            var world = RectangleCombat.CreateBasic(FighterClass.Barbarian, stunSeed: 1);
            const BindingFlags instance = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(RectangleCombat).GetMethod("AddPartner", instance).Invoke(world, new object[] { FighterClass.Wizard, null });
            var enemy = world.Fighters[1];
            var partner = world.Fighters[world.PartnerIndex];
            world.Player.X = 8;
            enemy.X = 15.8f;
            partner.X = 19;
            enemy.Move = CombatMove.Wait;
            enemy.Stun = 10;
            Assert.That(world.Start(0, CombatMove.Taunt, 1, 0), Is.True);
            Advance(world, 8);
            typeof(RectangleCombat).GetMethod("PassTurn", instance).Invoke(world, null);
            enemy.Move = CombatMove.None;
            enemy.Stun = 0;
            world.PlanEnemies();
            Assert.That(enemy.Facing, Is.EqualTo(-1));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void StompPushesGroundedEnemies(bool airborne)
        {
            var world = RectangleCombat.CreateBasic(FighterClass.Barbarian, stunSeed: 1);
            var enemy = world.Fighters[1];
            enemy.X = world.Player.X + 2;
            enemy.Stun = 30;
            if (airborne) enemy.Y += 5;
            Assert.That(world.Start(0, CombatMove.Stomp, 1, 0), Is.True);
            Advance(world, 8);
            Assert.That(enemy.VelocityX > 0, Is.EqualTo(!airborne));
        }

        [Test]
        public void JumpCanBeUsedInAirAfterRecharging()
        {
            var world = RectangleCombat.Create(FighterClass.Rogue);
            world.Start(0, CombatMove.Jump, 0, 1, 0.6f);
            for (int i = 0; i < 12; i++) world.Step();
            Assert.That(world.Player.IsReady, Is.True);
            Assert.That(world.Player.IsGrounded, Is.False);
            Assert.That(world.CanStart(0, CombatMove.Jump), Is.False);
            for (int i = 0; i < 4; i++) world.Step();
            Assert.That(world.Player.IsGrounded, Is.False);
            Assert.That(world.CanStart(0, CombatMove.Jump), Is.True);
        }

        [Test]
        public void MovementAimAndPowerDriveBothPreviewAndCommittedMotion(
            [Values(CombatMove.Dash, CombatMove.Jump, CombatMove.DashKick)] CombatMove move,
            [Values(45, 90, 135, 225, 270, 315)] int degrees)
        {
            var world = RectangleCombat.CreateBasic(FighterClass.Barbarian);
            world.HazardsEnabled = false;
            world.Player.X = 15f;
            world.Player.Y = RectangleCombat.Ground + 8f;
            world.Fighters[1].X = 29f;
            world.Fighters[1].Stun = 100;
            double radians = degrees * System.Math.PI / 180;
            float x = (float)System.Math.Cos(radians), y = (float)System.Math.Sin(radians);
            var low = RectanglePlan.Create(world, move, x, y, RectangleCombat.LegacyMovementPower).Frames[0].Player;
            var plan = RectanglePlan.Create(world, move, x, y, 1f);
            var full = plan.Frames[0].Player;

            if (System.Math.Abs(x) > 0.01f)
                Assert.That((full.X - world.Player.X) * x, Is.GreaterThan(0f));
            else Assert.That(full.X, Is.EqualTo(world.Player.X).Within(0.0001f));
            Assert.That((full.Y - world.Player.Y) * y, Is.GreaterThan(0f));
            Assert.That(System.Math.Abs(full.VelocityY), Is.GreaterThan(System.Math.Abs(low.VelocityY) * 2f));
            Assert.That(world.Start(0, move, x, y, 1f), Is.True);
            foreach (var frame in plan.Frames)
            {
                Advance(world, 1);
                Assert.That(world.Player.X, Is.EqualTo(frame.Player.X));
                Assert.That(world.Player.Y, Is.EqualTo(frame.Player.Y));
            }
        }

        [Test]
        public void SameFrameHitsTradeAndDeadPlayerCannotActOrAdvanceWorld()
        {
            var world = RectangleCombat.Create(FighterClass.Barbarian);
            world.Player.Health = 2; world.Fighters[1].Health = 2;
            world.Fighters[1].Move = CombatMove.Punch; world.Fighters[1].Elapsed = 0;
            world.Start(0, CombatMove.Punch, 1, 0);
            for (int i = 0; i < 4; i++) world.Step();
            Assert.That(world.Player.Health, Is.Zero);
            Assert.That(world.Fighters[1].Health, Is.Zero);
            Assert.That(world.Lost, Is.True);
            Assert.That(world.Start(0, CombatMove.Punch, 1, 0), Is.False);
            int frame = world.Frame;
            world.Step();
            Assert.That(world.Frame, Is.EqualTo(frame));
        }
    }
}
