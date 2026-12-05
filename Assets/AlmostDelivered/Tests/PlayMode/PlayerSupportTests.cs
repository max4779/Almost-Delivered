using System.Collections.Generic;
using AlmostDelivered.Combat;
using AlmostDelivered.Gameplay.Support;
using AlmostDelivered.Gameplay.Payload;
using AlmostDelivered.Frontend;
using NUnit.Framework;
using UnityEngine;

namespace AlmostDelivered.Tests.PlayMode
{
    public sealed class PlayerSupportTests
    {
        private sealed class MemoryStore : IPlayerSupportStore
        {
            private readonly Dictionary<string, int> values = new Dictionary<string, int>();
            public int Load(string accountId) => values.TryGetValue(accountId, out var value) ? value : 30;
            public void Save(string accountId, int credits) => values[accountId] = credits;
        }

        private sealed class MemorySupplyStore : IPlayerMissionSupplyStore
        {
            private readonly Dictionary<string, bool> values = new Dictionary<string, bool>();
            public bool Load(string accountId) => values.TryGetValue(accountId, out var owned) && owned;
            public void Save(string accountId, bool owned) => values[accountId] = owned;
        }

        private sealed class MemoryTraitStore : IPlayerTraitStore
        {
            private PlayerTraitProgress progress = new PlayerTraitProgress
            {
                preparedTurrets = 1,
                preparedShields = 1,
                preparedCargoShields = 1
            };
            public PlayerTraitProgress Load(string accountId) => progress.Copy();
            public void Save(string accountId, PlayerTraitProgress value) => progress = value.Copy();
        }

        [Test]
        public void FuelPackPurchaseBelongsToOneAccountAndIsConsumedOnce()
        {
            var credits = new MemoryStore();
            var supplies = new MemorySupplyStore();
            var owner = new PlayerSupportWallet("crew-a", credits);
            owner.Grant(20);
            var pack = new PlayerMissionSupply("crew-a", supplies);

            Assert.That(pack.TryBuy(owner), Is.True);
            Assert.That(owner.Credits, Is.EqualTo(10));
            Assert.That(new PlayerMissionSupply("crew-b", supplies).HasFuelPack, Is.False);
            Assert.That(new PlayerMissionSupply("crew-a", supplies).TryConsume(), Is.True);
            Assert.That(new PlayerMissionSupply("crew-a", supplies).TryConsume(), Is.False);
            Assert.That(pack.TryBuy(new PlayerSupportWallet("crew-b", credits)), Is.False);
        }

        [Test]
        public void CreditsAreSpentAndRestoredPerAccount()
        {
            var store = new MemoryStore();
            var first = new PlayerSupportWallet("crew-a", store);
            var second = new PlayerSupportWallet("crew-b", store);
            Assert.That(first.TrySpend(15), Is.True);
            Assert.That(first.Credits, Is.EqualTo(15));
            Assert.That(second.Credits, Is.EqualTo(30));
            Assert.That(first.Grant(20), Is.True);
            Assert.That(new PlayerSupportWallet("crew-a", store).Credits, Is.EqualTo(35));
            Assert.That(first.TrySpend(36), Is.False);
        }

        [Test]
        public void ShieldAbsorbsDamageBeforePlayerHealth()
        {
            var actor = new GameObject("Shield Test Actor");
            try
            {
                var health = actor.AddComponent<ActorHealth>();
                health.SetShield(45f);
                health.ApplyDamage(30f);
                Assert.That(health.CurrentShield, Is.EqualTo(15f));
                Assert.That(health.CurrentHealth, Is.EqualTo(health.MaxHealth));
                health.ApplyDamage(25f);
                Assert.That(health.CurrentShield, Is.Zero);
                Assert.That(health.CurrentHealth, Is.EqualTo(health.MaxHealth - 10f));
            }
            finally { Object.DestroyImmediate(actor); }
        }

        [Test]
        public void CargoShieldAbsorbsDamageBeforeCargoHealth()
        {
            var cargo = new GameObject("Shield Test Cargo", typeof(CargoIntegrity));
            try
            {
                var integrity = cargo.GetComponent<CargoIntegrity>();
                var initial = integrity.CurrentHealth;
                integrity.SetShield(80f);
                integrity.ApplyDamage(35f);
                Assert.That(integrity.CurrentHealth, Is.EqualTo(initial));
                Assert.That(integrity.CurrentShield, Is.EqualTo(45f));
                integrity.ApplyDamage(60f);
                Assert.That(integrity.CurrentShield, Is.Zero);
                Assert.That(integrity.CurrentHealth, Is.EqualTo(initial - 15f));
            }
            finally { Object.DestroyImmediate(cargo); }
        }

        [Test]
        public void CargoBubblePlaysOneBreakSoundWhenShieldRunsOut()
        {
            var cargo = new GameObject("Bubble Test Cargo", typeof(CargoIntegrity));
            var visual = new GameObject("Bubble Test View", typeof(CargoShieldBubbleView));
            visual.transform.SetParent(cargo.transform, false);
            try
            {
                var integrity = cargo.GetComponent<CargoIntegrity>();
                integrity.SetShield(20f);
                var bubble = visual.GetComponent<CargoShieldBubbleView>();
                bubble.Configure(integrity);
                integrity.ApplyDamage(5f);
                Assert.That(bubble.BreakSoundCount, Is.Zero);
                integrity.ApplyDamage(15f);
                Assert.That(bubble.BreakSoundCount, Is.EqualTo(1));
                integrity.ApplyDamage(5f);
                Assert.That(bubble.BreakSoundCount, Is.EqualTo(1));
            }
            finally { Object.DestroyImmediate(cargo); }
        }

        [Test]
        public void PaidCargoUpgradesInstallOnlyAfterCargoActivation()
        {
            var player = new GameObject("Support Player", typeof(ActorHealth),
                typeof(PlayerTraitProfile), typeof(PlayerSupportController));
            var cargo = new GameObject("Support Cargo", typeof(CargoIntegrity));
            var visual = new GameObject("VisualRoot").transform;
            visual.SetParent(cargo.transform, false);
            var cargoBody = new GameObject("BodyPivot").transform;
            cargoBody.SetParent(visual, false);
            var missionObject = new GameObject("Support Mission", typeof(PayloadMissionController));
            try
            {
                var profile = player.GetComponent<PlayerTraitProfile>();
                profile.BindLocalAccount("support-loadout-test", new MemoryTraitStore());
                var mission = missionObject.GetComponent<PayloadMissionController>();
                mission.Configure(true, 123, new Rect(-20f, -20f, 40f, 40f),
                    player.transform, cargo.transform, null, null, 1f, 0f, 4.5f,
                    requireCargoRecovery: true, recoveryGuardCount: 0,
                    cargoActivationDuration: 3f, preplacedSentryCount: 0);
                var support = player.GetComponent<PlayerSupportController>();
                support.Configure(profile, mission, null, null, new MemoryStore());
                Assert.That(support.ActiveTurretCount, Is.Zero);
                Assert.That(cargo.GetComponent<CargoIntegrity>().CurrentShield, Is.Zero);
                Assert.That(cargo.transform.Find("Cargo Shield Upgrade"), Is.Null);
                Assert.That(profile.Progress.preparedTurrets, Is.Zero);
                Assert.That(profile.Progress.preparedShields, Is.Zero);
                Assert.That(profile.Progress.preparedCargoShields, Is.Zero);
                Assert.That(support.TryUseAbility("support.turret"), Is.False);
                player.transform.position = cargo.transform.position;
                Physics.SyncTransforms();
                mission.Tick(0f);
                mission.Tick(0f, true);
                Assert.That(mission.Snapshot.Phase, Is.EqualTo(PayloadMissionPhase.Activating));
                Assert.That(support.ActiveTurretCount, Is.Zero);
                mission.Tick(3f, true);
                Assert.That(support.ActiveTurretCount, Is.EqualTo(1));
                var mountedTurret = cargoBody.Find("Auto Turret");
                Assert.That(mountedTurret, Is.Not.Null);
                Assert.That(mountedTurret.localPosition,
                    Is.EqualTo(AutoTurret.CargoMountLocalPosition(0)));
                Assert.That(mountedTurret.localScale.x,
                    Is.EqualTo(AutoTurret.CargoMountScale).Within(.001f));
                var turretHeight = mountedTurret.position.y;
                cargoBody.localPosition = Vector3.up * .1f;
                Assert.That(mountedTurret.position.y,
                    Is.EqualTo(turretHeight + .1f).Within(.001f));
                Assert.That(cargo.GetComponent<CargoIntegrity>().CurrentShield, Is.EqualTo(80f));
                Assert.That(cargo.transform.Find("Cargo Shield Upgrade"), Is.Not.Null);
            }
            finally
            {
                Object.DestroyImmediate(player);
                Object.DestroyImmediate(cargo);
                Object.DestroyImmediate(missionObject);
            }
        }
    }
}
