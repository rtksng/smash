using System;
using System.Collections.Generic;
using DominoSmash.Core;
using DominoSmash.Levels;
using DominoSmash.Meta;
using NUnit.Framework;

namespace DominoSmash.Tests.EditMode
{
    public sealed class ProgressionTests
    {
        private SaveData _data;
        private LevelCatalog _catalog;
        private ManualClock _clock;
        private ProgressionService _progression;

        [SetUp]
        public void SetUp()
        {
            _data = new SaveData();
            _catalog = TestData.Catalog(3, 3);
            _clock = new ManualClock { UtcNow = new DateTime(2026, 5, 1, 10, 0, 0, DateTimeKind.Utc) };
            _progression = new ProgressionService(_data, _catalog, null, _clock);
        }

        private static string L(int world, int index)
        {
            return TestData.LevelId(world, index);
        }

        private LevelReward Win(string levelId, int stars, float destruction = 0.5f, float seconds = 10f)
        {
            return _progression.RecordOutcome(new LevelOutcome { LevelId = levelId, Victory = true, Stars = stars, Destruction = destruction, Seconds = seconds });
        }

        [Test]
        public void FreshSave_OnlyTheFirstLevelIsUnlocked()
        {
            Assert.AreEqual(LevelStatus.Unlocked, _progression.GetStatus(L(1, 1)));
            Assert.AreEqual(LevelStatus.Locked, _progression.GetStatus(L(1, 2)));
            Assert.AreEqual(LevelStatus.Locked, _progression.GetStatus(L(2, 1)));
            Assert.AreEqual(L(1, 1), _progression.NextLevelToPlay());
            Assert.AreEqual(9, _progression.TotalLevels);
            Assert.AreEqual(0, _progression.CompletedCount);
        }

        [Test]
        public void Win_CompletesTheLevel_AndUnlocksOnlyTheNextOne()
        {
            LevelReward reward = Win(L(1, 1), 1);

            Assert.AreEqual(LevelStatus.Completed, _progression.GetStatus(L(1, 1)));
            Assert.AreEqual(LevelStatus.Unlocked, _progression.GetStatus(L(1, 2)));
            Assert.AreEqual(LevelStatus.Locked, _progression.GetStatus(L(1, 3)));
            Assert.IsTrue(reward.FirstCompletion);
            Assert.AreEqual(L(1, 2), reward.UnlockedLevelId);
            Assert.IsFalse(reward.UnlockedWorld);
            Assert.AreEqual(L(1, 2), _progression.NextLevelToPlay());
        }

        [Test]
        public void EveryWin_UnlocksTheFollowingLevel_InCampaignOrder()
        {
            IReadOnlyList<string> order = _progression.Order;
            for (int i = 0; i < order.Count; i++)
            {
                Assert.IsTrue(_progression.IsUnlocked(order[i]), order[i] + " should be unlocked once its predecessor is done");
                if (i + 1 < order.Count) Assert.IsFalse(_progression.IsUnlocked(order[i + 1]), order[i + 1] + " should still be locked");
                Win(order[i], 1);
            }
        }

        [Test]
        public void Loss_NeitherCompletesNorUnlocks()
        {
            LevelReward reward = _progression.RecordOutcome(new LevelOutcome { LevelId = L(1, 1), Victory = false, TargetsCleared = 2 });

            Assert.AreEqual(LevelStatus.Unlocked, _progression.GetStatus(L(1, 1)));
            Assert.AreEqual(LevelStatus.Locked, _progression.GetStatus(L(1, 2)));
            Assert.AreEqual(0, reward.Coins);
            Assert.IsNull(reward.UnlockedLevelId);
            Assert.AreEqual(1, _data.stats.levelsLost);
            Assert.AreEqual(2, _data.stats.targetsCleared);
        }

        [Test]
        public void FirstClear_PaysTheClearBonusPlusStarCoins()
        {
            LevelReward reward = Win(L(1, 1), 2);

            Assert.AreEqual(2, reward.NewStars);
            Assert.AreEqual(ProgressionService.FirstClearCoins + 2 * ProgressionService.CoinsPerNewStar, reward.Coins);
            Assert.IsTrue(reward.NewBest);
        }

        [Test]
        public void WorseResult_NeverLowersStars()
        {
            Win(L(1, 1), 3);
            LevelReward replay = Win(L(1, 1), 1);

            Assert.AreEqual(3, _progression.StarsFor(L(1, 1)));
            Assert.AreEqual(0, replay.NewStars);
            Assert.IsFalse(replay.FirstCompletion);
            Assert.AreEqual(ProgressionService.ReplayWinCoins, replay.Coins);
            Assert.IsNull(replay.UnlockedLevelId, "A replay must not report the unlock again");
        }

        [Test]
        public void BetterResult_RaisesStars_AndPaysOnlyForTheNewStars()
        {
            Win(L(1, 1), 1);
            LevelReward replay = Win(L(1, 1), 3);

            Assert.AreEqual(3, _progression.StarsFor(L(1, 1)));
            Assert.AreEqual(2, replay.NewStars);
            Assert.AreEqual(2 * ProgressionService.CoinsPerNewStar, replay.Coins);
            Assert.AreEqual(1, _data.stats.threeStarLevels);
        }

        [TestCase(0, 1)]
        [TestCase(-4, 1)]
        [TestCase(5, 3)]
        public void WinStars_AreClampedToOneToThree(int reported, int expected)
        {
            Win(L(1, 1), reported);
            Assert.AreEqual(expected, _progression.StarsFor(L(1, 1)));
        }

        [Test]
        public void FinishingAWorld_UnlocksTheNextWorld()
        {
            Assert.IsTrue(_progression.IsWorldUnlocked(1));
            Assert.IsFalse(_progression.IsWorldUnlocked(2));

            Win(L(1, 1), 1);
            Win(L(1, 2), 1);
            Assert.IsFalse(_progression.IsWorldUnlocked(2), "World 2 needs the last level of world 1");

            LevelReward last = Win(L(1, 3), 1);
            Assert.IsTrue(last.UnlockedWorld);
            Assert.AreEqual(L(2, 1), last.UnlockedLevelId);
            Assert.IsTrue(_progression.IsWorldUnlocked(2));
            Assert.IsFalse(_progression.IsWorldUnlocked(3));
            Assert.IsFalse(_progression.IsWorldUnlocked(99), "Unknown worlds are never unlocked");
        }

        [Test]
        public void WholeCampaign_IsReachableWithOneStarPerLevel()
        {
            foreach (string id in _progression.Order) Win(id, 1);

            for (int world = 1; world <= 3; world++) Assert.IsTrue(_progression.IsWorldUnlocked(world), "World " + world);
            Assert.AreEqual(_progression.TotalLevels, _progression.CompletedCount);
            Assert.AreEqual(L(3, 3), _progression.NextLevelToPlay(), "With everything done the last level is offered");
        }

        [Test]
        public void Totals_SumStarsPerWorldAndOverall()
        {
            Win(L(1, 1), 3);
            Win(L(1, 2), 2);
            Win(L(1, 3), 1);
            Win(L(2, 1), 2);

            Assert.AreEqual(6, _progression.WorldStars(1));
            Assert.AreEqual(2, _progression.WorldStars(2));
            Assert.AreEqual(0, _progression.WorldStars(3));
            Assert.AreEqual(8, _progression.TotalStars);
            Assert.AreEqual(4, _progression.CompletedCount);
        }

        [Test]
        public void Totals_IgnoreLevelsThatAreNoLongerInTheCatalog()
        {
            Win(L(1, 1), 2);
            LevelProgress retired = _data.GetOrAddLevel("retired-level");
            retired.completed = true;
            retired.stars = 3;

            Assert.AreEqual(2, _progression.TotalStars);
            Assert.AreEqual(1, _progression.CompletedCount);
            Assert.AreEqual(LevelStatus.Locked, _progression.GetStatus("not-in-catalog"));
        }

        [Test]
        public void SideModeWin_DoesNotTouchCampaignProgress()
        {
            LevelReward reward = _progression.RecordOutcome(new LevelOutcome { LevelId = L(1, 1), Victory = true, Stars = 3 }, campaign: false);

            Assert.AreEqual(0, reward.Coins);
            Assert.AreEqual(LevelStatus.Unlocked, _progression.GetStatus(L(1, 1)));
            Assert.AreEqual(0, _progression.TotalStars);
            Assert.AreEqual(1, _data.stats.levelsWon);
        }

        [Test]
        public void Records_KeepTheBestTimeAndDestruction_AndTheFirstCompletionTime()
        {
            Win(L(1, 1), 1, 0.4f, 12f);
            _clock.Advance(TimeSpan.FromDays(1));
            Win(L(1, 1), 1, 0.9f, 15f);
            Win(L(1, 1), 1, 0.2f, 8f);

            LevelProgress progress = _data.FindLevel(L(1, 1));
            Assert.AreEqual(8f, progress.bestSeconds);
            Assert.AreEqual(0.9f, progress.bestDestruction, 1e-6f);
            Assert.AreEqual(3, progress.wins);
            Assert.AreEqual("2026-05-01T10:00:00Z", progress.firstCompletedUtc);
        }

        [Test]
        public void Win_PublishesLevelProgressChanged()
        {
            var bus = new EventBus();
            var changed = new List<string>();
            bus.Subscribe<LevelProgressChanged>(e => changed.Add(e.LevelId));
            var progression = new ProgressionService(_data, _catalog, bus, _clock);

            progression.RecordOutcome(new LevelOutcome { LevelId = L(1, 1), Victory = true, Stars = 2 });

            CollectionAssert.AreEqual(new[] { L(1, 1) }, changed);
        }
    }
}
