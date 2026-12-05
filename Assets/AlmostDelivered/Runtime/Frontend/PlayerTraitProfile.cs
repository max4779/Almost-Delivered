using System;
using AlmostDelivered.Combat;
using AlmostDelivered.Gameplay;
using AlmostDelivered.Gameplay.Support;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AlmostDelivered.Frontend
{
    /// <summary>One player's traits. Network code must bind each spawned player to its authenticated account.</summary>
    public sealed class PlayerTraitProfile : MonoBehaviour
    {
        private IPlayerTraitStore store;
        private PlayerTraitProgress progress;
        private float baseMaximumHealth;
        private bool isLocalOwner;

        public string AccountId { get; private set; }
        public bool IsLocalOwner => isLocalOwner;
        public PlayerTraitProgress Progress => progress;
        public event Action Changed;
        public event Action<PlayerTraitProgress> Committed;

        private void Awake()
        {
            var health = GetComponent<ActorHealth>();
            baseMaximumHealth = health != null ? health.MaxHealth : 100f;
        }

        public void EnsureLocalAccount()
        {
            if (progress == null) BindLocalAccount(LocalPlayerAccount.CurrentAccountId);
        }

        public void BindLocalAccount(string accountId, IPlayerTraitStore accountStore = null)
        {
            if (string.IsNullOrWhiteSpace(accountId)) throw new ArgumentException("Account ID is required.", nameof(accountId));
            AccountId = accountId;
            isLocalOwner = true;
            store = accountStore ?? new LocalPlayerTraitStore();
            var loaded = store.Load(accountId);
            progress = Sanitize(loaded, accountId);
            if (loaded != null && loaded.SpentPoints != progress.SpentPoints)
                store.Save(accountId, progress.Copy());
            ApplyModifiers();
            Changed?.Invoke();
        }

        public void BindRemoteAccount(string accountId, PlayerTraitProgress replicatedProgress)
        {
            if (string.IsNullOrWhiteSpace(accountId)) throw new ArgumentException("Account ID is required.", nameof(accountId));
            AccountId = accountId;
            isLocalOwner = false;
            store = null;
            progress = Sanitize(replicatedProgress, accountId);
            ApplyModifiers();
            Changed?.Invoke();
        }

        public void ApplyServerSnapshot(string accountId, PlayerTraitProgress serverProgress)
        {
            if (!isLocalOwner || string.IsNullOrWhiteSpace(accountId)) return;
            var needsWalletMigration = serverProgress != null && serverProgress.walletVersion < 1;
            if (needsWalletMigration && progress != null && progress.walletVersion == 1)
            {
                serverProgress.credits = progress.credits;
                serverProgress.preparedTurrets = progress.preparedTurrets;
                serverProgress.preparedShields = progress.preparedShields;
                serverProgress.preparedCargoShields = progress.preparedCargoShields;
                serverProgress.preparedFuelPack = progress.preparedFuelPack;
                serverProgress.walletVersion = 1;
            }
            AccountId = accountId;
            var localPaidIds = progress?.paidMissionIds;
            progress = Sanitize(serverProgress, accountId);
            progress.MergePaidMissionIds(localPaidIds);
            store = new LocalPlayerTraitStore();
            store.Save(accountId, progress.Copy());
            ApplyModifiers();
            Changed?.Invoke();
            if (needsWalletMigration) Committed?.Invoke(progress.Copy());
        }

        public bool TryInvest(string id)
        {
            if (!CanEditInHub() || !progress.TryInvest(id)) return false;
            Commit();
            return true;
        }

        public bool ResetInHub()
        {
            if (!CanEditInHub() || progress.SpentPoints == 0) return false;
            progress.ResetRanks();
            Commit();
            return true;
        }

        /// <summary>Prototype reward hook. An online server must award levels and send an authoritative snapshot.</summary>
        public bool GrantMissionLevel()
        {
            if (!isLocalOwner || progress == null || !progress.GrantLevel()) return false;
            Commit();
            return true;
        }

        public bool SettleMissionReward(string runId, int credits, bool completed)
        {
            if (!isLocalOwner || progress == null ||
                !Guid.TryParseExact(runId, "N", out _) || credits < 0 ||
                credits > 1000000 - progress.credits) return false;
            if (progress.paidMissionIds == null)
                progress.paidMissionIds = new System.Collections.Generic.List<string>();
            if (progress.paidMissionIds.Contains(runId)) return false;
            progress.credits += credits;
            if (completed) progress.GrantLevel();
            progress.MergePaidMissionIds(new[] { runId });
            Commit();
            return true;
        }

        public bool SetCredits(int credits)
        {
            if (!isLocalOwner || progress == null || credits < 0 || credits > 1000000) return false;
            if (progress.credits == credits) return true;
            progress.credits = credits;
            Commit();
            return true;
        }

        public bool TryBuySupport(string id, int cost)
        {
            if (!CanEditInHub() || !progress.TryBuySupport(id, cost)) return false;
            Commit();
            return true;
        }

        public bool TryBuySupportBatch(int turrets, int shields, int cargoShields,
            int turretCost, int shieldCost, int cargoShieldCost)
        {
            return TryBuySupportBatch(turrets, shields, cargoShields, false,
                turretCost, shieldCost, cargoShieldCost, 40);
        }

        public bool TryBuySupportBatch(int turrets, int shields, int cargoShields,
            bool fuelPack, int turretCost, int shieldCost, int cargoShieldCost, int fuelPackCost)
        {
            if (!CanEditInHub() || !progress.TryBuySupportBatch(turrets, shields, cargoShields,
                    fuelPack, turretCost, shieldCost, cargoShieldCost, fuelPackCost)) return false;
            Commit();
            return true;
        }

        public void TakePreparedSupport(out int turrets, out int shields)
        {
            TakePreparedSupport(out turrets, out shields, out _);
        }

        public void TakePreparedSupport(out int turrets, out int shields, out int cargoShields)
        {
            TakePreparedSupport(out turrets, out shields, out cargoShields, out _);
        }

        public void TakePreparedSupport(out int turrets, out int shields, out int cargoShields,
            out bool fuelPack)
        {
            turrets = shields = cargoShields = 0;
            fuelPack = false;
            if (!isLocalOwner || progress == null ||
                !progress.TakePreparedSupport(out turrets, out shields, out cargoShields,
                    out fuelPack))
                return;
            Commit();
        }

        public bool HasMilestone(int level) => progress != null && progress.level >= level;

        public float EscortSpeedMultiplier => GrowthMultiplier("escort.lead") *
            (HasMilestone(15) ? 1.2f : 1f);
        public float RepairMultiplier => GrowthMultiplier("escort.repair") *
            (HasMilestone(15) ? 1.2f : 1f);
        public int SyringeCapacity => 2 + (progress != null &&
            progress.Rank("survival.syringe_pocket") > 0 ? 1 : 0) +
            (HasMilestone(5) ? 1 : 0);

        public void ApplyModifiers()
        {
            if (progress == null) return;
            var health = GetComponent<ActorHealth>();
            if (health != null)
                health.ConfigureMaximum(baseMaximumHealth * GrowthMultiplier("survival.armor"),
                    preserveRatio: true);
            GetComponent<RangedAttackController>()?.SetTraitModifiers(
                GrowthMultiplier("combat.cargo_fire") * (HasMilestone(10) ? 1.25f : 1f),
                2f - GrowthMultiplier("combat.counter"));
            GetComponent<MeleeAttackController>()?.SetTraitModifiers(
                GrowthMultiplier("combat.cargo_fire") * (HasMilestone(10) ? 1.25f : 1f),
                2f - GrowthMultiplier("combat.counter"));
            GetComponent<PlayerMobility>()?.SetTraitRecoveryMultiplier(
                GrowthMultiplier("survival.mobility"));
        }

        private float GrowthMultiplier(string id)
        {
            var rank = progress != null ? progress.Rank(id) : 0;
            var definition = PlayerTraitCatalog.Find(id);
            return rank == 0 || definition == null ? 1f :
                1f + definition.FirstRankBonus + (rank - 1) * definition.LaterRankBonus;
        }

        private bool CanEditInHub() => isLocalOwner && progress != null &&
            SceneManager.GetActiveScene().name == GameSceneFlow.DepartureHubScene;

        private void Commit()
        {
            store.Save(AccountId, progress.Copy());
            ApplyModifiers();
            Changed?.Invoke();
            Committed?.Invoke(progress.Copy());
        }

        private static PlayerTraitProgress Sanitize(PlayerTraitProgress source, string accountId)
        {
            var clean = new PlayerTraitProgress();
            if (source == null) return clean;
            clean.level = Mathf.Clamp(source.level, 1, PlayerTraitCatalog.TotalPointLimit);
            clean.credits = source.walletVersion < 1
                ? new LocalPlayerSupportStore().Load(accountId)
                : Mathf.Clamp(source.credits, 0, 1000000);
            clean.preparedTurrets = source.walletVersion < 1 ? 0 :
                Mathf.Clamp(source.preparedTurrets, 0, 2);
            clean.preparedShields = source.walletVersion < 1 ? 0 :
                Mathf.Clamp(source.preparedShields, 0, 9);
            clean.preparedCargoShields = source.walletVersion < 1 ? 0 :
                Mathf.Clamp(source.preparedCargoShields, 0, 1);
            clean.preparedFuelPack = source.walletVersion >= 1 && source.preparedFuelPack;
            clean.walletVersion = 1;
            clean.MergePaidMissionIds(source.paidMissionIds);
            foreach (var definition in PlayerTraitCatalog.All)
            {
                var rank = source.Rank(definition.Id);
                for (var i = 0; i < rank && clean.TryInvest(definition.Id); i++) { }
            }
            return clean;
        }
    }
}
