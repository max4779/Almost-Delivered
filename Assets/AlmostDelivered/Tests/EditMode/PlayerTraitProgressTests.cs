using AlmostDelivered.Frontend;
using NUnit.Framework;
using UnityEngine;

namespace AlmostDelivered.Tests.EditMode
{
    public sealed class PlayerTraitProgressTests
    {
        [Test]
        public void LevelPointsRespectTotalCategoryAndTraitLimits()
        {
            var progress = new PlayerTraitProgress();
            Assert.That(progress.AvailablePoints, Is.EqualTo(1));
            for (var i = 0; i < 19; i++) Assert.That(progress.GrantLevel(), Is.True);
            Assert.That(progress.GrantLevel(), Is.False);
            Assert.That(progress.level, Is.EqualTo(20));

            for (var i = 0; i < 5; i++)
                Assert.That(progress.TryInvest("combat.cargo_fire"), Is.True);
            for (var i = 0; i < 5; i++)
                Assert.That(progress.TryInvest("combat.counter"), Is.True);
            Assert.That(progress.TryInvest("combat.cargo_fire"), Is.False);
            Assert.That(progress.CategoryPoints(PlayerTraitCategory.Combat), Is.EqualTo(10));
            for (var i = 0; i < 5; i++)
            {
                Assert.That(progress.TryInvest("survival.armor"), Is.True);
                Assert.That(progress.TryInvest("escort.lead"), Is.True);
            }
            Assert.That(progress.AvailablePoints, Is.Zero);
            Assert.That(progress.TryInvest("escort.repair"), Is.False);
            Assert.That(progress.SpentPoints, Is.EqualTo(20));
            progress.ResetRanks();
            Assert.That(progress.AvailablePoints, Is.EqualTo(20));
        }

        [Test]
        public void UnknownTraitCannotConsumePointsAndStableIdSurvivesCopy()
        {
            var progress = new PlayerTraitProgress();
            Assert.That(progress.TryInvest("renamed label"), Is.False);
            Assert.That(progress.TryInvest("escort.lead"), Is.True);
            var saved = progress.Copy();
            Assert.That(saved.Rank("escort.lead"), Is.EqualTo(1));
            Assert.That(saved.AvailablePoints, Is.Zero);
        }

        [Test]
        public void UpperTraitsRequireThreeRanksInTheirOwnLowerBranch()
        {
            var progress = new PlayerTraitProgress { level = 20 };
            var lower = new[] { "combat.cargo_fire", "survival.armor", "escort.lead" };
            var upper = new[] { "combat.counter", "survival.mobility", "escort.repair" };
            for (var branch = 0; branch < lower.Length; branch++)
            {
                Assert.That(progress.CanInvest(upper[branch]), Is.False);
                for (var rank = 0; rank < 2; rank++)
                    Assert.That(progress.TryInvest(lower[branch]), Is.True);
                Assert.That(progress.TryInvest(upper[branch]), Is.False);
                Assert.That(progress.TryInvest(lower[branch]), Is.True);
                Assert.That(progress.TryInvest(upper[branch]), Is.True);
            }
            Assert.That(progress.Rank("combat.counter"), Is.EqualTo(1));
            Assert.That(progress.Rank("survival.mobility"), Is.EqualTo(1));
            Assert.That(progress.Rank("escort.repair"), Is.EqualTo(1));
        }

        [Test]
        public void SyringePocketNeedsArmorAndCanBeBoughtOnlyOnce()
        {
            var progress = new PlayerTraitProgress { level = 4 };
            Assert.That(progress.TryInvest("survival.syringe_pocket"), Is.False);
            Assert.That(progress.TryInvest("survival.armor"), Is.True);
            Assert.That(progress.TryInvest("survival.syringe_pocket"), Is.False);
            Assert.That(progress.TryInvest("survival.armor"), Is.True);
            Assert.That(progress.TryInvest("survival.syringe_pocket"), Is.True);
            Assert.That(progress.TryInvest("survival.syringe_pocket"), Is.False);
            Assert.That(progress.Copy().Rank("survival.syringe_pocket"), Is.EqualTo(1));
        }

        [Test]
        public void CreditsBuyMissionOnlySupportAndMilestonesUnlockEveryFiveLevels()
        {
            var progress = new PlayerTraitProgress();
            Assert.That(progress.credits, Is.EqualTo(30));
            Assert.That(progress.TryBuySupport("support.turret", 10), Is.True);
            Assert.That(progress.TryBuySupport("support.shield", 10), Is.True);
            Assert.That(progress.credits, Is.EqualTo(10));
            Assert.That(progress.TryBuySupport("support.turret", 10), Is.True);
            Assert.That(progress.TryBuySupport("support.turret", 10), Is.False);
            Assert.That(progress.TakePreparedSupport(out var turrets, out var shields), Is.True);
            Assert.That(turrets, Is.EqualTo(2));
            Assert.That(shields, Is.EqualTo(1));
            Assert.That(progress.TakePreparedSupport(out turrets, out shields), Is.False);
            Assert.That(PlayerMilestoneCatalog.All.Count, Is.EqualTo(4));
            Assert.That(PlayerMilestoneCatalog.All[0].Level, Is.EqualTo(5));
            Assert.That(PlayerMilestoneCatalog.All[3].Level, Is.EqualTo(20));
        }

        [Test]
        public void PlannedCargoUpgradesBuyTogetherOrDoNotChangeTheWallet()
        {
            var progress = new PlayerTraitProgress();
            Assert.That(progress.TryBuySupportBatch(1, 0, 1, 10, 10, 10), Is.True);
            Assert.That(progress.credits, Is.EqualTo(10));
            Assert.That(progress.preparedTurrets, Is.EqualTo(1));
            Assert.That(progress.preparedCargoShields, Is.EqualTo(1));
            Assert.That(progress.TryBuySupportBatch(1, 1, 0, 10, 10, 10), Is.False);
            Assert.That(progress.credits, Is.EqualTo(10));
            Assert.That(progress.preparedTurrets, Is.EqualTo(1));
            Assert.That(progress.preparedShields, Is.Zero);
            Assert.That(progress.TakePreparedSupport(out var turrets, out var shields,
                out var cargoShields), Is.True);
            Assert.That(turrets, Is.EqualTo(1));
            Assert.That(shields, Is.Zero);
            Assert.That(cargoShields, Is.EqualTo(1));
            Assert.That(progress.preparedCargoShields, Is.Zero);
            progress.credits = 40;
            Assert.That(progress.TryBuySupportBatch(0, 0, 0, true,
                10, 10, 10, 40), Is.True);
            Assert.That(progress.preparedFuelPack, Is.True);
            Assert.That(progress.credits, Is.Zero);
        }

        [Test]
        public void OlderServerProfileCanBeReadForWalletMigration()
        {
            var old = JsonUtility.FromJson<PlayerTraitProgress>(
                "{\"level\":3,\"ranks\":[],\"credits\":null,\"walletVersion\":0}");
            Assert.That(old.level, Is.EqualTo(3));
            Assert.That(old.walletVersion, Is.Zero);
        }
    }
}
