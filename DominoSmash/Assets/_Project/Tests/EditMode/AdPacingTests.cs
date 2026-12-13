using System;
using System.Collections.Generic;
using DominoSmash.Meta;
using NUnit.Framework;

namespace DominoSmash.Tests.EditMode
{
    /// <summary>Interstitial pacing, rewarded-ad caps and the ads-removal entitlement (<see cref="AdPolicy"/>).</summary>
    public sealed class AdPacingTests
    {
        private static readonly DateTime Start = new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc);

        private SaveData _data;
        private ManualClock _clock;
        private AdPolicy _policy;

        [SetUp]
        public void SetUp()
        {
            _data = new SaveData();
            _clock = new ManualClock { UtcNow = Start };
            _policy = new AdPolicy(_data, _clock);
        }

        /// <summary>
        /// Mirrors the app: MetaGame counts a won level, then AppRoot asks whether an interstitial may show
        /// (passing the campaign's completed-level count) and records it when shown.
        /// </summary>
        private bool FinishLevel(int completedLevels, bool won = true)
        {
            if (won) _policy.NoteLevelFinished();
            bool show = _policy.ShouldShowInterstitial(won, completedLevels);
            if (show) _policy.NoteInterstitialShown();
            return show;
        }

        /// <summary>Wins campaign levels first..last, ten minutes apart; returns the levels after which an interstitial showed.</summary>
        private List<int> PlayLevels(int first, int last)
        {
            var shownAfter = new List<int>();
            for (int level = first; level <= last; level++)
            {
                _clock.Advance(TimeSpan.FromMinutes(10));
                if (FinishLevel(level)) shownAfter.Add(level);
            }

            return shownAfter;
        }

        [Test]
        public void Defaults_MatchThePacingRules()
        {
            Assert.AreEqual(8, _policy.FirstInterstitialAfterLevel);
            Assert.AreEqual(3, _policy.LevelsBetweenInterstitials);
            Assert.AreEqual(180, _policy.CooldownSeconds);
            Assert.AreEqual(12, _policy.MaxRewardedPerDay);
        }

        [Test]
        public void NoInterstitial_BeforeEightLevelsAreCompleted()
        {
            CollectionAssert.IsEmpty(PlayLevels(1, 7));
        }

        [Test]
        public void FirstInterstitial_AfterTheEighthLevel_ThenEveryThirdLevel()
        {
            CollectionAssert.AreEqual(new[] { 8, 11, 14, 17, 20 }, PlayLevels(1, 20));
        }

        [Test]
        public void Cooldown_BlocksInterstitialsFor180Seconds()
        {
            CollectionAssert.AreEqual(new[] { 8 }, PlayLevels(1, 8), "Setup: first interstitial after level 8");
            DateTime shownAt = _clock.UtcNow;
            for (int level = 9; level <= 11; level++)
            {
                _clock.Advance(TimeSpan.FromSeconds(30));
                Assert.IsFalse(FinishLevel(level), "Level " + level + " finished inside the cooldown");
            }

            _clock.UtcNow = shownAt.AddSeconds(179);
            Assert.IsFalse(_policy.ShouldShowInterstitial(true, 11), "179 s after the last interstitial");
            _clock.UtcNow = shownAt.AddSeconds(180);
            Assert.IsTrue(_policy.ShouldShowInterstitial(true, 11), "180 s after the last interstitial");
        }

        [Test]
        public void NoInterstitial_AfterAFailedAttempt()
        {
            PlayLevels(1, 20);
            for (int i = 0; i < 3; i++) _policy.NoteLevelFinished();
            _clock.Advance(TimeSpan.FromHours(1));

            Assert.IsFalse(_policy.ShouldShowInterstitial(false, 23));
            Assert.IsTrue(_policy.ShouldShowInterstitial(true, 23), "Control: the same state after a win allows one");
        }

        [Test]
        public void ClockMovedBackwards_DoesNotAllowAnEarlyInterstitial()
        {
            CollectionAssert.AreEqual(new[] { 8 }, PlayLevels(1, 8), "Setup");
            for (int i = 0; i < 3; i++) _policy.NoteLevelFinished();

            _clock.UtcNow = _clock.UtcNow.AddDays(-1);

            Assert.IsFalse(_policy.ShouldShowInterstitial(true, 11));
        }

        [Test]
        public void NoInterstitials_WhenRemoveAdsIsOwned()
        {
            _data.ownedProducts.Add(ProductCatalog.RemoveAds);

            Assert.IsTrue(_policy.AdsRemoved);
            CollectionAssert.IsEmpty(PlayLevels(1, 30));
        }

        [Test]
        public void BuyingRemoveAds_StopsFurtherInterstitials()
        {
            var purchases = new PurchaseProcessor(_data, new WalletService(_data), new InventoryService(_data));
            CollectionAssert.AreEqual(new[] { 8 }, PlayLevels(1, 8), "Setup");

            Assert.IsTrue(purchases.Grant(ProductCatalog.RemoveAds, "tx-remove-ads"));

            Assert.IsTrue(_policy.AdsRemoved);
            CollectionAssert.IsEmpty(PlayLevels(9, 30));
        }

        [Test]
        public void RewardedAds_AreCappedAtTwelvePerDay()
        {
            for (int i = 1; i <= 12; i++)
            {
                Assert.IsTrue(_policy.CanOfferRewarded(), "Rewarded ad #" + i + " should be available");
                _policy.NoteRewardedShown();
            }

            Assert.IsFalse(_policy.CanOfferRewarded(), "The 13th rewarded ad of the day must not be offered");
        }

        [Test]
        public void RewardedCap_ResetsOnTheNextUtcDay()
        {
            _clock.UtcNow = new DateTime(2026, 6, 1, 23, 50, 0, DateTimeKind.Utc);
            for (int i = 0; i < 12; i++) _policy.NoteRewardedShown();
            Assert.IsFalse(_policy.CanOfferRewarded());

            _clock.Advance(TimeSpan.FromMinutes(15));

            Assert.IsTrue(_policy.CanOfferRewarded());
            Assert.AreEqual(0, _data.ads.rewardedToday);
        }

        [Test]
        public void RewardedCap_IsNotResetByMovingTheClockBackwards()
        {
            for (int i = 0; i < 12; i++) _policy.NoteRewardedShown();
            Assert.IsFalse(_policy.CanOfferRewarded());

            _clock.UtcNow = Start.AddDays(-1);

            Assert.IsFalse(_policy.CanOfferRewarded(), "Setting the device clock back a day must not grant another 12 rewarded ads");
        }

        [Test]
        public void RewardedAds_StayAvailable_WhenRemoveAdsIsOwned()
        {
            _data.ownedProducts.Add(ProductCatalog.RemoveAds);

            Assert.IsTrue(_policy.CanOfferRewarded(), "Remove Ads keeps the optional reward videos");
        }
    }
}
