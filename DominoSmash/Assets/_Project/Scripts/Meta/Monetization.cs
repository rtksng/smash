using System;
using System.Collections.Generic;
using DominoSmash.Core;

namespace DominoSmash.Meta
{
    public enum AdFormat
    {
        Interstitial,
        Rewarded
    }

    public enum AdResultKind
    {
        Completed,
        Skipped,
        Failed,
        NotReady
    }

    public struct AdResult
    {
        public AdFormat Format;
        public string Placement;
        public AdResultKind Kind;
        public bool RewardEarned => Format == AdFormat.Rewarded && Kind == AdResultKind.Completed;
    }

    /// <summary>Ads mediation boundary (LevelPlay/AppLovin MAX/AdMob adapters implement this).</summary>
    public interface IAdsService
    {
        bool IsSimulated { get; }
        bool IsReady(AdFormat format);
        void Show(AdFormat format, string placement, Action<AdResult> done);
        void SetPersonalized(bool personalized);
    }

    /// <summary>
    /// Stand-in used in the editor, tests and builds without an ads SDK. The UI shows its placeholder (clearly
    /// labelled as a simulated ad) through <see cref="Presenting"/>.
    /// </summary>
    public sealed class SimulatedAdsService : IAdsService
    {
        public bool IsSimulated => true;
        public bool Personalized { get; private set; }
        public bool Available = true;
        public int ShowCount { get; private set; }

        /// <summary>Raised when an ad should be displayed: (format, placement, finish callback(completed)).</summary>
        public event Action<AdFormat, string, Action<bool>> Presenting;

        public bool IsReady(AdFormat format)
        {
            return Available;
        }

        public void Show(AdFormat format, string placement, Action<AdResult> done)
        {
            if (!Available)
            {
                done?.Invoke(new AdResult { Format = format, Placement = placement, Kind = AdResultKind.NotReady });
                return;
            }

            ShowCount++;
            if (Presenting == null)
            {
                done?.Invoke(new AdResult { Format = format, Placement = placement, Kind = AdResultKind.Completed });
                return;
            }

            Presenting(format, placement, completed => done?.Invoke(new AdResult
            {
                Format = format, Placement = placement, Kind = completed ? AdResultKind.Completed : AdResultKind.Skipped
            }));
        }

        public void SetPersonalized(bool personalized)
        {
            Personalized = personalized;
        }
    }

    /// <summary>
    /// Ethical ad pacing. Interstitials: never in the first levels, never after a failure, never twice within
    /// the cooldown, never mid-level, never for players who bought "Remove Ads". Rewarded ads: always optional,
    /// clearly labelled, capped per day.
    /// </summary>
    public sealed class AdPolicy
    {
        public int FirstInterstitialAfterLevel = 8;
        public int LevelsBetweenInterstitials = 3;
        public int CooldownSeconds = 180;
        public int MaxRewardedPerDay = 12;

        private readonly SaveData _data;
        private readonly IClock _clock;

        public AdPolicy(SaveData data, IClock clock = null)
        {
            _data = data;
            _clock = clock ?? SystemClock.Instance;
        }

        public bool AdsRemoved => _data.ownedProducts.Contains(ProductCatalog.RemoveAds);

        /// <summary>Call after each finished level; returns true when an interstitial may be shown now.</summary>
        public bool ShouldShowInterstitial(bool lastAttemptWon, int completedLevels)
        {
            if (AdsRemoved || !lastAttemptWon) return false;
            if (completedLevels < FirstInterstitialAfterLevel) return false;
            if (_data.ads.levelsSinceInterstitial < LevelsBetweenInterstitials) return false;
            long now = DayIndex.UnixSeconds(_clock.UtcNow);
            long last = _data.ads.lastInterstitialUnixSeconds;
            // A clock set backwards (now < last) also blocks, so time manipulation never yields more ads.
            if (last > 0 && (now - last < CooldownSeconds)) return false;
            return true;
        }

        public void NoteLevelFinished()
        {
            _data.ads.levelsSinceInterstitial++;
        }

        public void NoteInterstitialShown()
        {
            _data.ads.levelsSinceInterstitial = 0;
            _data.ads.lastInterstitialUnixSeconds = DayIndex.UnixSeconds(_clock.UtcNow);
        }

        public bool CanOfferRewarded()
        {
            RollDay();
            return _data.ads.rewardedToday < MaxRewardedPerDay;
        }

        public void NoteRewardedShown()
        {
            RollDay();
            _data.ads.rewardedToday++;
        }

        private void RollDay()
        {
            int today = DayIndex.From(_clock.UtcNow);
            // Only a later day starts a new count: a clock set backwards keeps the current tally, so changing the
            // device time never yields extra rewarded ads.
            if (today > _data.ads.rewardedDay)
            {
                _data.ads.rewardedDay = today;
                _data.ads.rewardedToday = 0;
            }
        }
    }

    public struct StoreProduct
    {
        public string Id;
        public ProductKind Kind;
        public string Title;
        public string Description;
        public string LocalizedPrice;
        public bool Available;
    }

    public enum PurchaseStatus
    {
        Succeeded,
        Cancelled,
        Failed,
        Pending,
        AlreadyOwned,
        Unavailable
    }

    public struct PurchaseResult
    {
        public string ProductId;
        public PurchaseStatus Status;
        public string TransactionId;
        public string Error;
    }

    /// <summary>In-app purchase boundary (a Unity IAP adapter implements this).</summary>
    public interface IStoreService
    {
        bool IsSimulated { get; }
        bool IsReady { get; }
        IReadOnlyList<StoreProduct> Products { get; }
        void Initialize(Action<bool> done);
        void Purchase(string productId, Action<PurchaseResult> done);
        void RestorePurchases(Action<bool, List<string>> done);
    }

    /// <summary>
    /// Development store: purchases complete immediately with fake transaction ids. Builds made with
    /// <c>DS_RELEASE_STORE</c> refuse simulated purchases so a misconfigured release cannot grant free items.
    /// </summary>
    public sealed class SimulatedStoreService : IStoreService
    {
        private readonly List<StoreProduct> _products = new List<StoreProduct>();
        private readonly List<string> _owned = new List<string>();
        private int _counter;

        public bool IsSimulated => true;
        public bool IsReady { get; private set; }
        public IReadOnlyList<StoreProduct> Products => _products;
        public bool FailNext;

        public void Initialize(Action<bool> done)
        {
            _products.Clear();
            for (int i = 0; i < ProductCatalog.All.Length; i++)
            {
                ProductDef def = ProductCatalog.All[i];
                _products.Add(new StoreProduct
                {
                    Id = def.Id, Kind = def.Kind, Title = def.Title, Description = def.Description,
                    LocalizedPrice = def.FallbackPrice + " (test)", Available = true
                });
            }

            IsReady = true;
            done?.Invoke(true);
        }

        public void Purchase(string productId, Action<PurchaseResult> done)
        {
#if DS_RELEASE_STORE
            done?.Invoke(new PurchaseResult { ProductId = productId, Status = PurchaseStatus.Unavailable, Error = "Store not configured" });
#else
            ProductDef def = ProductCatalog.Get(productId);
            if (def == null)
            {
                done?.Invoke(new PurchaseResult { ProductId = productId, Status = PurchaseStatus.Unavailable, Error = "Unknown product" });
                return;
            }

            if (FailNext)
            {
                FailNext = false;
                done?.Invoke(new PurchaseResult { ProductId = productId, Status = PurchaseStatus.Failed, Error = "Simulated failure" });
                return;
            }

            if (def.Kind == ProductKind.NonConsumable && _owned.Contains(productId))
            {
                done?.Invoke(new PurchaseResult { ProductId = productId, Status = PurchaseStatus.AlreadyOwned });
                return;
            }

            if (def.Kind == ProductKind.NonConsumable) _owned.Add(productId);
            _counter++;
            done?.Invoke(new PurchaseResult { ProductId = productId, Status = PurchaseStatus.Succeeded, TransactionId = "SIM-" + productId + "-" + _counter });
#endif
        }

        public void RestorePurchases(Action<bool, List<string>> done)
        {
            done?.Invoke(true, new List<string>(_owned));
        }
    }

    public struct PurchaseGranted
    {
        public string ProductId;
        public int Coins;
    }

    /// <summary>
    /// Grants entitlements exactly once per transaction id (purchases can be re-delivered by stores after a
    /// crash). Receipt validation must happen server-side for real-money builds; see Docs/Deployment.md.
    /// </summary>
    public sealed class PurchaseProcessor
    {
        private readonly SaveData _data;
        private readonly WalletService _wallet;
        private readonly InventoryService _inventory;
        private readonly EventBus _bus;

        public PurchaseProcessor(SaveData data, WalletService wallet, InventoryService inventory, EventBus bus = null)
        {
            _data = data;
            _wallet = wallet;
            _inventory = inventory;
            _bus = bus;
        }

        public bool Grant(string productId, string transactionId)
        {
            ProductDef def = ProductCatalog.Get(productId);
            if (def == null) return false;
            if (!string.IsNullOrEmpty(transactionId))
            {
                if (_data.processedTransactions.Contains(transactionId)) return false;
                _data.processedTransactions.Add(transactionId);
            }

            if (def.Kind == ProductKind.NonConsumable)
            {
                if (_data.ownedProducts.Contains(def.Id)) return false;
                _data.ownedProducts.Add(def.Id);
            }

            if (def.Coins > 0) _wallet.Earn(def.Coins, "purchase:" + def.Id);
            for (int i = 0; i < def.Boosters.Count; i++) _inventory.Add(def.Boosters[i].Key, def.Boosters[i].Value);
            _bus?.Publish(new PurchaseGranted { ProductId = def.Id, Coins = def.Coins });
            return true;
        }

        public void ApplyRestored(List<string> ownedProductIds)
        {
            if (ownedProductIds == null) return;
            for (int i = 0; i < ownedProductIds.Count; i++)
            {
                ProductDef def = ProductCatalog.Get(ownedProductIds[i]);
                if (def != null && def.Kind == ProductKind.NonConsumable && !_data.ownedProducts.Contains(def.Id))
                {
                    _data.ownedProducts.Add(def.Id);
                    _bus?.Publish(new PurchaseGranted { ProductId = def.Id });
                }
            }
        }
    }
}
