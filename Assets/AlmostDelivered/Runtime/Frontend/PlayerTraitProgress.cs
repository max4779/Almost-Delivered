using System;
using System.Collections.Generic;
using UnityEngine;

namespace AlmostDelivered.Frontend
{
    [Serializable]
    public sealed class PlayerTraitRank
    {
        public string id;
        public int rank;
    }

    [Serializable]
    public sealed class PlayerTraitProgress
    {
        public int level = 1;
        public List<PlayerTraitRank> ranks = new List<PlayerTraitRank>();
        public int credits = 30;
        public int walletVersion = 1;
        public int preparedTurrets;
        public int preparedShields;
        public int preparedCargoShields;
        public bool preparedFuelPack;
        public List<string> paidMissionIds = new List<string>();

        public void MergePaidMissionIds(IEnumerable<string> ids)
        {
            if (ids == null) return;
            if (paidMissionIds == null) paidMissionIds = new List<string>();
            foreach (var id in ids)
            {
                if (!Guid.TryParseExact(id, "N", out _) || paidMissionIds.Contains(id)) continue;
                paidMissionIds.Add(id);
                if (paidMissionIds.Count > 64) paidMissionIds.RemoveAt(0);
            }
        }

        public int SpentPoints
        {
            get
            {
                var sum = 0;
                foreach (var definition in PlayerTraitCatalog.All) sum += Rank(definition.Id);
                return sum;
            }
        }

        public int AvailablePoints => Mathf.Max(0,
            Mathf.Min(PlayerTraitCatalog.TotalPointLimit, Mathf.Max(1, level)) - SpentPoints);

        public int Rank(string id)
        {
            var definition = PlayerTraitCatalog.Find(id);
            if (ranks == null || definition == null) return 0;
            foreach (var entry in ranks)
                if (entry != null && string.Equals(entry.id, id, StringComparison.Ordinal))
                    return Mathf.Clamp(entry.rank, 0, definition.MaxRank);
            return 0;
        }

        public int CategoryPoints(PlayerTraitCategory category)
        {
            var sum = 0;
            foreach (var definition in PlayerTraitCatalog.All)
                if (definition.Category == category) sum += Rank(definition.Id);
            return sum;
        }

        public bool CanInvest(string id)
        {
            var definition = PlayerTraitCatalog.Find(id);
            return definition != null && Rank(id) < definition.MaxRank &&
                   (definition.RequiredTraitId == null || Rank(definition.RequiredTraitId) >= definition.RequiredRank) &&
                   CategoryPoints(definition.Category) < PlayerTraitCatalog.CategoryPointLimit &&
                   AvailablePoints > 0;
        }

        public bool TryInvest(string id)
        {
            if (!CanInvest(id)) return false;
            if (ranks == null) ranks = new List<PlayerTraitRank>();
            foreach (var entry in ranks)
            {
                if (entry == null || !string.Equals(entry.id, id, StringComparison.Ordinal)) continue;
                entry.rank++;
                return true;
            }
            ranks.Add(new PlayerTraitRank { id = id, rank = 1 });
            return true;
        }

        public bool GrantLevel()
        {
            if (level >= PlayerTraitCatalog.TotalPointLimit) return false;
            level = Mathf.Max(1, level) + 1;
            return true;
        }

        public bool TryBuySupport(string id, int cost)
        {
            if (cost <= 0 || credits < cost) return false;
            if (id == "support.turret")
            {
                if (preparedTurrets >= 2) return false;
                preparedTurrets++;
            }
            else if (id == "support.shield")
            {
                if (preparedShields >= 9) return false;
                preparedShields++;
            }
            else if (id == "support.cargo_shield")
            {
                if (preparedCargoShields >= 1) return false;
                preparedCargoShields++;
            }
            else return false;
            credits -= cost;
            return true;
        }

        public bool TakePreparedSupport(out int turrets, out int shields)
        {
            return TakePreparedSupport(out turrets, out shields, out _);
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
            if (turrets < 0 || shields < 0 || cargoShields < 0 ||
                turretCost <= 0 || shieldCost <= 0 || cargoShieldCost <= 0 || fuelPackCost <= 0 ||
                preparedTurrets + turrets > 2 || preparedShields + shields > 9 ||
                preparedCargoShields + cargoShields > 1 ||
                fuelPack && preparedFuelPack) return false;
            var total = (long)turrets * turretCost + (long)shields * shieldCost +
                (long)cargoShields * cargoShieldCost + (fuelPack ? fuelPackCost : 0);
            if (total <= 0 || total > credits) return false;
            credits -= (int)total;
            preparedTurrets += turrets;
            preparedShields += shields;
            preparedCargoShields += cargoShields;
            if (fuelPack) preparedFuelPack = true;
            return true;
        }

        public bool TakePreparedSupport(out int turrets, out int shields, out int cargoShields)
        {
            return TakePreparedSupport(out turrets, out shields, out cargoShields, out _);
        }

        public bool TakePreparedSupport(out int turrets, out int shields, out int cargoShields,
            out bool fuelPack)
        {
            turrets = preparedTurrets;
            shields = preparedShields;
            cargoShields = preparedCargoShields;
            fuelPack = preparedFuelPack;
            if (turrets == 0 && shields == 0 && cargoShields == 0 && !fuelPack) return false;
            preparedTurrets = 0;
            preparedShields = 0;
            preparedCargoShields = 0;
            preparedFuelPack = false;
            return true;
        }

        public void ResetRanks() => ranks = new List<PlayerTraitRank>();

        public PlayerTraitProgress Copy() => JsonUtility.FromJson<PlayerTraitProgress>(JsonUtility.ToJson(this));
    }
}
