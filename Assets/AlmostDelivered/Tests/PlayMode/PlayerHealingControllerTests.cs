using System.Collections.Generic;
using AlmostDelivered.Combat;
using AlmostDelivered.Frontend;
using AlmostDelivered.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace AlmostDelivered.Tests.PlayMode
{
    public sealed class PlayerHealingControllerTests
    {
        private sealed class MemoryStore : IPlayerTraitStore
        {
            private readonly Dictionary<string, PlayerTraitProgress> values =
                new Dictionary<string, PlayerTraitProgress>();
            public PlayerTraitProgress Load(string accountId) =>
                values.TryGetValue(accountId, out var value) ? value.Copy() : new PlayerTraitProgress();
            public void Save(string accountId, PlayerTraitProgress progress) =>
                values[accountId] = progress.Copy();
        }

        [Test]
        public void AccountTraitAddsOneStartingSyringeAndHealingIsImmediate()
        {
            var store = new MemoryStore();
            var trained = new PlayerTraitProgress { level = 4 };
            trained.TryInvest("survival.armor");
            trained.TryInvest("survival.armor");
            trained.TryInvest("survival.syringe_pocket");
            store.Save("trained", trained);
            var trainedActor = new GameObject("Trained", typeof(ActorHealth),
                typeof(PlayerTraitProfile), typeof(PlayerHealingController));
            var otherActor = new GameObject("Other", typeof(ActorHealth),
                typeof(PlayerTraitProfile), typeof(PlayerHealingController));
            try
            {
                var trainedProfile = trainedActor.GetComponent<PlayerTraitProfile>();
                var otherProfile = otherActor.GetComponent<PlayerTraitProfile>();
                trainedProfile.BindLocalAccount("trained", store);
                otherProfile.BindLocalAccount("other", store);
                var syringe = trainedActor.GetComponent<PlayerHealingController>();
                var otherSyringe = otherActor.GetComponent<PlayerHealingController>();
                var health = trainedActor.GetComponent<ActorHealth>();
                syringe.Configure(trainedProfile, health, null, null, null);
                otherSyringe.Configure(otherProfile, otherActor.GetComponent<ActorHealth>(), null, null, null);
                Assert.That(syringe.Capacity, Is.EqualTo(3));
                Assert.That(syringe.Remaining, Is.EqualTo(3));
                Assert.That(otherSyringe.Capacity, Is.EqualTo(2));
                Assert.That(syringe.TryStartUse(0f), Is.False, "Full health must not waste a charge.");

                health.ApplyDamage(80f);
                var before = health.CurrentHealth;
                Assert.That(syringe.TryStartUse(0f), Is.True);
                Assert.That(health.CurrentHealth, Is.EqualTo(before + 35f).Within(.001f));
                Assert.That(syringe.Remaining, Is.EqualTo(2));
                Assert.That(syringe.IsProtected, Is.True);
                health.ApplyDamage(10f);
                Assert.That(health.CurrentHealth, Is.EqualTo(before + 35f).Within(.001f));
                syringe.Tick(.49f);
                Assert.That(health.IsInvulnerable, Is.True);
                syringe.Tick(.5f);
                Assert.That(health.IsInvulnerable, Is.False);
                health.ApplyDamage(10f);
                Assert.That(health.CurrentHealth, Is.EqualTo(before + 25f).Within(.001f));
                Assert.That(syringe.Refill(), Is.True);
                Assert.That(syringe.Refill(), Is.False, "The trait must cap carried syringes at three.");
            }
            finally
            {
                Object.DestroyImmediate(trainedActor);
                Object.DestroyImmediate(otherActor);
            }
        }

        [Test]
        public void SyringeAndRollInvulnerabilityExpireIndependently()
        {
            var actor = new GameObject("Protected Player", typeof(ActorHealth),
                typeof(PlayerTraitProfile), typeof(PlayerMobility), typeof(PlayerHealingController));
            try
            {
                var health = actor.GetComponent<ActorHealth>();
                var profile = actor.GetComponent<PlayerTraitProfile>();
                profile.BindLocalAccount("protected", new MemoryStore());
                var mobility = actor.GetComponent<PlayerMobility>();
                var syringe = actor.GetComponent<PlayerHealingController>();
                syringe.Configure(profile, health, null, null, null);
                health.ApplyDamage(60f);
                Assert.That(syringe.TryStartUse(0f), Is.True);
                mobility.Step(Vector2.right, false, true, .1f, 6f);

                syringe.Tick(.5f);
                Assert.That(syringe.IsProtected, Is.False);
                Assert.That(health.IsInvulnerable, Is.True, "The active roll still protects the player.");
                mobility.Step(Vector2.zero, false, false, .3f, 6f);
                Assert.That(health.IsInvulnerable, Is.False);

                health.ApplyDamage(10f);
                Assert.That(syringe.TryStartUse(1f), Is.True);
                mobility.Step(Vector2.right, false, true, .38f, 6f);
                Assert.That(mobility.IsRolling, Is.False);
                Assert.That(health.IsInvulnerable, Is.True, "The syringe still protects the player.");
                syringe.Tick(1.5f);
                Assert.That(health.IsInvulnerable, Is.False);
            }
            finally { Object.DestroyImmediate(actor); }
        }

        [Test]
        public void HealingCapsAtMaximumAndDoesNotRevive()
        {
            var actor = new GameObject("Health", typeof(ActorHealth));
            try
            {
                var health = actor.GetComponent<ActorHealth>();
                health.ApplyDamage(20f);
                Assert.That(health.Heal(35f), Is.EqualTo(20f));
                Assert.That(health.CurrentHealth, Is.EqualTo(health.MaxHealth));
                health.ApplyDamage(1000f);
                Assert.That(health.Heal(35f), Is.Zero);
                Assert.That(health.IsDead, Is.True);
            }
            finally { Object.DestroyImmediate(actor); }
        }
    }
}
