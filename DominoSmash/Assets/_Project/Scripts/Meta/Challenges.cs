using System;
using System.Collections.Generic;
using DominoSmash.Core;
using DominoSmash.Levels;

namespace DominoSmash.Meta
{
    public enum ChallengeModifier
    {
        None,
        /// <summary>The heavy cannonball is loaded for free.</summary>
        HeavyBall,
        /// <summary>No aim arc at all: read the level and trust your eye.</summary>
        NoArc,
        /// <summary>Win only counts with every chain link triggered.</summary>
        PerfectChain
    }

    public struct DailyChallengeInfo
    {
        public int Day;
        public string LevelId;
        public ChallengeModifier Modifier;
        public bool CompletedToday;
        public int Streak;
    }

    public static class ChallengeText
    {
        public static string Describe(ChallengeModifier modifier)
        {
            switch (modifier)
            {
                case ChallengeModifier.HeavyBall: return "Heavy ball loaded";
                case ChallengeModifier.NoArc: return "No aim arc";
                case ChallengeModifier.PerfectChain: return "Trigger every chain link";
                default: return "Classic rules";
            }
        }
    }

    /// <summary>One shared puzzle per UTC day, chosen deterministically so every player gets the same one.</summary>
    public sealed class ChallengeService
    {
        public const int DailyCoins = 50;
        private readonly SaveData _data;
        private readonly LevelCatalog _catalog;
        private readonly IClock _clock;

        public ChallengeService(SaveData data, LevelCatalog catalog, IClock clock = null)
        {
            _data = data;
            _catalog = catalog;
            _clock = clock ?? SystemClock.Instance;
        }

        public DailyChallengeInfo Today()
        {
            int day = DayIndex.From(_clock.UtcNow);
            List<string> pool = _catalog.dailyPool != null && _catalog.dailyPool.Count > 0 ? _catalog.dailyPool : _catalog.OrderedLevelIds();
            var info = new DailyChallengeInfo { Day = day, Streak = _data.challenges.dailyStreak };
            if (pool.Count == 0) return info;
            var random = new DeterministicRandom(DeterministicRandom.HashString("daily/" + day));
            info.LevelId = pool[random.Range(0, pool.Count)];
            info.Modifier = (ChallengeModifier)random.Range(0, 4);
            info.CompletedToday = _data.challenges.dailyLastCompletedDay == day;
            return info;
        }

        /// <summary>Records a daily win; returns coins granted (only the first win each day pays).</summary>
        public int CompleteDaily(int stars, WalletService wallet)
        {
            DailyChallengeInfo today = Today();
            // A clock set back to an earlier day pays nothing: daily rewards only move forward in time.
            if (today.Day < _data.challenges.dailyLastCompletedDay) return 0;
            if (today.CompletedToday)
            {
                _data.challenges.dailyBestStars = Math.Max(_data.challenges.dailyBestStars, stars);
                return 0;
            }

            bool consecutive = _data.challenges.dailyLastCompletedDay == today.Day - 1;
            _data.challenges.dailyStreak = consecutive ? _data.challenges.dailyStreak + 1 : 1;
            _data.challenges.dailyLastCompletedDay = today.Day;
            _data.challenges.dailyBestStars = stars;
            _data.stats.dailyChallengesCompleted++;
            int coins = DailyCoins + 10 * Math.Max(0, stars - 1);
            wallet.Earn(coins, "daily_challenge");
            return coins;
        }
    }

    public struct EndlessEntry
    {
        public string LevelId;
        public int Difficulty;
    }

    /// <summary>
    /// Endless mode: an unbroken run through validated levels of rising difficulty, chosen from a seeded shuffle.
    /// The run ends at the first failure (one optional revive).
    /// </summary>
    public sealed class EndlessRun
    {
        private readonly List<EndlessEntry> _pool;
        private readonly DeterministicRandom _random;
        private readonly HashSet<string> _used = new HashSet<string>();

        public int Depth { get; private set; }
        public int Score { get; private set; }
        public string Current { get; private set; }
        public bool Revived { get; private set; }
        public bool Over { get; private set; }

        public EndlessRun(IEnumerable<EndlessEntry> pool, ulong seed)
        {
            _pool = new List<EndlessEntry>(pool);
            _pool.Sort((a, b) => a.Difficulty != b.Difficulty ? a.Difficulty.CompareTo(b.Difficulty) : string.CompareOrdinal(a.LevelId, b.LevelId));
            _random = new DeterministicRandom(seed);
        }

        public int PoolSize => _pool.Count;

        /// <summary>Picks the next level: a window over the difficulty-sorted pool that slides as depth grows.</summary>
        public string Advance()
        {
            if (_pool.Count == 0) return null;
            if (_used.Count >= _pool.Count) _used.Clear();
            float progress = Math.Min(1f, Depth / 25f);
            int center = (int)(progress * (_pool.Count - 1));
            int window = Math.Max(4, _pool.Count / 6);
            int start = Math.Max(0, center - window / 2);
            int end = Math.Min(_pool.Count, start + window);
            for (int attempt = 0; attempt < 32; attempt++)
            {
                EndlessEntry pick = _pool[_random.Range(start, end)];
                if (_used.Contains(pick.LevelId)) continue;
                _used.Add(pick.LevelId);
                Current = pick.LevelId;
                return Current;
            }

            for (int i = 0; i < _pool.Count; i++)
            {
                if (_used.Contains(_pool[i].LevelId)) continue;
                _used.Add(_pool[i].LevelId);
                Current = _pool[i].LevelId;
                return Current;
            }

            return Current;
        }

        public int RecordWin(int stars, float destruction)
        {
            Depth++;
            int gained = 100 * stars + (int)(destruction * 50f) + Depth * 10;
            Score += gained;
            return gained;
        }

        public bool CanRevive => !Revived && !Over;

        public void Revive()
        {
            Revived = true;
        }

        public void End()
        {
            Over = true;
        }
    }
}
