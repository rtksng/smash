using System;
using System.Collections.Generic;
using DominoSmash.Core;
using DominoSmash.Levels;
using UnityEngine;

namespace DominoSmash.Meta
{
    /// <summary>Gameplay-independent summary of one finished attempt (mapped from the session's result).</summary>
    public struct LevelOutcome
    {
        public string LevelId;
        public bool Victory;
        public int Stars;
        public float Destruction;
        public float Seconds;
        public int TargetsCleared;
        public int ObjectsBroken;
        public int ShotsUsed;
        public bool AllChainLinks;
        public bool UsedBooster;
    }

    public struct LevelReward
    {
        public int Coins;
        public int NewStars;
        public bool FirstCompletion;
        public bool NewBest;
        public string UnlockedLevelId;
        public bool UnlockedWorld;
    }

    public struct LevelProgressChanged
    {
        public string LevelId;
    }

    public enum LevelStatus
    {
        Locked,
        Unlocked,
        Completed
    }

    /// <summary>
    /// Level unlocking, stars and completion rewards. Progress is linear: finishing a level unlocks the next one,
    /// so the full campaign is reachable without boosters, purchases or star grinding.
    /// </summary>
    public sealed class ProgressionService
    {
        public const int FirstClearCoins = 20;
        public const int CoinsPerNewStar = 10;
        public const int ReplayWinCoins = 3;

        private readonly SaveData _data;
        private readonly LevelCatalog _catalog;
        private readonly List<string> _order;
        private readonly Dictionary<string, int> _indexById = new Dictionary<string, int>();
        private readonly EventBus _bus;
        private readonly IClock _clock;

        public ProgressionService(SaveData data, LevelCatalog catalog, EventBus bus = null, IClock clock = null)
        {
            _data = data;
            _catalog = catalog;
            _bus = bus;
            _clock = clock ?? SystemClock.Instance;
            _order = catalog.OrderedLevelIds();
            for (int i = 0; i < _order.Count; i++) _indexById[_order[i]] = i;
        }

        public LevelCatalog Catalog => _catalog;
        public IReadOnlyList<string> Order => _order;
        public int TotalLevels => _order.Count;

        public LevelStatus GetStatus(string levelId)
        {
            LevelProgress progress = _data.FindLevel(levelId);
            if (progress != null && progress.completed) return LevelStatus.Completed;
            return IsUnlocked(levelId) ? LevelStatus.Unlocked : LevelStatus.Locked;
        }

        public bool IsUnlocked(string levelId)
        {
            if (!_indexById.TryGetValue(levelId, out int index)) return false;
            if (index == 0) return true;
            LevelProgress previous = _data.FindLevel(_order[index - 1]);
            if (previous != null && previous.completed) return true;
            LevelProgress self = _data.FindLevel(levelId);
            return self != null && self.completed;
        }

        public bool IsWorldUnlocked(int worldNumber)
        {
            WorldEntry world = _catalog.FindWorld(worldNumber);
            return world != null && world.levels.Count > 0 && IsUnlocked(world.levels[0]);
        }

        public int StarsFor(string levelId)
        {
            LevelProgress progress = _data.FindLevel(levelId);
            return progress?.stars ?? 0;
        }

        public int TotalStars
        {
            get
            {
                int total = 0;
                for (int i = 0; i < _data.levels.Count; i++)
                {
                    if (_indexById.ContainsKey(_data.levels[i].id)) total += _data.levels[i].stars;
                }

                return total;
            }
        }

        public int WorldStars(int worldNumber)
        {
            WorldEntry world = _catalog.FindWorld(worldNumber);
            if (world == null) return 0;
            int total = 0;
            for (int i = 0; i < world.levels.Count; i++) total += StarsFor(world.levels[i]);
            return total;
        }

        public int CompletedCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _order.Count; i++)
                {
                    LevelProgress progress = _data.FindLevel(_order[i]);
                    if (progress != null && progress.completed) count++;
                }

                return count;
            }
        }

        /// <summary>The first unlocked level that is not completed yet (or the last level when all are done).</summary>
        public string NextLevelToPlay()
        {
            for (int i = 0; i < _order.Count; i++)
            {
                if (GetStatus(_order[i]) == LevelStatus.Unlocked) return _order[i];
            }

            return _order.Count > 0 ? _order[_order.Count - 1] : null;
        }

        public string NextLevelAfter(string levelId)
        {
            if (!_indexById.TryGetValue(levelId, out int index)) return null;
            return index + 1 < _order.Count ? _order[index + 1] : null;
        }

        public int CampaignIndex(string levelId)
        {
            return _indexById.TryGetValue(levelId, out int index) ? index : -1;
        }

        public void RecordAttemptStarted(string levelId)
        {
            if (!_indexById.ContainsKey(levelId)) return;
            _data.GetOrAddLevel(levelId).attempts++;
        }

        public LevelReward RecordOutcome(LevelOutcome outcome, bool campaign = true)
        {
            var reward = new LevelReward();
            PlayerStats stats = _data.stats;
            stats.targetsCleared += outcome.TargetsCleared;
            stats.objectsBroken += outcome.ObjectsBroken;
            if (!outcome.Victory)
            {
                stats.levelsLost++;
                return reward;
            }

            stats.levelsWon++;
            if (outcome.AllChainLinks) stats.perfectChains++;
            if (!campaign || !_indexById.ContainsKey(outcome.LevelId)) return reward;

            LevelProgress progress = _data.GetOrAddLevel(outcome.LevelId);
            bool wasUnlockedNext = false;
            string next = NextLevelAfter(outcome.LevelId);
            if (next != null) wasUnlockedNext = IsUnlocked(next);

            progress.wins++;
            int stars = Mathf.Clamp(outcome.Stars, 1, 3);
            if (!progress.completed)
            {
                progress.completed = true;
                progress.firstCompletedUtc = DayIndex.Iso(_clock.UtcNow);
                reward.FirstCompletion = true;
                reward.Coins += FirstClearCoins;
            }

            if (stars > progress.stars)
            {
                reward.NewStars = stars - progress.stars;
                reward.Coins += reward.NewStars * CoinsPerNewStar;
                if (stars == 3) stats.threeStarLevels++;
                progress.stars = stars;
                reward.NewBest = true;
            }
            else if (!reward.FirstCompletion)
            {
                reward.Coins += ReplayWinCoins;
            }

            if (outcome.Destruction > progress.bestDestruction)
            {
                progress.bestDestruction = Mathf.Clamp01(outcome.Destruction);
                reward.NewBest = true;
            }

            if (progress.bestSeconds <= 0f || outcome.Seconds < progress.bestSeconds) progress.bestSeconds = outcome.Seconds;

            if (next != null && !wasUnlockedNext)
            {
                reward.UnlockedLevelId = next;
                _catalog.TryLocate(outcome.LevelId, out int worldA, out _);
                _catalog.TryLocate(next, out int worldB, out _);
                reward.UnlockedWorld = worldB != worldA;
            }

            _bus?.Publish(new LevelProgressChanged { LevelId = outcome.LevelId });
            return reward;
        }
    }
}
