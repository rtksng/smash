using System;
using System.Collections.Generic;
using DominoSmash.Levels;
using DominoSmash.Meta;
using NUnit.Framework;

namespace DominoSmash.Tests.EditMode
{
    /// <summary>Daily challenge selection and rewards, plus the seeded endless-run picker (<c>Challenges.cs</c>).</summary>
    public sealed class DailyChallengeTests
    {
        private LevelCatalog _catalog;
        private List<string> _pool;

        [SetUp]
        public void SetUp()
        {
            _catalog = TestData.Catalog(4, 10);
            // Like the shipped catalog, the daily pool leaves out the first world.
            for (int world = 2; world <= 4; world++) _catalog.dailyPool.AddRange(_catalog.FindWorld(world).levels);
            _pool = new List<string>(_catalog.dailyPool);
        }

        private static ManualClock At(int year, int month, int day, int hour = 12, int minute = 0, int second = 0)
        {
            return new ManualClock { UtcNow = new DateTime(year, month, day, hour, minute, second, DateTimeKind.Utc) };
        }

        private DailyChallengeInfo TodayAt(ManualClock clock, SaveData data = null)
        {
            return new ChallengeService(data ?? new SaveData(), _catalog, clock).Today();
        }

        [Test]
        public void SameUtcDate_AlwaysYieldsTheSameChallenge()
        {
            DailyChallengeInfo justAfterMidnight = TodayAt(At(2026, 7, 4, 0, 0, 1));
            DailyChallengeInfo lateEvening = TodayAt(At(2026, 7, 4, 23, 59, 59));
            DailyChallengeInfo otherPlayer = TodayAt(At(2026, 7, 4, 15), new SaveData { installId = "another-player" });

            Assert.IsNotNull(justAfterMidnight.LevelId);
            Assert.AreEqual(justAfterMidnight.Day, lateEvening.Day);
            Assert.AreEqual(justAfterMidnight.LevelId, lateEvening.LevelId);
            Assert.AreEqual(justAfterMidnight.Modifier, lateEvening.Modifier);
            Assert.AreEqual(justAfterMidnight.LevelId, otherPlayer.LevelId, "Every player gets the same puzzle");
            Assert.AreEqual(justAfterMidnight.Modifier, otherPlayer.Modifier);
        }

        [Test]
        public void DifferentDates_GenerallyYieldDifferentChallenges()
        {
            var levels = new HashSet<string>();
            var modifiers = new HashSet<ChallengeModifier>();
            ManualClock clock = At(2026, 3, 1);
            for (int day = 0; day < 60; day++)
            {
                DailyChallengeInfo info = TodayAt(clock);
                levels.Add(info.LevelId);
                modifiers.Add(info.Modifier);
                clock.Advance(TimeSpan.FromDays(1));
            }

            Assert.GreaterOrEqual(levels.Count, 10, "Two months of dailies should spread over many of the 30 pool levels");
            Assert.AreEqual(4, modifiers.Count, "Every modifier should come up within two months");
        }

        [Test]
        public void Selection_OnlyDrawsFromTheDailyPool()
        {
            ManualClock clock = At(2026, 1, 1);
            var seen = new HashSet<string>();
            for (int day = 0; day < 365; day++)
            {
                string id = TodayAt(clock).LevelId;
                CollectionAssert.Contains(_pool, id, "Day " + day);
                seen.Add(id);
                clock.Advance(TimeSpan.FromDays(1));
            }

            Assert.Greater(seen.Count, 1);
        }

        [Test]
        public void EmptyDailyPool_FallsBackToCampaignLevels()
        {
            _catalog.dailyPool.Clear();
            List<string> campaign = _catalog.OrderedLevelIds();
            ManualClock clock = At(2026, 1, 1);
            for (int day = 0; day < 100; day++)
            {
                CollectionAssert.Contains(campaign, TodayAt(clock).LevelId, "Day " + day);
                clock.Advance(TimeSpan.FromDays(1));
            }
        }

        [Test]
        public void EmptyCatalog_HasNoChallenge()
        {
            var service = new ChallengeService(new SaveData(), new LevelCatalog(), At(2026, 1, 1));
            DailyChallengeInfo info = default;

            Assert.DoesNotThrow(() => info = service.Today());
            Assert.IsNull(info.LevelId);
        }

        [Test]
        public void CompleteDaily_PaysOnlyTheFirstWinOfTheDay()
        {
            var data = new SaveData();
            var wallet = new WalletService(data);
            var service = new ChallengeService(data, _catalog, At(2026, 8, 10));

            int first = service.CompleteDaily(3, wallet);
            int second = service.CompleteDaily(3, wallet);

            Assert.AreEqual(ChallengeService.DailyCoins + 20, first, "Base reward plus 10 per star above one");
            Assert.AreEqual(0, second);
            Assert.AreEqual(first, wallet.Coins);
            Assert.IsTrue(service.Today().CompletedToday);
            Assert.AreEqual(1, data.stats.dailyChallengesCompleted);
        }

        [Test]
        public void CompleteDaily_StreakGrowsOnConsecutiveDays_AndRestartsAfterAGap()
        {
            var data = new SaveData();
            var wallet = new WalletService(data);
            ManualClock clock = At(2026, 8, 10);
            var service = new ChallengeService(data, _catalog, clock);

            service.CompleteDaily(1, wallet);
            clock.Advance(TimeSpan.FromDays(1));
            service.CompleteDaily(1, wallet);
            Assert.AreEqual(2, service.Today().Streak);

            clock.Advance(TimeSpan.FromDays(2));
            Assert.IsFalse(service.Today().CompletedToday);
            service.CompleteDaily(1, wallet);
            Assert.AreEqual(1, data.challenges.dailyStreak, "A missed day restarts the streak");
        }

        // ------------------------------------------------------------------ endless runs

        private List<EndlessEntry> EndlessPool()
        {
            var pool = new List<EndlessEntry>();
            for (int i = 0; i < _pool.Count; i++) pool.Add(new EndlessEntry { LevelId = _pool[i], Difficulty = 1 + i % 5 });
            return pool;
        }

        [Test]
        public void EndlessRun_SameSeed_PicksTheSameLevels()
        {
            var a = new EndlessRun(EndlessPool(), 77UL);
            var b = new EndlessRun(EndlessPool(), 77UL);
            for (int i = 0; i < 20; i++)
            {
                Assert.AreEqual(a.Advance(), b.Advance(), "Pick " + i);
                a.RecordWin(2, 0.5f);
                b.RecordWin(2, 0.5f);
            }
        }

        [Test]
        public void EndlessRun_DoesNotRepeatALevelUntilThePoolIsUsedUp()
        {
            List<EndlessEntry> pool = EndlessPool();
            var run = new EndlessRun(pool, 5UL);
            var seen = new HashSet<string>();
            for (int i = 0; i < pool.Count; i++)
            {
                string id = run.Advance();
                Assert.IsTrue(seen.Add(id), id + " repeated at pick " + i);
                run.RecordWin(1, 0.2f);
            }
        }

        [Test]
        public void EndlessRun_EmptyPool_HasNoLevel()
        {
            Assert.IsNull(new EndlessRun(new List<EndlessEntry>(), 1UL).Advance());
        }
    }
}
