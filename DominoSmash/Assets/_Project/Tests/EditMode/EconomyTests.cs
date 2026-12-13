using System.Collections.Generic;
using DominoSmash.Core;
using DominoSmash.Meta;
using NUnit.Framework;

namespace DominoSmash.Tests.EditMode
{
    public sealed class EconomyTests
    {
        private SaveData _data;
        private EventBus _bus;
        private WalletService _wallet;
        private InventoryService _inventory;
        private List<CoinsChanged> _coinEvents;
        private List<InventoryChanged> _inventoryEvents;

        [SetUp]
        public void SetUp()
        {
            _data = new SaveData();
            _bus = new EventBus();
            _wallet = new WalletService(_data, _bus);
            _inventory = new InventoryService(_data, _bus);
            _coinEvents = new List<CoinsChanged>();
            _inventoryEvents = new List<InventoryChanged>();
            _bus.Subscribe<CoinsChanged>(e => _coinEvents.Add(e));
            _bus.Subscribe<InventoryChanged>(e => _inventoryEvents.Add(e));
        }

        // ------------------------------------------------------------------ coins

        [Test]
        public void Earn_AddsCoins_AndTracksLifetimeEarnings()
        {
            _wallet.Earn(120, "level");
            _wallet.Earn(30, "daily");

            Assert.AreEqual(150, _wallet.Coins);
            Assert.AreEqual(150, _data.wallet.lifetimeEarned);
        }

        [TestCase(0)]
        [TestCase(-25)]
        public void Earn_NonPositiveAmount_IsIgnored(int amount)
        {
            _wallet.Earn(amount, "bogus");

            Assert.AreEqual(0, _wallet.Coins);
            Assert.IsEmpty(_coinEvents);
        }

        [Test]
        public void Earn_IsCappedAtTheMaximumBalance()
        {
            _data.wallet.coins = 9999990;
            _wallet.Earn(500, "big win");
            Assert.AreEqual(9999999, _wallet.Coins);
        }

        [Test]
        public void TrySpend_WithinBalance_DeductsAndTracksLifetimeSpend()
        {
            _wallet.Earn(100, "seed");

            Assert.IsTrue(_wallet.TrySpend(60, "shop"));
            Assert.AreEqual(40, _wallet.Coins);
            Assert.AreEqual(60, _data.wallet.lifetimeSpent);
        }

        [Test]
        public void TrySpend_MoreThanBalance_FailsAndLeavesBalanceUnchanged()
        {
            _wallet.Earn(50, "seed");
            _coinEvents.Clear();

            Assert.IsFalse(_wallet.TrySpend(51, "shop"));
            Assert.AreEqual(50, _wallet.Coins);
            Assert.AreEqual(0, _data.wallet.lifetimeSpent);
            Assert.IsEmpty(_coinEvents, "A failed spend must not announce a balance change");
        }

        [Test]
        public void TrySpend_NegativeAmount_CannotMintCoins()
        {
            _wallet.Earn(10, "seed");

            Assert.IsFalse(_wallet.TrySpend(-100, "exploit"));
            Assert.AreEqual(10, _wallet.Coins);
        }

        [Test]
        public void CanAfford_MatchesTheBalance()
        {
            _wallet.Earn(40, "seed");

            Assert.IsTrue(_wallet.CanAfford(40));
            Assert.IsFalse(_wallet.CanAfford(41));
            Assert.IsFalse(_wallet.CanAfford(-1));
        }

        [Test]
        public void Balance_NeverGoesNegative_OverManyRandomEarnsAndSpends()
        {
            var random = new DeterministicRandom(4242UL);
            int expected = 0;
            for (int i = 0; i < 2000; i++)
            {
                int amount = random.Range(-20, 200);
                if (random.Chance(0.5f))
                {
                    _wallet.Earn(amount, "earn");
                    if (amount > 0) expected += amount;
                }
                else if (_wallet.TrySpend(amount, "spend"))
                {
                    expected -= amount;
                }

                Assert.GreaterOrEqual(_wallet.Coins, 0, "step " + i);
                Assert.AreEqual(expected, _wallet.Coins, "step " + i);
            }
        }

        [Test]
        public void CoinChanges_PublishNewBalanceDeltaAndReason()
        {
            _wallet.Earn(75, "level");
            _wallet.TrySpend(25, "booster:heavy_ball");

            Assert.AreEqual(2, _coinEvents.Count);
            Assert.AreEqual(75, _coinEvents[0].Coins);
            Assert.AreEqual(75, _coinEvents[0].Delta);
            Assert.AreEqual("level", _coinEvents[0].Reason);
            Assert.AreEqual(50, _coinEvents[1].Coins);
            Assert.AreEqual(-25, _coinEvents[1].Delta);
            Assert.AreEqual("booster:heavy_ball", _coinEvents[1].Reason);
        }

        // ------------------------------------------------------------------ boosters

        [Test]
        public void AddBooster_Accumulates_CapsAtMaxStack_AndPublishesCounts()
        {
            _inventory.Add(BoosterIds.HeavyBall, 3);
            _inventory.Add(BoosterIds.HeavyBall, 2);
            Assert.AreEqual(5, _inventory.Count(BoosterIds.HeavyBall));

            _inventory.Add(BoosterIds.HeavyBall, 500);
            Assert.AreEqual(InventoryService.MaxStack, _inventory.Count(BoosterIds.HeavyBall));
            Assert.AreEqual(InventoryService.MaxStack, _inventoryEvents[_inventoryEvents.Count - 1].Count);
        }

        [Test]
        public void TryConsume_UsesOneBooster_AndFailsWhenNoneAreLeft()
        {
            _inventory.Add(BoosterIds.HeavyBall, 1);

            Assert.IsTrue(_inventory.TryConsume(BoosterIds.HeavyBall));
            Assert.IsFalse(_inventory.TryConsume(BoosterIds.HeavyBall));
            Assert.IsFalse(_inventory.TryConsume(BoosterIds.SecondShot), "A booster never owned cannot be used");
            Assert.AreEqual(0, _inventory.Count(BoosterIds.HeavyBall), "Counts never go negative");
            Assert.AreEqual(1, _data.stats.boostersUsed);
        }

        [Test]
        public void GrantStarterPack_GivesStarterAmountsOnlyOnce()
        {
            _inventory.GrantStarterPack();
            _inventory.GrantStarterPack();

            foreach (BoosterDef booster in BoosterCatalog.All)
            {
                Assert.AreEqual(booster.StarterAmount, _inventory.Count(booster.Id), booster.Id);
            }
        }

        [Test]
        public void TryBuyWithCoins_ChargesThePrice_AndAddsOneBooster()
        {
            BoosterDef heavy = BoosterCatalog.Get(BoosterIds.HeavyBall);
            _wallet.Earn(heavy.CoinPrice + 5, "seed");

            Assert.IsTrue(_inventory.TryBuyWithCoins(BoosterIds.HeavyBall, _wallet));
            Assert.AreEqual(5, _wallet.Coins);
            Assert.AreEqual(1, _inventory.Count(BoosterIds.HeavyBall));
        }

        [Test]
        public void TryBuyWithCoins_WhenUnaffordable_ChangesNothing()
        {
            BoosterDef shot = BoosterCatalog.Get(BoosterIds.SecondShot);
            _wallet.Earn(shot.CoinPrice - 1, "seed");

            Assert.IsFalse(_inventory.TryBuyWithCoins(BoosterIds.SecondShot, _wallet));
            Assert.AreEqual(shot.CoinPrice - 1, _wallet.Coins);
            Assert.AreEqual(0, _inventory.Count(BoosterIds.SecondShot));
        }

        [Test]
        public void TryBuyWithCoins_FullStackOrUnknownBooster_DoesNotCharge()
        {
            _wallet.Earn(1000, "seed");
            _inventory.Add(BoosterIds.HeavyBall, InventoryService.MaxStack);

            Assert.IsFalse(_inventory.TryBuyWithCoins(BoosterIds.HeavyBall, _wallet));
            Assert.IsFalse(_inventory.TryBuyWithCoins("no_such_booster", _wallet));
            Assert.IsFalse(_inventory.TryBuyWithCoins(BoosterIds.LongSight, _wallet), "Retired boosters are not sold");
            Assert.AreEqual(1000, _wallet.Coins);
        }

        [Test]
        public void RetiredLongSight_IsNeitherSoldNorGiven()
        {
            Assert.IsNull(BoosterCatalog.Get(BoosterIds.LongSight));
            CollectionAssert.DoesNotContain(BoosterIds.All, BoosterIds.LongSight);
            foreach (ProductDef product in ProductCatalog.All)
            {
                foreach (KeyValuePair<string, int> booster in product.Boosters)
                {
                    Assert.AreNotEqual(BoosterIds.LongSight, booster.Key, product.Id);
                    Assert.IsNotNull(BoosterCatalog.Get(booster.Key), product.Id + " grants an unknown booster");
                }
            }

            foreach (RewardBundle reward in DailyRewards.Track)
            {
                Assert.AreNotEqual(BoosterIds.LongSight, reward.BoosterId);
                if (!string.IsNullOrEmpty(reward.BoosterId)) Assert.IsNotNull(BoosterCatalog.Get(reward.BoosterId), reward.BoosterId);
            }
        }

        // ------------------------------------------------------------------ purchases (transaction log)

        [Test]
        public void PurchaseGrant_SameTransactionTwice_PaysOnce()
        {
            var purchases = new PurchaseProcessor(_data, _wallet, _inventory, _bus);

            Assert.IsTrue(purchases.Grant(ProductCatalog.CoinsSmall, "tx-1"));
            Assert.IsFalse(purchases.Grant(ProductCatalog.CoinsSmall, "tx-1"), "A re-delivered transaction must not pay twice");

            Assert.AreEqual(ProductCatalog.Get(ProductCatalog.CoinsSmall).Coins, _wallet.Coins);
            CollectionAssert.AreEqual(new[] { "tx-1" }, _data.processedTransactions);
        }

        [Test]
        public void PurchaseGrant_NonConsumable_IsOwnedOnlyOnce()
        {
            var purchases = new PurchaseProcessor(_data, _wallet, _inventory, _bus);

            Assert.IsTrue(purchases.Grant(ProductCatalog.RemoveAds, "tx-a"));
            Assert.IsFalse(purchases.Grant(ProductCatalog.RemoveAds, "tx-b"));
            Assert.AreEqual(1, _data.ownedProducts.FindAll(id => id == ProductCatalog.RemoveAds).Count);
        }

        [Test]
        public void PurchaseGrant_BoosterBundle_AddsEveryBooster_AndPublishesOneEvent()
        {
            var granted = new List<PurchaseGranted>();
            _bus.Subscribe<PurchaseGranted>(e => granted.Add(e));
            var purchases = new PurchaseProcessor(_data, _wallet, _inventory, _bus);

            Assert.IsTrue(purchases.Grant(ProductCatalog.BoosterBundle, "tx-9"));

            foreach (KeyValuePair<string, int> booster in ProductCatalog.Get(ProductCatalog.BoosterBundle).Boosters)
            {
                Assert.AreEqual(booster.Value, _inventory.Count(booster.Key), booster.Key);
            }

            Assert.AreEqual(1, granted.Count);
            Assert.AreEqual(ProductCatalog.BoosterBundle, granted[0].ProductId);
        }

        [Test]
        public void PurchaseGrant_UnknownProduct_GrantsNothing()
        {
            var purchases = new PurchaseProcessor(_data, _wallet, _inventory, _bus);

            Assert.IsFalse(purchases.Grant("dominosmash.unknown", "tx-x"));
            Assert.AreEqual(0, _wallet.Coins);
            Assert.IsEmpty(_data.processedTransactions);
        }
    }
}
