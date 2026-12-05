using System;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace AlmostDelivered.Gameplay.Support
{
    public interface IPlayerMissionSupplyStore
    {
        bool Load(string accountId);
        void Save(string accountId, bool owned);
    }

    public sealed class LocalPlayerMissionSupplyStore : IPlayerMissionSupplyStore
    {
        private const string Prefix = "AlmostDelivered.FuelPack.v1.";

        public bool Load(string accountId) => PlayerPrefs.GetInt(Key(accountId), 0) != 0;

        public void Save(string accountId, bool owned)
        {
            PlayerPrefs.SetInt(Key(accountId), owned ? 1 : 0);
            PlayerPrefs.Save();
        }

        private static string Key(string accountId)
        {
            if (string.IsNullOrWhiteSpace(accountId)) throw new ArgumentException("Account ID is required.");
            using (var sha = SHA256.Create())
                return Prefix + BitConverter.ToString(sha.ComputeHash(
                    Encoding.UTF8.GetBytes(accountId))).Replace("-", string.Empty);
        }
    }

    /// <summary>One per-account fuel pack for the next cargo activation.</summary>
    public sealed class PlayerMissionSupply
    {
        public const int FuelPackCost = 40;
        public const float FuelPackSeconds = 80f;
        private readonly string accountId;
        private readonly IPlayerMissionSupplyStore store;
        public bool HasFuelPack { get; private set; }

        public PlayerMissionSupply(string ownerAccountId, IPlayerMissionSupplyStore supplyStore)
        {
            if (string.IsNullOrWhiteSpace(ownerAccountId)) throw new ArgumentException("Account ID is required.");
            accountId = ownerAccountId;
            store = supplyStore ?? throw new ArgumentNullException(nameof(supplyStore));
            HasFuelPack = store.Load(accountId);
        }

        public bool TryBuy(PlayerSupportWallet wallet)
        {
            if (HasFuelPack || wallet == null || wallet.AccountId != accountId ||
                !wallet.TrySpend(FuelPackCost)) return false;
            HasFuelPack = true;
            store.Save(accountId, true);
            return true;
        }

        public bool TryConsume()
        {
            if (!HasFuelPack) return false;
            HasFuelPack = false;
            store.Save(accountId, false);
            return true;
        }
    }
}
