using System;
using System.Collections.Generic;
using DominoSmash.Core;

namespace DominoSmash.Meta
{
    public static class BoosterIds
    {
        /// <summary>Heavier, larger cannonball for one attempt.</summary>
        public const string HeavyBall = "heavy_ball";
        /// <summary>
        /// Retired: the full aim path is now shown to everyone. Kept only so saves that still hold some can be
        /// refunded (<see cref="MigrationV2ToV3"/>); nothing grants or sells it any more.
        /// </summary>
        public const string LongSight = "long_sight";
        /// <summary>One extra shot in the same attempt.</summary>
        public const string SecondShot = "second_shot";

        /// <summary>Coins refunded for each retired Long Sight (its last shop price).</summary>
        public const int LongSightRefundCoins = 40;

        public static readonly string[] All = { HeavyBall, SecondShot };
    }

    public sealed class BoosterDef
    {
        public string Id;
        public string Name;
        public string Description;
        public int CoinPrice;
        public int StarterAmount;
    }

    public static class BoosterCatalog
    {
        public static readonly BoosterDef[] All =
        {
            new BoosterDef { Id = BoosterIds.HeavyBall, Name = "Heavy Ball", Description = "A bigger, heavier cannonball for this attempt.", CoinPrice = 60, StarterAmount = 2 },
            new BoosterDef { Id = BoosterIds.SecondShot, Name = "Second Shot", Description = "Fire one more ball before the level is judged.", CoinPrice = 80, StarterAmount = 1 }
        };

        public static BoosterDef Get(string id)
        {
            for (int i = 0; i < All.Length; i++)
            {
                if (All[i].Id == id) return All[i];
            }

            return null;
        }
    }

    public struct CoinsChanged
    {
        public int Coins;
        public int Delta;
        public string Reason;
    }

    public struct InventoryChanged
    {
        public string Id;
        public int Count;
    }

    /// <summary>Soft currency. Coins are earned only by playing; nothing in the campaign requires them.</summary>
    public sealed class WalletService
    {
        private readonly SaveData _data;
        private readonly EventBus _bus;

        public WalletService(SaveData data, EventBus bus = null)
        {
            _data = data;
            _bus = bus;
        }

        public int Coins => _data.wallet.coins;

        public void Earn(int amount, string reason)
        {
            if (amount <= 0) return;
            int before = _data.wallet.coins;
            _data.wallet.coins = (int)Math.Min((long)before + amount, 9999999);
            int added = _data.wallet.coins - before;
            _data.wallet.lifetimeEarned += added;
            _bus?.Publish(new CoinsChanged { Coins = _data.wallet.coins, Delta = added, Reason = reason });
        }

        public bool CanAfford(int amount)
        {
            return amount >= 0 && _data.wallet.coins >= amount;
        }

        public bool TrySpend(int amount, string reason)
        {
            if (amount < 0 || _data.wallet.coins < amount) return false;
            _data.wallet.coins -= amount;
            _data.wallet.lifetimeSpent += amount;
            _bus?.Publish(new CoinsChanged { Coins = _data.wallet.coins, Delta = -amount, Reason = reason });
            return true;
        }
    }

    public sealed class InventoryService
    {
        public const int MaxStack = 99;
        private readonly SaveData _data;
        private readonly EventBus _bus;

        public InventoryService(SaveData data, EventBus bus = null)
        {
            _data = data;
            _bus = bus;
        }

        private InventoryEntry Find(string id)
        {
            for (int i = 0; i < _data.inventory.Count; i++)
            {
                if (_data.inventory[i].id == id) return _data.inventory[i];
            }

            return null;
        }

        public int Count(string id)
        {
            return Find(id)?.count ?? 0;
        }

        public void Add(string id, int amount)
        {
            if (amount <= 0 || string.IsNullOrEmpty(id)) return;
            InventoryEntry entry = Find(id);
            if (entry == null)
            {
                entry = new InventoryEntry { id = id };
                _data.inventory.Add(entry);
            }

            entry.count = Math.Min(MaxStack, entry.count + amount);
            _bus?.Publish(new InventoryChanged { Id = id, Count = entry.count });
        }

        public bool TryConsume(string id)
        {
            InventoryEntry entry = Find(id);
            if (entry == null || entry.count <= 0) return false;
            entry.count--;
            _data.stats.boostersUsed++;
            _bus?.Publish(new InventoryChanged { Id = id, Count = entry.count });
            return true;
        }

        /// <summary>Gives the starter boosters once (on a fresh save).</summary>
        public void GrantStarterPack()
        {
            for (int i = 0; i < BoosterCatalog.All.Length; i++)
            {
                BoosterDef booster = BoosterCatalog.All[i];
                if (Find(booster.Id) == null) Add(booster.Id, booster.StarterAmount);
            }
        }

        public bool TryBuyWithCoins(string boosterId, WalletService wallet)
        {
            BoosterDef booster = BoosterCatalog.Get(boosterId);
            if (booster == null || Count(boosterId) >= MaxStack) return false;
            if (!wallet.TrySpend(booster.CoinPrice, "booster:" + boosterId)) return false;
            Add(boosterId, 1);
            return true;
        }
    }

    public enum ProductKind
    {
        Consumable,
        NonConsumable
    }

    /// <summary>
    /// Real-money catalogue. Prices shown to players always come from the store (localized); the values here
    /// are only what is granted. No random rewards, no timers that pressure a purchase.
    /// </summary>
    public sealed class ProductDef
    {
        public string Id;
        public ProductKind Kind;
        public string Title;
        public string Description;
        public string FallbackPrice;
        public int Coins;
        public List<KeyValuePair<string, int>> Boosters = new List<KeyValuePair<string, int>>();
        public bool RemovesAds;
    }

    public static class ProductCatalog
    {
        public const string RemoveAds = "dominosmash.remove_ads";
        public const string CoinsSmall = "dominosmash.coins_small";
        public const string CoinsLarge = "dominosmash.coins_large";
        public const string BoosterBundle = "dominosmash.booster_bundle";

        public static readonly ProductDef[] All =
        {
            new ProductDef
            {
                Id = RemoveAds, Kind = ProductKind.NonConsumable, Title = "Remove Ads", FallbackPrice = "$2.99",
                Description = "No more between-level ads. Optional reward videos stay available.", RemovesAds = true
            },
            new ProductDef
            {
                Id = CoinsSmall, Kind = ProductKind.Consumable, Title = "Pouch of Coins", FallbackPrice = "$0.99",
                Description = "300 coins.", Coins = 300
            },
            new ProductDef
            {
                Id = CoinsLarge, Kind = ProductKind.Consumable, Title = "Chest of Coins", FallbackPrice = "$4.99",
                Description = "1800 coins.", Coins = 1800
            },
            new ProductDef
            {
                // Long Sight left the bundle when it was retired; its three were worth 120 coins at shop price.
                Id = BoosterBundle, Kind = ProductKind.Consumable, Title = "Booster Bundle", FallbackPrice = "$1.99",
                Description = "3 of each booster and 120 coins.", Coins = 120,
                Boosters = new List<KeyValuePair<string, int>>
                {
                    new KeyValuePair<string, int>(BoosterIds.HeavyBall, 3),
                    new KeyValuePair<string, int>(BoosterIds.SecondShot, 3)
                }
            }
        };

        public static ProductDef Get(string id)
        {
            for (int i = 0; i < All.Length; i++)
            {
                if (All[i].Id == id) return All[i];
            }

            return null;
        }
    }
}
