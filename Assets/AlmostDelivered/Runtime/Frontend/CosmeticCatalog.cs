using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace AlmostDelivered.Frontend
{
    public enum CosmeticCategory
    {
        CharacterColor, CharacterPattern, CargoColor, CargoPattern, HubDecoration
    }

    public enum CosmeticSource { Starter, Shop, LimitedReward }

    public sealed class CosmeticOption
    {
        public readonly string Id;
        public readonly string Name;
        public readonly Color Tint;
        public readonly CosmeticSource Source;

        public CosmeticOption(string id, string name, Color tint, CosmeticSource source = CosmeticSource.Starter)
        {
            Id = id;
            Name = name;
            Tint = tint;
            Source = source;
        }
    }

    /// <summary>Stable IDs let future shop and event rewards join the same cosmetic menu.</summary>
    public static class CosmeticCatalog
    {
        private static readonly CosmeticOption[] CharacterColors =
        {
            new CosmeticOption("crew.teal", "작업복 청록", new Color(.05f, .55f, .62f)),
            new CosmeticOption("crew.cocoa", "코코아", new Color(.55f, .27f, .21f)),
            new CosmeticOption("crew.mint", "민트", new Color(.32f, .73f, .56f))
        };
        private static readonly CosmeticOption[] CargoColors =
        {
            new CosmeticOption("cargo.steel", "강철빛", new Color(.18f, .28f, .38f)),
            new CosmeticOption("cargo.orange", "출고 주황", new Color(.82f, .38f, .16f)),
            new CosmeticOption("cargo.green", "탐사 녹색", new Color(.4f, .58f, .29f))
        };
        private static readonly CosmeticOption[] CharacterPatterns =
        {
            new CosmeticOption("pattern.solid", "단색", Color.white),
            new CosmeticOption("pattern.stripe", "사선 줄무늬", Color.white),
            new CosmeticOption("pattern.dot", "점무늬", Color.white)
        };
        private static readonly CosmeticOption[] CargoPatterns =
        {
            new CosmeticOption("pattern.solid", "단색", Color.white),
            new CosmeticOption("pattern.stripe", "사선 줄무늬", Color.white),
            new CosmeticOption("pattern.dot", "점무늬", Color.white),
            new CosmeticOption("pattern.chevron", "전진 표식", Color.white),
            new CosmeticOption("pattern.hazard", "경고 띠", Color.white)
        };
        private static readonly CosmeticOption[] Decorations =
        {
            new CosmeticOption("decor.standard", "회사 표준 기지", Color.white),
            new CosmeticOption("decor.neon", "네온 야간 기지", Color.white),
            new CosmeticOption("decor.garden", "우주 온실 기지", Color.white)
        };

        public static IReadOnlyList<CosmeticOption> Options(CosmeticCategory category)
        {
            switch (category)
            {
                case CosmeticCategory.CharacterColor: return CharacterColors;
                case CosmeticCategory.CharacterPattern: return CharacterPatterns;
                case CosmeticCategory.CargoPattern: return CargoPatterns;
                case CosmeticCategory.CargoColor: return CargoColors;
                default: return Decorations;
            }
        }

        public static CosmeticOption Find(CosmeticCategory category, string id)
        {
            foreach (var option in Options(category))
                if (option.Id == id) return option;
            return null;
        }

        public static bool IsUnlocked(CosmeticOption option, string accountId,
            ICosmeticEntitlements entitlements = null) => option != null &&
            (option.Source == CosmeticSource.Starter ||
             (entitlements != null && entitlements.Owns(accountId, option.Id)));
    }

    /// <summary>The future account service can verify shop and limited reward ownership.</summary>
    public interface ICosmeticEntitlements
    {
        bool Owns(string accountId, string cosmeticId);
    }

    [Serializable]
    public sealed class CosmeticLoadout
    {
        public string characterColorId = "crew.teal";
        public string characterPatternId = "pattern.solid";
        public string cargoColorId = "cargo.steel";
        public string cargoPatternId = "pattern.solid";
        public string hubDecorationId = "decor.standard";

        public string Get(CosmeticCategory category)
        {
            switch (category)
            {
                case CosmeticCategory.CharacterColor: return characterColorId;
                case CosmeticCategory.CharacterPattern: return characterPatternId;
                case CosmeticCategory.CargoColor: return cargoColorId;
                case CosmeticCategory.CargoPattern: return cargoPatternId;
                default: return hubDecorationId;
            }
        }

        public void Set(CosmeticCategory category, string id)
        {
            switch (category)
            {
                case CosmeticCategory.CharacterColor: characterColorId = id; break;
                case CosmeticCategory.CharacterPattern: characterPatternId = id; break;
                case CosmeticCategory.CargoColor: cargoColorId = id; break;
                case CosmeticCategory.CargoPattern: cargoPatternId = id; break;
                default: hubDecorationId = id; break;
            }
        }
    }

    /// <summary>Local prototype persistence, isolated by the current account ID.</summary>
    public static class CosmeticProfileStore
    {
        public static ICosmeticEntitlements Entitlements { get; set; }

        public static CosmeticLoadout Load(string accountId)
        {
            var json = PlayerPrefs.GetString(Key(accountId), string.Empty);
            CosmeticLoadout loadout = null;
            if (!string.IsNullOrEmpty(json))
            {
                try { loadout = JsonUtility.FromJson<CosmeticLoadout>(json); }
                catch (ArgumentException) { }
            }
            return Sanitize(loadout ?? new CosmeticLoadout(), accountId);
        }

        public static bool Equip(string accountId, CosmeticLoadout loadout,
            CosmeticCategory category, string id)
        {
            var option = CosmeticCatalog.Find(category, id);
            if (!CosmeticCatalog.IsUnlocked(option, accountId, Entitlements)) return false;
            loadout.Set(category, id);
            PlayerPrefs.SetString(Key(accountId), JsonUtility.ToJson(Sanitize(loadout, accountId)));
            PlayerPrefs.Save();
            return true;
        }

        private static CosmeticLoadout Sanitize(CosmeticLoadout loadout, string accountId)
        {
            foreach (CosmeticCategory category in Enum.GetValues(typeof(CosmeticCategory)))
            {
                var option = CosmeticCatalog.Find(category, loadout.Get(category));
                if (!CosmeticCatalog.IsUnlocked(option, accountId, Entitlements))
                    loadout.Set(category, CosmeticCatalog.Options(category)[0].Id);
            }
            return loadout;
        }

        private static string Key(string accountId)
        {
            if (string.IsNullOrWhiteSpace(accountId))
                throw new ArgumentException("Account ID is required.", nameof(accountId));
            using (var sha = SHA256.Create())
            {
                var hash = sha.ComputeHash(Encoding.UTF8.GetBytes(accountId));
                return "AlmostDelivered.Cosmetics.v1." +
                    BitConverter.ToString(hash, 0, 12).Replace("-", string.Empty);
            }
        }
    }
}
