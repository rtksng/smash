using System;
using System.Collections.Generic;
using DominoSmash.Core;
using DominoSmash.Levels;
using DominoSmash.Meta;
using NUnit.Framework;

namespace DominoSmash.Tests.EditMode
{
    /// <summary>The <see cref="MetaGame"/> facade wired over an in-memory save and a manual clock.</summary>
    public sealed class MetaGameTests
    {
        private MemorySaveStorage _storage;
        private ManualClock _clock;
        private LevelCatalog _catalog;

        [SetUp]
        public void SetUp()
        {
            _storage = new MemorySaveStorage();
            _clock = new ManualClock { UtcNow = new DateTime(2026, 10, 3, 18, 0, 0, DateTimeKind.Utc) };
            _catalog = TestData.Catalog(2, 3);
        }

        /// <summary>Starts a session the way the app does: a new save system over the (shared) storage.</summary>
        private MetaGame Boot()
        {
            return new MetaGame(new SaveSystem(_storage, _clock), _catalog, new EventBus(), _clock);
        }

        private static LevelOutcome Win(string levelId, int stars)
        {
            return new LevelOutcome { LevelId = levelId, Victory = true, Stars = stars, Destruction = 0.5f, Seconds = 9f };
        }

        [Test]
        public void NewPlayer_GetsTheStarterBoosters_AndIsAskedForConsent()
        {
            MetaGame meta = Boot();

            foreach (BoosterDef booster in BoosterCatalog.All) Assert.AreEqual(booster.StarterAmount, meta.Inventory.Count(booster.Id), booster.Id);
            Assert.IsTrue(meta.NeedsConsent);
            Assert.AreEqual(1, meta.Data.stats.sessions);
            Assert.AreEqual(0, meta.Wallet.Coins);
        }

        [Test]
        public void ReturningPlayer_DoesNotGetTheStarterPackAgain()
        {
            MetaGame first = Boot();
            Assert.IsTrue(first.Inventory.TryConsume(BoosterIds.HeavyBall));
            Assert.IsTrue(first.SaveSystem.Save());

            MetaGame second = Boot();

            Assert.AreEqual(SaveLoadSource.Primary, second.SaveSystem.LoadedFrom);
            Assert.AreEqual(BoosterCatalog.Get(BoosterIds.HeavyBall).StarterAmount - 1, second.Inventory.Count(BoosterIds.HeavyBall));
            Assert.AreEqual(2, second.Data.stats.sessions);
        }

        [Test]
        public void SetConsent_IsRecordedAndPersisted()
        {
            MetaGame meta = Boot();
            meta.SetConsent(true, false, false);

            Assert.IsFalse(meta.NeedsConsent);
            Assert.IsTrue(meta.Analytics.Enabled);
            Assert.AreEqual("2026-10-03T18:00:00Z", meta.Data.consent.answeredUtc);

            MetaGame reloaded = Boot();
            Assert.IsFalse(reloaded.NeedsConsent);
            Assert.IsTrue(reloaded.Data.consent.analytics);
            Assert.IsFalse(reloaded.Data.consent.personalizedAds);
            Assert.IsTrue(reloaded.Analytics.Enabled, "Analytics consent is restored on the next session");
        }

        [Test]
        public void FinishCampaignLevel_Win_PaysCoins_UnlocksNext_AndCountsTowardAdPacing()
        {
            MetaGame meta = Boot();

            LevelReward reward = meta.FinishCampaignLevel(Win(TestData.LevelId(1, 1), 3), "campaign");

            Assert.AreEqual(ProgressionService.FirstClearCoins + 3 * ProgressionService.CoinsPerNewStar, reward.Coins);
            Assert.AreEqual(reward.Coins, meta.Wallet.Coins);
            Assert.IsTrue(meta.Progression.IsUnlocked(TestData.LevelId(1, 2)));
            Assert.AreEqual(1, meta.Data.ads.levelsSinceInterstitial);
            Assert.IsTrue(meta.Achievements.State("first_win").unlocked);
        }

        [Test]
        public void FinishCampaignLevel_Loss_PaysNothing_AndDoesNotCountTowardAds()
        {
            MetaGame meta = Boot();

            LevelReward reward = meta.FinishCampaignLevel(new LevelOutcome { LevelId = TestData.LevelId(1, 1), Victory = false }, "campaign");

            Assert.AreEqual(0, reward.Coins);
            Assert.AreEqual(0, meta.Wallet.Coins);
            Assert.AreEqual(0, meta.Data.ads.levelsSinceInterstitial);
            Assert.AreEqual(1, meta.Data.stats.levelsLost);
        }

        [Test]
        public void FinishSideLevel_CountsStats_ButNotCampaignProgress()
        {
            MetaGame meta = Boot();

            meta.FinishSideLevel(Win(TestData.LevelId(2, 3), 3));

            Assert.AreEqual(1, meta.Data.stats.levelsWon);
            Assert.AreEqual(0, meta.Progression.CompletedCount);
            Assert.AreEqual(0, meta.Wallet.Coins);
            Assert.AreEqual(1, meta.Data.ads.levelsSinceInterstitial);
        }

        [Test]
        public void RecordEndlessRun_KeepsTheBestDepthAndScore()
        {
            MetaGame meta = Boot();
            var pool = new List<EndlessEntry>
            {
                new EndlessEntry { LevelId = TestData.LevelId(1, 1), Difficulty = 1 },
                new EndlessEntry { LevelId = TestData.LevelId(1, 2), Difficulty = 2 }
            };

            var good = new EndlessRun(pool, 1UL);
            good.RecordWin(3, 1f);
            good.RecordWin(3, 1f);
            good.End();
            meta.RecordEndlessRun(good);

            var worse = new EndlessRun(pool, 2UL);
            worse.RecordWin(1, 0f);
            worse.End();
            meta.RecordEndlessRun(worse);

            Assert.AreEqual(2, meta.Data.stats.endlessBestDepth);
            Assert.AreEqual(good.Score, meta.Data.stats.endlessBestScore);
            Assert.AreEqual(2, meta.Data.challenges.endlessRuns);
        }
    }
}
