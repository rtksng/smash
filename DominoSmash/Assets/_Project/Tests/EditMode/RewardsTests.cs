using System;
using System.Collections.Generic;
using DominoSmash.Levels;
using DominoSmash.Meta;
using NUnit.Framework;

namespace DominoSmash.Tests.EditMode
{
    /// <summary>The 7-day login reward track and achievements (<c>Rewards.cs</c>).</summary>
    public sealed class RewardsTests
    {
        private SaveData _data;
        private ManualClock _clock;
        private WalletService _wallet;
        private InventoryService _inventory;
        private DailyRewards _daily;

        [SetUp]
        public void SetUp()
        {
            _data = new SaveData();
            _clock = new ManualClock { UtcNow = new DateTime(2026, 9, 14, 9, 0, 0, DateTimeKind.Utc) };
            _wallet = new WalletService(_data);
            _inventory = new InventoryService(_data);
            _daily = new DailyRewards(_data, _clock);
        }

        private static AchievementDef Def(string id)
        {
            return Array.Find(AchievementService.All, d => d.Id == id);
        }

        [Test]
        public void FirstClaim_GrantsTheFirstTrackReward()
        {
            Assert.IsTrue(_daily.CanClaim);
            Assert.IsTrue(_daily.TryClaim(_wallet, _inventory, out RewardBundle reward));

            Assert.AreEqual(DailyRewards.Track[0].Coins, reward.Coins);
            Assert.AreEqual(reward.Coins, _wallet.Coins);
            Assert.AreEqual(1, _daily.TrackPosition);
            Assert.AreEqual(1, _data.daily.totalClaims);
            Assert.AreEqual(_daily.Today, _data.daily.lastClaimDay);
        }

        [Test]
        public void SecondClaimOnTheSameUtcDay_IsRefused()
        {
            Assert.IsTrue(_daily.TryClaim(_wallet, _inventory, out _));
            _clock.Advance(TimeSpan.FromHours(14)); // 23:00, still the same UTC day

            Assert.IsFalse(_daily.CanClaim);
            Assert.IsFalse(_daily.TryClaim(_wallet, _inventory, out _));
            Assert.AreEqual(DailyRewards.Track[0].Coins, _wallet.Coins);
        }

        [Test]
        public void DailyClaims_WalkTheTrack_AndWrapAfterSevenDays()
        {
            int expectedCoins = 0;
            var expectedBoosters = new Dictionary<string, int>();
            for (int day = 0; day <= DailyRewards.TrackLength; day++)
            {
                RewardBundle expected = DailyRewards.Track[day % DailyRewards.TrackLength];
                Assert.AreEqual(expected.Coins, _daily.NextReward.Coins, "Preview for day " + day);
                Assert.IsTrue(_daily.TryClaim(_wallet, _inventory, out RewardBundle reward), "Day " + day);
                Assert.AreEqual(expected.Coins, reward.Coins, "Day " + day);
                Assert.AreEqual(expected.BoosterId, reward.BoosterId, "Day " + day);

                expectedCoins += expected.Coins;
                if (!string.IsNullOrEmpty(expected.BoosterId))
                {
                    expectedBoosters.TryGetValue(expected.BoosterId, out int count);
                    expectedBoosters[expected.BoosterId] = count + expected.BoosterCount;
                }

                _clock.Advance(TimeSpan.FromDays(1));
            }

            Assert.AreEqual(expectedCoins, _wallet.Coins);
            foreach (KeyValuePair<string, int> booster in expectedBoosters) Assert.AreEqual(booster.Value, _inventory.Count(booster.Key), booster.Key);
            Assert.AreEqual(1, _daily.TrackPosition, "Eight claims wrap the seven-step track once");
        }

        [Test]
        public void MissedDays_PauseTheTrack_InsteadOfResettingIt()
        {
            _daily.TryClaim(_wallet, _inventory, out _);
            _clock.Advance(TimeSpan.FromDays(1));
            _daily.TryClaim(_wallet, _inventory, out _);
            _clock.Advance(TimeSpan.FromDays(5));

            Assert.IsTrue(_daily.TryClaim(_wallet, _inventory, out RewardBundle reward));
            Assert.AreEqual(DailyRewards.Track[2].Coins, reward.Coins, "The third claim gets the third reward, gap or not");
            Assert.AreEqual(DailyRewards.Track[2].BoosterId, reward.BoosterId);
            Assert.AreEqual(3, _daily.TrackPosition);
        }

        [Test]
        public void ClockMovedBackwards_GrantsNoExtraClaim()
        {
            _daily.TryClaim(_wallet, _inventory, out _);
            _clock.UtcNow = _clock.UtcNow.AddDays(-3);

            Assert.IsFalse(_daily.CanClaim);
            Assert.IsFalse(_daily.TryClaim(_wallet, _inventory, out _));
        }

        [Test]
        public void TimeUntilNextClaim_CountsDownToUtcMidnight()
        {
            Assert.AreEqual(TimeSpan.Zero, _daily.TimeUntilNextClaim, "A claim is available now");
            _daily.TryClaim(_wallet, _inventory, out _); // at 09:00 UTC
            Assert.AreEqual(TimeSpan.FromHours(15), _daily.TimeUntilNextClaim);
        }

        // ------------------------------------------------------------------ achievements

        [Test]
        public void Achievement_UnlocksOnce_WhenItsGoalIsReached()
        {
            var achievements = new AchievementService(_data, _clock);
            CollectionAssert.IsEmpty(achievements.Evaluate(), "Nothing is earned on a fresh save");

            _data.stats.levelsWon = 1;
            List<AchievementDef> unlocked = achievements.Evaluate();

            Assert.AreEqual(1, unlocked.Count);
            Assert.AreEqual("first_win", unlocked[0].Id);
            Assert.IsTrue(achievements.State("first_win").unlocked);
            Assert.AreEqual("2026-09-14T09:00:00Z", achievements.State("first_win").unlockedUtc);
            CollectionAssert.IsEmpty(achievements.Evaluate(), "Unlocked achievements are not reported again");
        }

        [Test]
        public void AchievementReward_CanBeClaimedExactlyOnce()
        {
            var achievements = new AchievementService(_data, _clock);
            Assert.IsFalse(achievements.TryClaim("first_win", _wallet), "A locked achievement cannot be claimed");

            _data.stats.levelsWon = 1;
            achievements.Evaluate();
            Assert.AreEqual(1, achievements.UnclaimedCount);

            Assert.IsTrue(achievements.TryClaim("first_win", _wallet));
            Assert.IsFalse(achievements.TryClaim("first_win", _wallet));
            Assert.IsFalse(achievements.TryClaim("no_such_achievement", _wallet));
            Assert.AreEqual(Def("first_win").RewardCoins, _wallet.Coins);
            Assert.AreEqual(0, achievements.UnclaimedCount);
        }

        [Test]
        public void AchievementProgress_IsCappedAtTheGoal()
        {
            var achievements = new AchievementService(_data, _clock);
            _data.stats.objectsBroken = 150;

            Assert.AreEqual(100, achievements.Progress(Def("breaker_100")));
            Assert.AreEqual(150, achievements.Progress(Def("breaker_1000")));
        }

        [Test]
        public void CampaignAchievements_ReadTheBoundProgression()
        {
            LevelCatalog catalog = TestData.Catalog(1, 3);
            var progression = new ProgressionService(_data, catalog, null, _clock);
            var achievements = new AchievementService(_data, _clock);
            achievements.Bind(progression);

            foreach (string id in progression.Order) progression.RecordOutcome(new LevelOutcome { LevelId = id, Victory = true, Stars = 3 });
            List<AchievementDef> unlocked = achievements.Evaluate();

            Assert.IsTrue(unlocked.Exists(d => d.Id == "world_complete"), "Finishing every catalog level completes the campaign");
            Assert.AreEqual(9, achievements.Progress(Def("stars_30")));
        }
    }
}
