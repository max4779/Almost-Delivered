using System.Collections;
using AlmostDelivered.Combat;
using AlmostDelivered.Gameplay;
using AlmostDelivered.Gameplay.Payload;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AlmostDelivered.Tests.PlayMode
{
    public sealed class MissionMobControllerTests
    {
        private GameObject target;
        private GameObject mob;
        private GameObject projectileTemplate;
        private GameObject floor;

        [SetUp]
        public void SetUp()
        {
            target = Actor("Target", CombatTeamId.Player, new Vector3(0f, 0f, 10f));
            mob = Actor("Mob", CombatTeamId.Enemy, Vector3.zero);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var projectile in Object.FindObjectsOfType<CombatProjectile>())
            {
                Object.DestroyImmediate(projectile.gameObject);
            }

            Object.DestroyImmediate(projectileTemplate);
            Object.DestroyImmediate(mob);
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(floor);
        }

        [Test]
        public void MeleeApproachesThenDamagesOnCooldown()
        {
            var controller = mob.AddComponent<MissionMobController>();
            controller.Configure(MissionMobDefinition.For(MissionMobArchetype.Melee), target.transform, null);

            controller.Tick(0f, .5f);
            Assert.That(mob.transform.position.z,
                Is.EqualTo(controller.Definition.MoveSpeed * .5f).Within(.001f));

            mob.transform.position = new Vector3(0f, 0f, 9f);
            controller.Tick(.1f, 0f);
            controller.Tick(.5f, 0f);
            Assert.That(target.GetComponent<ActorHealth>().CurrentHealth, Is.EqualTo(90f));

            controller.Tick(1.2f, 0f);
            Assert.That(target.GetComponent<ActorHealth>().CurrentHealth, Is.EqualTo(80f));
        }

        [Test]
        public void CargoAssaultMobHeadsForCargoThenPursuesVisiblePlayerWithoutExclamation()
        {
            var cargo = new GameObject("Cargo");
            try
            {
                cargo.transform.position = new Vector3(0f, 0f, 10f);
                target.transform.position = new Vector3(0f, 0f, 20f);
                var controller = mob.AddComponent<MissionMobController>();
                controller.Configure(MissionMobDefinition.For(MissionMobArchetype.Melee), target.transform, null);
                controller.ConfigureCargoAssault(cargo.transform);

                controller.Tick(0f, .5f);
                Assert.That(mob.transform.position.z,
                    Is.EqualTo(controller.Definition.MoveSpeed * .5f).Within(.001f));
                Assert.That(controller.IsPursuingPlayer, Is.False);

                target.transform.position = new Vector3(2f, 0f, 5f);
                Physics.SyncTransforms();
                controller.Tick(.5f, .1f);
                Assert.That(controller.IsPursuingPlayer, Is.True);
                Assert.That(controller.IsAlerted, Is.False);
                Assert.That(controller.AlertIndicator, Is.Null);
                Assert.That(mob.transform.position.x, Is.GreaterThan(0f));
            }
            finally
            {
                Object.DestroyImmediate(cargo);
            }
        }

        [Test]
        public void CargoAssaultMobDamagesCargoAtContactRange()
        {
            var cargo = new GameObject("Cargo", typeof(CargoIntegrity));
            try
            {
                cargo.transform.position = Vector3.forward * 4f;
                target.transform.position = Vector3.forward * 20f;
                var controller = mob.AddComponent<MissionMobController>();
                controller.Configure(MissionMobDefinition.For(MissionMobArchetype.Melee), target.transform, null);
                controller.ConfigureCargoAssault(cargo.transform);
                controller.Tick(0f, .5f);
                controller.Tick(.5f, .1f);
                Assert.That(cargo.GetComponent<CargoIntegrity>().CurrentHealth, Is.LessThan(200f));
                Assert.That(controller.IsPursuingPlayer, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(cargo);
            }
        }

        [Test]
        public void CargoSaboteurIgnoresPlayerDamageAndNoiseToAttackCargo()
        {
            var cargo = new GameObject("Cargo", typeof(CargoIntegrity));
            try
            {
                cargo.transform.position = Vector3.forward * 4f;
                target.transform.position = Vector3.forward;
                var controller = mob.AddComponent<MissionMobController>();
                controller.Configure(MissionMobDefinition.For(MissionMobArchetype.CargoSaboteur), target.transform, null);
                controller.ConfigureCargoAssault(cargo.transform);

                mob.GetComponent<ActorHealth>().ApplyDamage(5f);
                CombatNoiseSystem.Emit(Vector3.zero, 5f, CombatTeamId.Player);
                controller.Tick(0f, .5f);
                controller.Tick(.5f, .1f);

                Assert.That(controller.IsPursuingPlayer, Is.False);
                Assert.That(controller.IsAlerted, Is.False);
                Assert.That(cargo.GetComponent<CargoIntegrity>().CurrentHealth, Is.LessThan(200f));
                Assert.That(target.GetComponent<ActorHealth>().CurrentHealth, Is.EqualTo(100f));
            }
            finally
            {
                Object.DestroyImmediate(cargo);
            }
        }

        [Test]
        public void CargoDefenseDamageDoesNotStopAssaultWaveOrRevealPlayer()
        {
            var cargo = new GameObject("Cargo");
            var ally = Actor("Assault Ally", CombatTeamId.Enemy, Vector3.right * 3f);
            try
            {
                cargo.transform.position = Vector3.forward * 10f;
                target.transform.position = Vector3.forward * 20f;
                var attacked = mob.AddComponent<MissionMobController>();
                var nearby = ally.AddComponent<MissionMobController>();
                attacked.Configure(MissionMobDefinition.For(MissionMobArchetype.Melee), target.transform, null);
                nearby.Configure(MissionMobDefinition.For(MissionMobArchetype.Melee), target.transform, null);
                attacked.ConfigureCargoAssault(cargo.transform);
                nearby.ConfigureCargoAssault(cargo.transform);

                mob.GetComponent<ActorHealth>().ApplyDamage(5f);

                Assert.That(attacked.IsPursuingPlayer, Is.False);
                Assert.That(nearby.IsPursuingPlayer, Is.False);
                Assert.That(attacked.IsAlerted, Is.False);
                Assert.That(nearby.IsAlerted, Is.False);
                Assert.That(attacked.AlertIndicator, Is.Null);
                Assert.That(nearby.AlertIndicator, Is.Null);
                attacked.Tick(0f, .5f);
                nearby.Tick(0f, .5f);
                Assert.That(mob.transform.position.z, Is.GreaterThan(0f));
                Assert.That(ally.transform.position.z, Is.GreaterThan(0f));
            }
            finally
            {
                Object.DestroyImmediate(ally);
                Object.DestroyImmediate(cargo);
            }
        }

        [Test]
        public void TrackingTurnsTowardTargetWithoutSnapping()
        {
            target.transform.position = Vector3.right * 10f;
            mob.transform.forward = Vector3.forward;
            var controller = mob.AddComponent<MissionMobController>();
            controller.Configure(MissionMobDefinition.For(MissionMobArchetype.Melee), target.transform, null);

            controller.Tick(0f, .05f);

            Assert.That(Vector3.Angle(Vector3.forward, mob.transform.forward), Is.GreaterThan(1f));
            Assert.That(Vector3.Angle(mob.transform.forward, Vector3.right), Is.GreaterThan(1f));
        }

        [Test]
        public void DamageAlertsOnlyNearbyGuardsAndShowsTemporaryYellowExclamation()
        {
            target.transform.position = new Vector3(0f, 0f, 20f);
            var nearby = Actor("Nearby Guard", CombatTeamId.Enemy, new Vector3(0f, 0f, 6f));
            var distant = Actor("Distant Guard", CombatTeamId.Enemy, new Vector3(0f, 0f, 8f));
            try
            {
                var attackedController = mob.AddComponent<MissionMobController>();
                var nearbyController = nearby.AddComponent<MissionMobController>();
                var distantController = distant.AddComponent<MissionMobController>();
                attackedController.Configure(MissionMobDefinition.For(MissionMobArchetype.Melee), target.transform, null);
                nearbyController.Configure(MissionMobDefinition.For(MissionMobArchetype.Melee), target.transform, null);
                distantController.Configure(MissionMobDefinition.For(MissionMobArchetype.Melee), target.transform, null);
                attackedController.ConfigureGuardPost(mob.transform.position, 1f);
                nearbyController.ConfigureGuardPost(nearby.transform.position, 1f);
                distantController.ConfigureGuardPost(distant.transform.position, 1f);

                mob.GetComponent<ActorHealth>().ApplyDamage(1f);

                Assert.That(attackedController.IsAlerted, Is.True);
                Assert.That(nearbyController.IsAlerted, Is.True);
                Assert.That(nearbyController.IsGuardPostEngaged, Is.True);
                Assert.That(distantController.IsAlerted, Is.False);
                Assert.That(distantController.IsGuardPostEngaged, Is.False);
                Assert.That(nearbyController.AlertIndicator, Is.Not.Null);
                Assert.That(nearbyController.AlertIndicator.activeSelf, Is.True);
                var alertText = nearbyController.AlertIndicator.GetComponent<TextMesh>();
                Assert.That(alertText.text, Is.EqualTo("!"));
                Assert.That(alertText.color.r, Is.GreaterThan(.9f));
                Assert.That(alertText.color.g, Is.GreaterThan(.7f));
                Assert.That(alertText.color.b, Is.LessThan(.3f));

                var nearbyStart = nearby.transform.position;
                var distantStart = distant.transform.position;
                nearbyController.Tick(0f, .5f);
                distantController.Tick(0f, .5f);
                Assert.That(nearby.transform.position.z, Is.LessThan(nearbyStart.z),
                    "An alerted guard should check the attacked ally's position first.");
                Assert.That(distant.transform.position.z, Is.EqualTo(distantStart.z).Within(.001f));

                nearbyController.Tick(2f, 2f);
                Assert.That(nearbyController.AlertIndicator.activeSelf, Is.False);
                Assert.That(nearbyController.IsGuardPostEngaged, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(nearby);
                Object.DestroyImmediate(distant);
            }
        }

        [Test]
        public void GuardUsesForwardSightAndOmnidirectionalCloseAwareness()
        {
            var controller = mob.AddComponent<MissionMobController>();
            controller.Configure(MissionMobDefinition.For(MissionMobArchetype.Melee), target.transform, null);
            controller.ConfigureGuardPost(mob.transform.position, 10f);
            mob.transform.forward = Vector3.back;

            controller.Tick(0f, 0f);
            Assert.That(controller.IsGuardPostEngaged, Is.False);

            mob.transform.forward = Vector3.forward;
            controller.Tick(0f, 0f);
            Assert.That(controller.IsGuardPostEngaged, Is.True);
            Assert.That(controller.IsAlerted, Is.True);

            controller.ConfigureGuardPost(mob.transform.position, 10f);
            mob.transform.forward = Vector3.back;
            target.transform.position = Vector3.forward * 2f;
            controller.Tick(0f, 0f);
            Assert.That(controller.IsGuardPostEngaged, Is.True);
        }

        [Test]
        public void GuardDetectsPlayerAtTwelveMetersAndNearBehindButNotBeyondTheNewLimits()
        {
            var controller = mob.AddComponent<MissionMobController>();
            controller.Configure(MissionMobDefinition.For(MissionMobArchetype.Melee), target.transform, null);
            controller.ConfigureGuardPost(mob.transform.position, 13f);
            mob.transform.forward = Vector3.forward;
            target.transform.position = Vector3.forward * 12f;
            Physics.SyncTransforms();
            controller.Tick(0f, 0f);
            Assert.That(controller.IsGuardPostEngaged, Is.True);

            controller.ConfigureGuardPost(mob.transform.position, 13f);
            target.transform.position = Vector3.forward * 14f;
            Physics.SyncTransforms();
            controller.Tick(0f, 0f);
            Assert.That(controller.IsGuardPostEngaged, Is.False);

            controller.ConfigureGuardPost(mob.transform.position, 13f);
            target.transform.position = Vector3.back * 3f;
            Physics.SyncTransforms();
            controller.Tick(0f, 0f);
            Assert.That(controller.IsGuardPostEngaged, Is.True);

            controller.ConfigureGuardPost(mob.transform.position, 13f);
            target.transform.position = Vector3.back * 3.5f;
            Physics.SyncTransforms();
            controller.Tick(0f, 0f);
            Assert.That(controller.IsGuardPostEngaged, Is.False);
        }

        [Test]
        public void SolidObstacleBlocksGuardSight()
        {
            floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Sight Blocker";
            floor.transform.position = new Vector3(0f, 1f, 5f);
            floor.transform.localScale = new Vector3(3f, 3f, 1f);
            var controller = mob.AddComponent<MissionMobController>();
            controller.Configure(MissionMobDefinition.For(MissionMobArchetype.Melee), target.transform, null);
            controller.ConfigureGuardPost(mob.transform.position, 10f);
            mob.transform.forward = Vector3.forward;
            Physics.SyncTransforms();

            controller.Tick(0f, 0f);
            Assert.That(controller.IsGuardPostEngaged, Is.False);

            floor.transform.position = Vector3.right * 20f;
            Physics.SyncTransforms();
            controller.Tick(0f, 0f);
            Assert.That(controller.IsGuardPostEngaged, Is.True);
        }

        [Test]
        public void GuardSearchesLastSeenPositionAndDoesNotRepeatAlertAfterCover()
        {
            var controller = mob.AddComponent<MissionMobController>();
            controller.Configure(MissionMobDefinition.For(MissionMobArchetype.Melee), target.transform, null);
            controller.ConfigureGuardPost(Vector3.zero, 13f);
            Physics.SyncTransforms();
            controller.Tick(0f, 0f);
            Assert.That(controller.AwarenessState, Is.EqualTo(MissionMobAwarenessState.Pursuing));

            floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Cover";
            floor.transform.position = new Vector3(0f, 1f, 5f);
            floor.transform.localScale = new Vector3(3f, 3f, 1f);
            target.transform.position = Vector3.forward * 12f;
            Physics.SyncTransforms();
            controller.Tick(.1f, .1f);
            Assert.That(controller.AwarenessState, Is.EqualTo(MissionMobAwarenessState.Vigilant));
            Assert.That(controller.LastKnownPlayerPosition, Is.EqualTo(Vector3.forward * 10f));
            Assert.That(controller.IsAlerted, Is.False);

            target.transform.position = Vector3.forward * 20f;
            Physics.SyncTransforms();
            controller.Tick(.2f, .25f);
            Assert.That(mob.transform.position.x, Is.EqualTo(0f).Within(.001f));
            Assert.That(mob.transform.position.z, Is.GreaterThan(0f));

            floor.transform.position = Vector3.right * 30f;
            target.transform.position = new Vector3(8f, 0f, 12f);
            Physics.SyncTransforms();
            controller.Tick(.5f, 0f);
            Assert.That(controller.AwarenessState, Is.EqualTo(MissionMobAwarenessState.Pursuing));
            Assert.That(controller.IsAlerted, Is.False);
        }

        [Test]
        public void SoundStartsDirectPursuitWithoutExclamationOrSearch()
        {
            target.transform.position = Vector3.forward * 20f;
            var controller = mob.AddComponent<MissionMobController>();
            controller.Configure(MissionMobDefinition.For(MissionMobArchetype.Melee), target.transform, null);
            controller.ConfigureGuardPost(Vector3.zero, 1f);
            CombatNoiseSystem.Emit(Vector3.forward * 9f, 12f, CombatTeamId.Player);

            Assert.That(controller.AwarenessState, Is.EqualTo(MissionMobAwarenessState.Pursuing));
            Assert.That(controller.LastKnownPlayerPosition, Is.EqualTo(Vector3.forward * 9f));
            Assert.That(controller.IsAlerted, Is.False);
            controller.Tick(0f, .5f);
            Assert.That(mob.transform.position.z, Is.GreaterThan(0f));
            floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = new Vector3(0f, 1f, 10f);
            floor.transform.localScale = new Vector3(3f, 3f, 1f);
            Physics.SyncTransforms();
            controller.Tick(3.1f, 3.1f);
            Assert.That(controller.AwarenessState, Is.EqualTo(MissionMobAwarenessState.Pursuing));
            Assert.That(controller.IsAlerted, Is.False);
        }

        [Test]
        public void ExclamationKeepsGuardVigilantForTwentyTwoSeconds()
        {
            var definition = new MissionMobDefinition(MissionMobArchetype.Melee,
                60f, 0f, 1.4f, 10f, 1f, 0f);
            var controller = mob.AddComponent<MissionMobController>();
            controller.Configure(definition, target.transform, null);
            controller.ConfigureGuardPost(Vector3.zero, 13f);
            Physics.SyncTransforms();
            controller.Tick(0f, 0f);
            Assert.That(controller.IsAlerted, Is.True);

            floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = new Vector3(0f, 1f, 5f);
            floor.transform.localScale = new Vector3(3f, 3f, 1f);
            Physics.SyncTransforms();
            controller.Tick(.1f, .1f);
            Assert.That(controller.AwarenessState, Is.EqualTo(MissionMobAwarenessState.Vigilant));
            Assert.That(controller.IsAlerted, Is.False);
            Assert.That(controller.VigilanceRemaining, Is.EqualTo(22f));

            controller.Tick(10f, 10f);
            Assert.That(controller.AwarenessState, Is.EqualTo(MissionMobAwarenessState.Vigilant));
            controller.Tick(22f, 12f);
            Assert.That(controller.AwarenessState, Is.EqualTo(MissionMobAwarenessState.Unaware));
        }

        [Test]
        public void NoiseAlertsOnlyGuardsInsideHearingRadius()
        {
            target.transform.position = Vector3.forward * 20f;
            var farGuard = Actor("Far Guard", CombatTeamId.Enemy, Vector3.right * 8f);
            try
            {
                var nearController = mob.AddComponent<MissionMobController>();
                var farController = farGuard.AddComponent<MissionMobController>();
                nearController.Configure(MissionMobDefinition.For(MissionMobArchetype.Melee), target.transform, null);
                farController.Configure(MissionMobDefinition.For(MissionMobArchetype.Melee), target.transform, null);
                nearController.ConfigureGuardPost(mob.transform.position, 1f);
                farController.ConfigureGuardPost(farGuard.transform.position, 1f);

                CombatNoiseSystem.Emit(Vector3.right * 2f, 5f, CombatTeamId.Player);

                Assert.That(nearController.IsGuardPostEngaged, Is.True);
                Assert.That(nearController.IsAlerted, Is.False);
                Assert.That(nearController.AlertIndicator, Is.Null);
                Assert.That(farController.IsGuardPostEngaged, Is.False);
                Assert.That(farController.IsAlerted, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(farGuard);
            }
        }

        [Test]
        public void RangedHoldsFiringPositionInsteadOfChasingPlayer()
        {
            projectileTemplate = new GameObject("Projectile Template", typeof(CombatProjectile));
            projectileTemplate.SetActive(false);
            var attack = mob.AddComponent<RangedAttackController>();
            var muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(mob.transform, false);
            attack.Configure(projectileTemplate, muzzle, 8f, 1f, 15f, 2f);
            var controller = mob.AddComponent<MissionMobController>();
            controller.Configure(MissionMobDefinition.For(MissionMobArchetype.Ranged), target.transform, attack);

            controller.Tick(0f, .5f);
            Assert.That(mob.transform.position.z, Is.EqualTo(0f).Within(.001f));
            Assert.That(Object.FindObjectsOfType<CombatProjectile>(), Has.Length.EqualTo(1));
        }

        [Test]
        public void RangedFollowsBehindShieldWhileAdvancing()
        {
            var shield = Actor("Shield ally", CombatTeamId.Enemy, Vector3.forward * 4f);
            try
            {
                var shieldController = shield.AddComponent<MissionMobController>();
                shieldController.AssignIdentity(8, 8002);
                shieldController.Configure(MissionMobDefinition.For(MissionMobArchetype.Shield),
                    target.transform, null);
                var controller = mob.AddComponent<MissionMobController>();
                controller.AssignIdentity(8, 8001);
                controller.Configure(MissionMobDefinition.For(MissionMobArchetype.Ranged),
                    target.transform, null);

                controller.Tick(0f, .5f);

                Assert.That(mob.transform.position.z, Is.GreaterThan(0f));
                Assert.That(mob.transform.position.z, Is.LessThan(shield.transform.position.z));
            }
            finally
            {
                Object.DestroyImmediate(shield);
            }
        }

        [Test]
        public void RangedReturnsTowardCargoWhenPlayerRunsOutOfRange()
        {
            var cargo = new GameObject("Cargo");
            try
            {
                cargo.transform.position = Vector3.back * 10f;
                target.transform.position = Vector3.forward * 30f;
                var controller = mob.AddComponent<MissionMobController>();
                controller.Configure(MissionMobDefinition.For(MissionMobArchetype.Ranged),
                    target.transform, null);
                controller.ConfigureCargoAssault(cargo.transform);
                CombatNoiseSystem.Emit(Vector3.zero, 4f, CombatTeamId.Player);

                controller.Tick(0f, .5f);

                Assert.That(mob.transform.position.z, Is.LessThan(0f));
                Assert.That(controller.AwarenessState, Is.EqualTo(MissionMobAwarenessState.Unaware));
            }
            finally
            {
                Object.DestroyImmediate(cargo);
            }
        }

        [Test]
        public void RangedShootsCargoFromStandOffDistance()
        {
            var cargo = new GameObject("Cargo", typeof(CargoIntegrity));
            projectileTemplate = new GameObject("Projectile Template", typeof(CombatProjectile));
            projectileTemplate.SetActive(false);
            try
            {
                cargo.transform.position = Vector3.forward * 5f;
                target.transform.position = Vector3.forward * 20f;
                var attack = mob.AddComponent<RangedAttackController>();
                var muzzle = new GameObject("Muzzle").transform;
                muzzle.SetParent(mob.transform, false);
                attack.Configure(projectileTemplate, muzzle, 8f, 1f, 22f, 1f);
                var controller = mob.AddComponent<MissionMobController>();
                controller.Configure(MissionMobDefinition.For(MissionMobArchetype.Ranged),
                    target.transform, attack);
                controller.ConfigureCargoAssault(cargo.transform);

                controller.Tick(0f, .5f);

                Assert.That(mob.transform.position.z, Is.EqualTo(0f).Within(.001f));
                Assert.That(cargo.GetComponent<CargoIntegrity>().CurrentHealth, Is.EqualTo(192f));
            }
            finally
            {
                Object.DestroyImmediate(cargo);
            }
        }

        [Test]
        public void ShieldConfigurationAppliesHealthAndSlowerMovement()
        {
            var definition = MissionMobDefinition.For(MissionMobArchetype.Shield);
            var controller = mob.AddComponent<MissionMobController>();
            controller.Configure(definition, target.transform, null);

            controller.Tick(0f, 1f);

            Assert.That(mob.GetComponent<ActorHealth>().MaxHealth, Is.EqualTo(90f));
            Assert.That(mob.GetComponent<ActorHealth>().CurrentHealth, Is.EqualTo(90f));
            Assert.That(controller.Definition.MoveSpeed, Is.EqualTo(2.2f));
            Assert.That(mob.transform.position.z, Is.EqualTo(2.2f).Within(.001f));
        }

        [Test]
        public void ShieldMovesInFrontOfRangedAllyInItsWave()
        {
            var cargo = new GameObject("Cargo");
            var ranged = Actor("Ranged ally", CombatTeamId.Enemy, Vector3.right * 5f);
            try
            {
                cargo.transform.position = Vector3.forward * 20f;
                target.transform.position = Vector3.forward * 20f;
                var rangedController = ranged.AddComponent<MissionMobController>();
                rangedController.AssignIdentity(-4, -4002);
                rangedController.Configure(MissionMobDefinition.For(MissionMobArchetype.Ranged),
                    target.transform, null);
                rangedController.ConfigureCargoAssault(cargo.transform);
                var shield = mob.AddComponent<MissionMobController>();
                shield.AssignIdentity(-4, -4001);
                shield.Configure(MissionMobDefinition.For(MissionMobArchetype.Shield),
                    target.transform, null);
                shield.ConfigureCargoAssault(cargo.transform);

                shield.Tick(0f, .5f);

                Assert.That(mob.transform.position.x, Is.GreaterThan(0f));
                Assert.That(mob.transform.position.z, Is.GreaterThan(0f));
            }
            finally
            {
                Object.DestroyImmediate(ranged);
                Object.DestroyImmediate(cargo);
            }
        }

        [Test]
        public void RangedEnemyRetreatsWhenPlayerGetsTooClose()
        {
            target.transform.position = Vector3.forward * 2f;
            var controller = mob.AddComponent<MissionMobController>();
            controller.Configure(MissionMobDefinition.For(MissionMobArchetype.Ranged),
                target.transform, null);

            controller.Tick(0f, .5f);

            Assert.That(mob.transform.position.z, Is.LessThan(0f));
        }

        [Test]
        public void ShieldPushesPlayerOneBodyWidthWithReducedDamage()
        {
            target.transform.position = Vector3.forward * 1.4f;
            var character = target.AddComponent<CharacterController>();
            character.height = 2f;
            character.radius = .5f;
            character.center = Vector3.up;
            target.AddComponent<MissionPlayerController>().Configure(character, null, 6f);
            var shield = mob.AddComponent<MissionMobController>();
            shield.Configure(MissionMobDefinition.For(MissionMobArchetype.Shield),
                target.transform, null);

            shield.Tick(0f, 0f);

            Assert.That(target.GetComponent<ActorHealth>().CurrentHealth, Is.EqualTo(95f));
            Assert.That(target.transform.position.z, Is.EqualTo(2.4f).Within(.1f));
        }

        [UnityTest]
        public IEnumerator DeathFallsThenSinksAndDestroysMob()
        {
            var collider = mob.AddComponent<CapsuleCollider>();
            var visual = new GameObject("VisualRoot").transform;
            visual.SetParent(mob.transform, false);
            var controller = mob.AddComponent<MissionMobController>();
            controller.Configure(MissionMobDefinition.For(MissionMobArchetype.Melee), target.transform, null);

            mob.GetComponent<ActorHealth>().ApplyDamage(1000f);

            Assert.That(controller.enabled, Is.True, "The controller must stay alive long enough to animate the corpse.");
            Assert.That(collider.enabled, Is.False);

            controller.Tick(0f, .55f);
            Assert.That(Quaternion.Angle(Quaternion.identity, visual.localRotation), Is.GreaterThan(30f));
            Assert.That(visual.localPosition.y, Is.LessThan(-.05f));

            controller.Tick(0f, .6f);
            yield return null;
            Assert.That(mob == null, Is.True);
        }

        [Test]
        public void NullOrDeadTargetLeavesMobIdle()
        {
            var controller = mob.AddComponent<MissionMobController>();
            controller.Configure(MissionMobDefinition.For(MissionMobArchetype.Melee), null, null);
            controller.Tick(0f, 1f);
            Assert.That(mob.transform.position, Is.EqualTo(Vector3.zero));

            controller.Configure(MissionMobDefinition.For(MissionMobArchetype.Melee), target.transform, null);
            target.GetComponent<ActorHealth>().ApplyDamage(1000f);
            controller.Tick(2f, 1f);
            Assert.That(mob.transform.position, Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void CharacterControllerMobFallsToGroundWhileStationary()
        {
            floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Ground";
            floor.transform.position = new Vector3(0f, -.5f, 0f);
            floor.transform.localScale = new Vector3(20f, 1f, 20f);
            var character = mob.AddComponent<CharacterController>();
            character.height = 2f;
            character.radius = .5f;
            character.center = Vector3.up;
            mob.transform.position = new Vector3(0f, 4f, 0f);
            target.transform.position = Vector3.zero;
            var controller = mob.AddComponent<MissionMobController>();
            controller.Configure(MissionMobDefinition.For(MissionMobArchetype.Melee), target.transform, null);
            Physics.SyncTransforms();

            for (var step = 0; step < 80; step++)
                controller.Tick(step * .05f, .05f);

            Assert.That(mob.transform.position.y, Is.EqualTo(.08f).Within(.02f));
        }

        [Test]
        public void CharacterControllerMobWalksAroundCargoToReachPlayer()
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Ground";
            ground.transform.position = new Vector3(0f, -.5f, 5f);
            ground.transform.localScale = new Vector3(24f, 1f, 24f);
            floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Cargo";
            floor.transform.position = new Vector3(0f, 1f, 5f);
            floor.transform.localScale = new Vector3(2.2f, 2f, 2.7f);
            var character = mob.AddComponent<CharacterController>();
            character.height = 2f;
            character.radius = .5f;
            character.center = Vector3.up;
            var controller = mob.AddComponent<MissionMobController>();
            controller.Configure(MissionMobDefinition.For(MissionMobArchetype.Melee), target.transform, null);
            Physics.SyncTransforms();

            try
            {
                for (var step = 0; step < 180; step++)
                    controller.Tick(step * .05f, .05f);

                Assert.That(mob.transform.position.z, Is.GreaterThan(7f));
                Assert.That(target.GetComponent<ActorHealth>().CurrentHealth, Is.LessThan(100f));
            }
            finally
            {
                Object.DestroyImmediate(ground);
            }
        }

        private static GameObject Actor(string name, CombatTeamId team, Vector3 position)
        {
            var actor = new GameObject(name);
            actor.transform.position = position;
            actor.AddComponent<ActorHealth>();
            actor.AddComponent<CombatTeam>().Team = team;
            return actor;
        }
    }
}
