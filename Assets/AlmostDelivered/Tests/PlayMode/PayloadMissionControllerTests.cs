using System.Linq;
using AlmostDelivered.Combat;
using AlmostDelivered.Frontend;
using AlmostDelivered.Gameplay.Payload;
using AlmostDelivered.MapGeneration;
using NUnit.Framework;
using UnityEngine;

namespace AlmostDelivered.Tests.PlayMode
{
    public sealed class PayloadMissionControllerTests
    {
        private GameObject root;
        private GameObject player;
        private GameObject payload;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("Payload controller test");
            player = Actor("Player", CombatTeamId.Player);
            payload = new GameObject("Payload");
            player.transform.SetParent(root.transform, false);
            payload.transform.SetParent(root.transform, false);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(root);
        }

        [Test]
        public void AuthorityInitializesRoutePayloadAndMapFromSameSeed()
        {
            var map = new GameObject("Map").AddComponent<MissionMapGenerator>();
            map.transform.SetParent(root.transform, false);
            var controller = NewController();

            controller.Configure(true, 4711, Bounds(), player.transform, payload.transform, map, null, 10f, 0f, 4.5f);

            Assert.That(controller.IsAuthority, Is.True);
            Assert.That(controller.RoutePlan.Points, Is.EqualTo(PayloadRoutePlanner.Generate(4711, Bounds(), 5, 3f).Points));
            Assert.That(payload.transform.position, Is.EqualTo(controller.RoutePlan.Points[0]));
            Assert.That(map.LastSeed, Is.EqualTo(4711));
        }

        [Test]
        public void LivingPlayerEscortsAndLivingEnemyContests()
        {
            var controller = NewController();
            controller.Configure(true, 12, Bounds(), player.transform, payload.transform, null, null, 10f, 0f, 4.5f);
            player.transform.position = payload.transform.position;
            Physics.SyncTransforms();

            controller.Tick(1f);
            Assert.That(controller.Snapshot.RouteDistance, Is.EqualTo(10f));
            Assert.That(payload.transform.position, Is.EqualTo(controller.RoutePlan.EvaluateDistance(10f)));
            Assert.That(Vector3.Angle(payload.transform.forward, controller.RoutePlan.EvaluateDirection(10f)),
                Is.LessThan(.1f));

            player.transform.position = payload.transform.position;
            var enemy = Actor("Enemy", CombatTeamId.Enemy);
            enemy.transform.SetParent(root.transform, false);
            enemy.transform.position = payload.transform.position;
            Physics.SyncTransforms();
            controller.Tick(1f);

            Assert.That(controller.Snapshot.RouteDistance, Is.EqualTo(10f));
            enemy.GetComponent<ActorHealth>().ApplyDamage(1000f);
            controller.Tick(1f);
            Assert.That(controller.Snapshot.RouteDistance, Is.EqualTo(20f));
        }

        [Test]
        public void NearbyEscortUsesHighestAccountsTraitWithoutStacking()
        {
            var lowProgress = new PlayerTraitProgress { level = 2 };
            lowProgress.TryInvest("escort.lead");
            var firstProfile = player.AddComponent<PlayerTraitProfile>();
            firstProfile.BindRemoteAccount("account-a", lowProgress);
            var teammate = Actor("Teammate", CombatTeamId.Player);
            teammate.transform.SetParent(root.transform, false);
            var highProgress = new PlayerTraitProgress { level = 5 };
            for (var i = 0; i < 5; i++) highProgress.TryInvest("escort.lead");
            var secondProfile = teammate.AddComponent<PlayerTraitProfile>();
            secondProfile.BindRemoteAccount("account-b", highProgress);
            var controller = NewController();
            controller.Configure(true, 12, Bounds(), player.transform, payload.transform, null, null,
                10f, 0f, 4.5f);
            controller.RegisterEscortPlayer(firstProfile);
            controller.RegisterEscortPlayer(secondProfile);
            player.transform.position = payload.transform.position;
            teammate.transform.position = payload.transform.position + Vector3.right * 10f;
            Physics.SyncTransforms();

            controller.Tick(1f);
            Assert.That(controller.Snapshot.RouteDistance, Is.EqualTo(11.2f).Within(.001f));

            player.transform.position = payload.transform.position;
            teammate.transform.position = payload.transform.position;
            Physics.SyncTransforms();
            controller.Tick(1f);
            Assert.That(controller.Snapshot.RouteDistance, Is.EqualTo(24f).Within(.001f));
        }

        [Test]
        public void FirstCargoSectionBreakSwitchesToHealthySection()
        {
            var integrity = payload.AddComponent<CargoIntegrity>();
            var controller = NewController();
            controller.Configure(true, 12, Bounds(), player.transform, payload.transform, null, null, 10f, 0f, 4.5f);
            player.transform.position = payload.transform.position;
            Physics.SyncTransforms();
            controller.Tick(1f);
            var stoppedAt = controller.Snapshot.RouteDistance;

            integrity.ApplyDamage(integrity.MaximumHealth);
            Assert.That(integrity.IsBroken, Is.False);
            Assert.That(integrity.CurrentHealth, Is.EqualTo(integrity.MaximumHealth));
            Assert.That(controller.Snapshot.CargoDestructions, Is.EqualTo(1));
            player.transform.position = payload.transform.position;
            Physics.SyncTransforms();
            controller.Tick(1f);
            Assert.That(controller.Snapshot.RouteDistance, Is.GreaterThan(stoppedAt));
        }

        [Test]
        public void ThirdDistinctCargoDestructionStartsEvacuationAndPreventsRepair()
        {
            var integrity = payload.AddComponent<CargoIntegrity>();
            var controller = NewController();
            controller.Configure(true, 12, Bounds(), player.transform, payload.transform,
                null, null, 10f, 0f, 4.5f);
            player.transform.position = payload.transform.position;
            Physics.SyncTransforms();

            for (var loss = 1; loss <= 3; loss++)
            {
                integrity.ApplyDamage(integrity.MaximumHealth);
                integrity.ApplyDamage(10f);
                Assert.That(controller.Snapshot.CargoDestructions, Is.EqualTo(loss));
                Assert.That(controller.Snapshot.CargoStocksRemaining, Is.EqualTo(3 - loss));
                if (loss < 3)
                {
                    Assert.That(controller.Snapshot.Phase, Is.Not.EqualTo(PayloadMissionPhase.Failed));
                    player.transform.position = payload.transform.position;
                    Physics.SyncTransforms();
                    controller.Tick(2f, true);
                    Assert.That(integrity.IsBroken, Is.False);
                }
            }

            Assert.That(controller.Snapshot.Phase, Is.EqualTo(PayloadMissionPhase.EvacuationTravel));
            var healthAtFailure = integrity.CurrentHealth;
            controller.Tick(10f, true);
            Assert.That(integrity.CurrentHealth, Is.EqualTo(healthAtFailure));
            Assert.That(controller.AddFuel(10f), Is.Zero);
        }

        [Test]
        public void CargoInteractionMatchesTheVisibleFourPointFiveMeterRing()
        {
            var integrity = payload.AddComponent<CargoIntegrity>();
            var controller = NewController();
            controller.Configure(true, 15, Bounds(), player.transform, payload.transform,
                null, null, 10f, 0f, 4.5f, requireCargoRecovery: true,
                recoveryGuardCount: 0, cargoActivationDuration: 3f, preplacedSentryCount: 0);
            var activationViewObject = new GameObject("Activation View");
            activationViewObject.transform.SetParent(root.transform, false);
            var activationView = activationViewObject.AddComponent<PayloadActivationView>();
            activationView.Configure(controller, null);
            var activationRing = activationView.GetComponent<LineRenderer>();
            Assert.That(new Vector2(activationRing.GetPosition(0).x, activationRing.GetPosition(0).z).magnitude,
                Is.EqualTo(4.5f).Within(.01f));
            var escortViewObject = new GameObject("Escort View");
            escortViewObject.transform.SetParent(root.transform, false);
            var escortView = escortViewObject.AddComponent<PayloadEscortRadiusView>();
            escortView.Configure(controller, controller.CargoInteractionRadius, null);

            player.transform.position = payload.transform.position + Vector3.right * 4.4f;
            Physics.SyncTransforms();
            controller.Tick(0f);
            Assert.That(controller.Snapshot.Phase, Is.EqualTo(PayloadMissionPhase.Recovering));
            Assert.That(escortView.GetComponent<LineRenderer>().enabled, Is.True);
            Assert.That(controller.CanInteractWithCargo, Is.True);
            controller.Tick(0f, true);
            Assert.That(controller.Snapshot.Phase, Is.EqualTo(PayloadMissionPhase.Activating));

            player.transform.position = payload.transform.position + Vector3.right * 4.6f;
            Physics.SyncTransforms();
            Assert.That(controller.CanInteractWithCargo, Is.False);
            controller.Tick(1f, true);
            Assert.That(controller.Snapshot.PlayersInRange, Is.Zero);
            Assert.That(controller.Snapshot.ActivationProgress, Is.Zero);

            player.transform.position = payload.transform.position + Vector3.right * 4.4f;
            Physics.SyncTransforms();
            controller.Tick(3f, true);
            Assert.That(controller.Snapshot.Phase, Is.EqualTo(PayloadMissionPhase.Escorting));

            integrity.ApplyDamage(integrity.MaximumHealth);
            player.transform.position = payload.transform.position + Vector3.right * 4.6f;
            Physics.SyncTransforms();
            controller.Tick(1f, true);
            Assert.That(integrity.CurrentHealth, Is.EqualTo(integrity.MaximumHealth));
            Assert.That(controller.Snapshot.CargoDestructions, Is.EqualTo(1));
            player.transform.position = payload.transform.position + Vector3.right * 4.4f;
            Physics.SyncTransforms();
            controller.Tick(1f, true);
            Assert.That(integrity.CurrentHealth, Is.EqualTo(integrity.MaximumHealth));
        }

        [Test]
        public void RecoveryMissionSpawnsCargoGuardsAndStartsOnlyAfterTheyAreCleared()
        {
            var spawner = CreateSpawner(713);
            var controller = NewController();
            controller.Configure(
                true,
                713,
                Bounds(),
                player.transform,
                payload.transform,
                null,
                spawner,
                10f,
                0f,
                4.5f,
                5,
                3f,
                true,
                6);

            Assert.That(controller.RequiresCargoRecovery, Is.True);
            Assert.That(controller.Snapshot.Phase, Is.EqualTo(PayloadMissionPhase.Recovering));
            Assert.That(controller.Snapshot.RemainingEnemyCount, Is.EqualTo(6));
            Assert.That(spawner.ActiveCount, Is.EqualTo(14));
            Assert.That(spawner.LivingEnemies.Count(enemy => enemy.WaveId == PayloadWaveSpawner.RecoveryWaveId), Is.EqualTo(6));
            Assert.That(spawner.LivingEnemies.Count(enemy => enemy.WaveId == PayloadWaveSpawner.PreplacedSentryWaveId), Is.EqualTo(8));
            Assert.That(spawner.LivingEnemies.Any(enemy => enemy.Definition.Archetype == MissionMobArchetype.CommanderBoss), Is.False);
            Assert.That(spawner.LivingEnemies.All(enemy => enemy.HasGuardPost), Is.True);
            Assert.That(spawner.LivingEnemies
                .Where(enemy => enemy.WaveId == PayloadWaveSpawner.RecoveryWaveId)
                .All(enemy => Vector3.Distance(enemy.transform.position, payload.transform.position) <= 9f), Is.True);
            Assert.That(spawner.LivingEnemies
                .Where(enemy => enemy.WaveId == PayloadWaveSpawner.PreplacedSentryWaveId)
                .Any(enemy => Vector3.Distance(enemy.transform.position, payload.transform.position) > 10f), Is.True);

            var sentry = spawner.LivingEnemies.First();
            var sentryPosition = sentry.transform.position;
            player.transform.position = payload.transform.position + Vector3.forward * 30f;
            sentry.Tick(0f, 1f);
            Assert.That(
                Vector2.Distance(
                    new Vector2(sentry.transform.position.x, sentry.transform.position.z),
                    new Vector2(sentryPosition.x, sentryPosition.z)),
                Is.LessThan(.01f));

            player.transform.position = payload.transform.position + Vector3.forward * 15f;
            foreach (var enemy in spawner.LivingEnemies
                         .Where(enemy => enemy.WaveId == PayloadWaveSpawner.RecoveryWaveId)
                         .ToArray())
            {
                enemy.GetComponent<ActorHealth>().ApplyDamage(10000f);
            }

            controller.Tick(0f);
            Assert.That(controller.Snapshot.Phase, Is.EqualTo(PayloadMissionPhase.Recovering));
            Assert.That(controller.Snapshot.RemainingEnemyCount, Is.Zero);

            player.transform.position = payload.transform.position;
            Physics.SyncTransforms();
            controller.Tick(0f);
            Assert.That(controller.Snapshot.Phase, Is.EqualTo(PayloadMissionPhase.Recovering));
            Assert.That(spawner.ActiveCount, Is.EqualTo(8));

            controller.Tick(0f, true);
            Assert.That(controller.Snapshot.Phase, Is.EqualTo(PayloadMissionPhase.Activating));
            Assert.That(controller.HasActivatedCargo, Is.False);
            Assert.That(spawner.ActiveCount, Is.EqualTo(8));

            controller.Tick(8f);
            Assert.That(controller.Snapshot.Phase, Is.EqualTo(PayloadMissionPhase.Activating));
            Assert.That(spawner.ActiveCount, Is.EqualTo(8),
                "Periodic and startup response enemies must wait until cargo activation finishes.");

            controller.Tick(1.5f, true);
            Assert.That(controller.Snapshot.Phase, Is.EqualTo(PayloadMissionPhase.Activating));
            Assert.That(controller.Snapshot.ActivationProgress, Is.EqualTo(.5f).Within(.001f));
            Assert.That(spawner.ActiveCount, Is.EqualTo(8));

            controller.Tick(1.5f, true);
            Assert.That(controller.Snapshot.Phase, Is.EqualTo(PayloadMissionPhase.Escorting));
            Assert.That(controller.HasActivatedCargo, Is.True);
            Assert.That(spawner.LivingEnemies.Count(enemy => enemy.WaveId == PayloadWaveSpawner.ActivationWaveId(0)), Is.EqualTo(3));
            Assert.That(spawner.ActiveCount, Is.EqualTo(11));
        }

        [Test]
        public void WaveStartAndEnemyDeathsAdvanceCheckpointDefense()
        {
            var projectile = new GameObject("Projectile", typeof(CombatProjectile));
            projectile.transform.SetParent(root.transform, false);
            projectile.SetActive(false);
            var anchors = Enumerable.Range(0, 4).Select(index =>
            {
                var anchor = new GameObject($"Anchor {index}").transform;
                anchor.SetParent(root.transform, false);
                return anchor;
            }).ToArray();
            var spawnerObject = new GameObject("Spawner");
            spawnerObject.transform.SetParent(root.transform, false);
            var spawner = spawnerObject.AddComponent<PayloadWaveSpawner>();
            spawner.Configure(player.transform, projectile, null, null, null, null, null, anchors, 55, 18);
            var controller = NewController();
            controller.Configure(true, 55, Bounds(), player.transform, payload.transform, null, spawner, 1000f, 0f, 4.5f);
            player.transform.position = payload.transform.position;
            Physics.SyncTransforms();

            controller.Tick(1f);

            Assert.That(controller.Snapshot.Phase, Is.EqualTo(PayloadMissionPhase.CheckpointDefense));
            Assert.That(controller.Snapshot.RemainingEnemyCount, Is.EqualTo(10));
            Assert.That(spawner.ActiveCount, Is.EqualTo(10));

            foreach (var enemy in spawner.LivingEnemies.ToArray())
            {
                enemy.GetComponent<ActorHealth>().ApplyDamage(10000f);
            }

            Assert.That(controller.Snapshot.Phase, Is.EqualTo(PayloadMissionPhase.Escorting));
            Assert.That(controller.Snapshot.NextCheckpointIndex, Is.EqualTo(1));
        }

        [Test]
        public void RelayChoicePausesCargoAndOverdriveSpeedsTheNextLeg()
        {
            var controller = ReachFirstRelayChoice(out var spawner);
            var stoppedAt = controller.Snapshot.RouteDistance;

            Assert.That(controller.Snapshot.IsRelayChoicePending, Is.True);
            Assert.That(controller.Snapshot.ActiveRouteOptionId, Is.Null);
            player.transform.position = payload.transform.position;
            Physics.SyncTransforms();
            controller.Tick(1f);
            Assert.That(controller.Snapshot.RouteDistance, Is.EqualTo(stoppedAt));
            Assert.That(controller.ChooseRelayOption("missing-option"), Is.False);

            Assert.That(controller.ChooseRelayOption("overdrive"), Is.True);
            Assert.That(controller.Snapshot.IsRelayChoicePending, Is.False);
            Assert.That(controller.Snapshot.ActiveRouteOptionId, Is.EqualTo("overdrive"));
            controller.Tick(.01f);
            Assert.That(controller.Snapshot.RouteDistance - stoppedAt, Is.EqualTo(1.5f).Within(.01f));
            player.transform.position = payload.transform.position + Vector3.forward * 40f;
            Physics.SyncTransforms();
            controller.Tick(8f);
            Assert.That(spawner.LivingEnemies.Count(mob => mob.WaveId < 0), Is.InRange(5, 8));
        }

        [Test]
        public void PartyRelaySignalPausesBeforeTheLocalCheckpointFinishes()
        {
            var originalScale = Time.timeScale;
            try
            {
                var controller = NewController();
                controller.Configure(true, 481, Bounds(), player.transform, payload.transform,
                    null, null, 10f, 0f, 4.5f, enableRelayChoices: true);
                controller.OpenPartyRelayChoice(1);
                Assert.That(controller.IsRelayChoicePending, Is.True);
                Assert.That(Time.timeScale, Is.Zero);
                controller.ApplyPartyRelayChoice(1, "overdrive");
                Assert.That(controller.IsRelayChoicePending, Is.False);
                Assert.That(Time.timeScale, Is.EqualTo(originalScale));
            }
            finally { Time.timeScale = originalScale; }
        }

        [Test]
        public void RelayChoicePausesImmediatelyUntilTheChoiceIsApplied()
        {
            var originalScale = Time.timeScale;
            var otherPauseOwner = new object();
            try
            {
                var controller = ReachFirstRelayChoice(out _);
                Assert.That(controller.IsRelayChoicePending, Is.True);
                Assert.That(Time.timeScale, Is.Zero);

                AlmostDelivered.Gameplay.MissionSimulationPause.Acquire(otherPauseOwner);
                Assert.That(controller.ChooseRelayOption("overdrive"), Is.True);
                Assert.That(Time.timeScale, Is.Zero,
                    "Another open menu must keep the simulation paused.");
                AlmostDelivered.Gameplay.MissionSimulationPause.Release(otherPauseOwner);
                Assert.That(Time.timeScale, Is.EqualTo(originalScale));
            }
            finally
            {
                AlmostDelivered.Gameplay.MissionSimulationPause.Release(otherPauseOwner);
                Time.timeScale = originalScale;
            }
        }

        [Test]
        public void AutoRepairRestoresCargoAndForcesCargoSaboteurInTravelGroup()
        {
            var integrity = payload.AddComponent<CargoIntegrity>();
            var controller = ReachFirstRelayChoice(out var spawner);
            integrity.ApplyDamage(40f);
            Assert.That(controller.ChooseRelayOption("auto-repair"), Is.True);
            player.transform.position = payload.transform.position + Vector3.forward * 40f;
            Physics.SyncTransforms();
            controller.Tick(1f);
            Assert.That(integrity.CurrentHealth, Is.EqualTo(integrity.MaximumHealth - 35f).Within(.01f));
            controller.Tick(8f);
            Assert.That(spawner.LivingEnemies.Any(enemy => enemy.WaveId < 0 &&
                enemy.Definition.Archetype == MissionMobArchetype.CargoSaboteur), Is.True);
        }

        [Test]
        public void ShockGridStrengthensNewEnemiesAndDamagesThoseNearCargo()
        {
            var controller = ReachFirstRelayChoice(out var spawner);
            Assert.That(controller.ChooseRelayOption("shock-grid"), Is.True);
            Assert.That(spawner.EnemyHealthMultiplier, Is.EqualTo(1.25f));
            Assert.That(spawner.SpawnTravelGroup(
                new PayloadEscortEncounter(1, 3, PayloadAssaultPattern.LeftAmbush),
                payload.transform.position, Vector3.forward, Bounds(), 4.5f), Is.True);
            var enemy = spawner.LivingEnemies.First(mob => mob.WaveId == -2);
            Assert.That(enemy.Definition.MaxHealth,
                Is.EqualTo(MissionMobDefinition.For(enemy.Definition.Archetype).MaxHealth * 1.25f).Within(.01f));
            enemy.transform.position = payload.transform.position + Vector3.forward * 2f;
            player.transform.position = payload.transform.position + Vector3.forward * 40f;
            Physics.SyncTransforms();
            var before = enemy.GetComponent<ActorHealth>().CurrentHealth;
            controller.Tick(3f);
            Assert.That(enemy.GetComponent<ActorHealth>().CurrentHealth, Is.EqualTo(before - 12f).Within(.01f));
        }

        [Test]
        public void NewRouteOptionCanCombineEffectsWithoutAddingControllerBranches()
        {
            var custom = new RelayRouteOptionDefinition
            {
                id = "risky-repair", title = "위험한 수리",
                benefit = "화물 회복과 가속", drawback = "적 추가와 체력 증가",
                escortSpeedMultiplier = 1.2f,
                cargoRepairPerSecond = 3f,
                extraTravelEnemies = 1,
                enemyHealthMultiplier = 1.1f
            };
            var integrity = payload.AddComponent<CargoIntegrity>();
            var controller = ReachFirstRelayChoice(out var spawner, new[] { custom });
            Assert.That(controller.RouteOptions.Count, Is.EqualTo(1));
            integrity.ApplyDamage(20f);
            Assert.That(controller.ChooseRelayOption("risky-repair"), Is.True);
            Assert.That(controller.Snapshot.ActiveRouteOptionId, Is.EqualTo(custom.id));
            Assert.That(spawner.EnemyHealthMultiplier, Is.EqualTo(1.1f));
            player.transform.position = payload.transform.position + Vector3.forward * 40f;
            Physics.SyncTransforms();
            controller.Tick(1f);
            Assert.That(integrity.CurrentHealth, Is.EqualTo(integrity.MaximumHealth - 17f).Within(.01f));
        }

        private PayloadMissionController ReachFirstRelayChoice(
            out PayloadWaveSpawner spawner, RelayRouteOptionDefinition[] options = null)
        {
            spawner = CreateSpawner(801);
            var controller = NewController();
            if (options != null) controller.SetRouteOptions(options);
            controller.Configure(true, 801, Bounds(), player.transform, payload.transform,
                null, spawner, 100f, 0f, 4.5f, enableRelayChoices: true);
            player.transform.position = payload.transform.position;
            Physics.SyncTransforms();
            controller.Tick(1f);
            Assert.That(controller.Snapshot.Phase, Is.EqualTo(PayloadMissionPhase.CheckpointDefense));
            foreach (var enemy in spawner.LivingEnemies.Where(mob => mob.WaveId > 0).ToArray())
                enemy.GetComponent<ActorHealth>().ApplyDamage(10000f);
            Assert.That(controller.Snapshot.Phase, Is.EqualTo(PayloadMissionPhase.Escorting));
            Assert.That(controller.Snapshot.IsRelayChoicePending, Is.True);
            return controller;
        }

        [Test]
        public void ReplicaDoesNotTickAndOnlyAppliesSnapshots()
        {
            var controller = NewController();
            controller.Configure(false, 91, Bounds(), player.transform, payload.transform, null, null, 10f, 0f, 4.5f);
            var applied = new PayloadMissionSnapshot(
                PayloadMissionPhase.Escorting, 12f, 20f, 20f / controller.RoutePlan.TotalLength,
                0, -1, 0, 1, 0, true, false);

            controller.Tick(5f);
            Assert.That(controller.Snapshot.RouteDistance, Is.EqualTo(0f));
            Assert.That(controller.ApplySnapshot(applied), Is.True);
            Assert.That(controller.Snapshot, Is.EqualTo(applied));
            Assert.That(payload.transform.position, Is.EqualTo(controller.RoutePlan.EvaluateDistance(20f)));
        }

        [Test]
        public void ReplicaAppliesAuthoritativeCargoIntegrity()
        {
            var integrity = payload.AddComponent<CargoIntegrity>();
            var controller = NewController();
            controller.Configure(false, 91, Bounds(), player.transform, payload.transform, null, null, 10f, 0f, 4.5f);
            var applied = new PayloadMissionSnapshot(
                PayloadMissionPhase.Escorting, 12f, 20f, 20f / controller.RoutePlan.TotalLength,
                0, -1, 0, 1, 0, false, false, 1f, false, 0f, 200f, true);

            Assert.That(controller.ApplySnapshot(applied), Is.True);
            Assert.That(integrity.CurrentHealth, Is.Zero);
            Assert.That(integrity.IsBroken, Is.True);
        }

        [Test]
        public void AuthorityRejectsReplicaSnapshotMutation()
        {
            var controller = NewController();
            controller.Configure(true, 92, Bounds(), player.transform, payload.transform, null, null, 10f, 0f, 4.5f);
            var before = controller.Snapshot;

            Assert.That(controller.ApplySnapshot(new PayloadMissionSnapshot(
                PayloadMissionPhase.Completed, 99f, 99f, 1f, 3, -1, 0, 0, 0, false, false)), Is.False);
            Assert.That(controller.Snapshot, Is.EqualTo(before));
        }

        [Test]
        public void MissingActorDependenciesRemainStationaryWithoutThrowing()
        {
            var controller = NewController();

            Assert.DoesNotThrow(() => controller.Configure(true, 5, Bounds(), null, null, null, null, 10f, 0f, 4.5f));
            Assert.DoesNotThrow(() => controller.Tick(5f));
            Assert.That(controller.Snapshot.RouteDistance, Is.EqualTo(0f));
        }

        [Test]
        public void AuthoritySpawnsTravelEnemiesBeforeFirstCheckpoint()
        {
            var spawner = CreateSpawner(601);
            var controller = NewController();
            controller.Configure(true, 601, Bounds(), player.transform, payload.transform, null, spawner, .1f, 0f, 4.5f);
            player.transform.position = payload.transform.position;
            Physics.SyncTransforms();

            controller.Tick(0f);
            controller.Tick(8f);

            Assert.That(controller.Snapshot.Phase, Is.EqualTo(PayloadMissionPhase.Escorting));
            Assert.That(controller.Snapshot.NextCheckpointIndex, Is.Zero);
            Assert.That(spawner.ActiveCount, Is.InRange(3, 6));
            Assert.That(spawner.LivingEnemies.All(enemy => enemy.EnemyId < 0), Is.True);
        }

        [Test]
        public void ReplicaNeverRunsEscortDirector()
        {
            var spawner = CreateSpawner(602);
            var controller = NewController();
            controller.Configure(false, 602, Bounds(), player.transform, payload.transform, null, spawner, .1f, 0f, 4.5f);
            controller.ApplySnapshot(new PayloadMissionSnapshot(
                PayloadMissionPhase.Escorting, 0f, 0f, 0f, 0, -1, 0, 1, 0, true, false));

            controller.Tick(1000f);

            Assert.That(spawner.ActiveCount, Is.Zero);
            Assert.That(spawner.PendingCount, Is.Zero);
        }

        [Test]
        public void BlockedTravelEncounterIsRetriedUntilItCanSpawnSafely()
        {
            var cameraObject = new GameObject("Blocking Main Camera", typeof(Camera));
            cameraObject.transform.SetParent(root.transform, false);
            cameraObject.tag = "MainCamera";
            cameraObject.transform.position = new Vector3(0f, 50f, 0f);
            cameraObject.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var camera = cameraObject.GetComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 1000f;
            var spawner = CreateSpawner(604);
            var controller = NewController();
            controller.Configure(true, 604, Bounds(), player.transform, payload.transform, null, spawner, .1f, 0f, 4.5f);
            player.transform.position = payload.transform.position;
            Physics.SyncTransforms();

            controller.Tick(0f);
            controller.Tick(8f);

            Assert.That(spawner.ActiveCount, Is.Zero);
            Assert.That(controller.HasPendingEscortEncounter, Is.True);

            camera.enabled = false;
            cameraObject.tag = "Untagged";
            controller.Tick(0f);

            Assert.That(spawner.ActiveCount, Is.InRange(3, 6));
            Assert.That(controller.HasPendingEscortEncounter, Is.False);
        }

        [Test]
        public void CheckpointRegistrationIgnoresTravelEnemyIds()
        {
            var spawner = CreateSpawner(603);
            var controller = NewController();
            controller.Configure(true, 603, Bounds(), player.transform, payload.transform, null, spawner, .1f, 0f, 4.5f);
            player.transform.position = payload.transform.position;
            Physics.SyncTransforms();
            controller.Tick(0f);
            controller.Tick(8f);
            var travelEnemy = spawner.LivingEnemies.First(enemy => enemy.EnemyId < 0);

            player.transform.position = payload.transform.position;
            Physics.SyncTransforms();
            controller.Tick(1000f);
            Assert.That(controller.Snapshot.Phase, Is.EqualTo(PayloadMissionPhase.CheckpointDefense));
            Assert.That(controller.Snapshot.RemainingEnemyCount, Is.EqualTo(10));

            travelEnemy.GetComponent<ActorHealth>().ApplyDamage(10000f);

            Assert.That(controller.Snapshot.RemainingEnemyCount, Is.EqualTo(10));
            Assert.That(controller.Snapshot.Phase, Is.EqualTo(PayloadMissionPhase.CheckpointDefense));
        }

        [Test]
        public void RouteViewBuildsPolylineAndThreeCheckpointMarkers()
        {
            var route = PayloadRoutePlanner.Generate(8, Bounds(), 5, 3f);
            var viewObject = new GameObject("Route View");
            viewObject.transform.SetParent(root.transform, false);
            var view = viewObject.AddComponent<PayloadRouteView>();

            view.Configure(route, null);

            Assert.That(view.GetComponent<LineRenderer>().positionCount, Is.EqualTo(route.Points.Count));
            Assert.That(view.CheckpointMarkers, Has.Count.EqualTo(4));
        }

        private PayloadMissionController NewController()
        {
            var controllerObject = new GameObject("Mission Controller");
            controllerObject.transform.SetParent(root.transform, false);
            return controllerObject.AddComponent<PayloadMissionController>();
        }

        private PayloadWaveSpawner CreateSpawner(int seed)
        {
            var projectile = new GameObject("Projectile", typeof(CombatProjectile));
            projectile.transform.SetParent(root.transform, false);
            projectile.SetActive(false);
            var anchors = Enumerable.Range(0, 4).Select(index =>
            {
                var anchor = new GameObject($"Anchor {index}").transform;
                anchor.SetParent(root.transform, false);
                anchor.position = new Vector3(index * 4f, 0f, index * 6f);
                return anchor;
            }).ToArray();
            var spawnerObject = new GameObject("Spawner");
            spawnerObject.transform.SetParent(root.transform, false);
            var spawner = spawnerObject.AddComponent<PayloadWaveSpawner>();
            spawner.Configure(player.transform, projectile, null, null, null, null, null, anchors, seed, 18);
            return spawner;
        }

        private static GameObject Actor(string name, CombatTeamId team)
        {
            var actor = new GameObject(name);
            actor.AddComponent<CapsuleCollider>();
            actor.AddComponent<ActorHealth>();
            actor.AddComponent<CombatTeam>().Team = team;
            return actor;
        }

        private static Rect Bounds()
        {
            return new Rect(-28f, -50f, 56f, 100f);
        }
    }
}
