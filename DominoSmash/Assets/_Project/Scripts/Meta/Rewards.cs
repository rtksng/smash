using System;
using System.Collections.Generic;
using DominoSmash.Core;

namespace DominoSmash.Meta
{
    public struct RewardBundle
    {
        public int Coins;
        public string BoosterId;
        public int BoosterCount;

        public override string ToString()
        {
            string text = Coins > 0 ? Coins + " coins" : "";
            if (!string.IsNullOrEmpty(BoosterId) && BoosterCount > 0)
            {
                BoosterDef booster = BoosterCatalog.Get(BoosterId);
                text += (text.Length > 0 ? " + " : "") + BoosterCount + "x " + (booster != null ? booster.Name : BoosterId);
            }

            return text;
        }
    }

    public struct DailyRewardClaimed
    {
        /// <summary>Position on the 7-step reward track that was just claimed (0-6).</summary>
        public int TrackPosition;
        public RewardBundle Reward;
    }

    /// <summary>
    /// A 7-step reward track, one claim per UTC day. Missing days never resets progress (no loss-aversion
    /// pressure); the track simply continues from where the player left it.
    /// </summary>
    public sealed class DailyRewards
    {
        public const int TrackLength = 7;

        public static readonly RewardBundle[] Track =
        {
            new RewardBundle { Coins = 25 },
            // Days 2 and 6 gave a Long Sight before it was retired; they now give its shop price in coins.
            new RewardBundle { Coins = 70 },
            new RewardBundle { Coins = 40 },
            new RewardBundle { Coins = 40, BoosterId = BoosterIds.HeavyBall, BoosterCount = 1 },
            new RewardBundle { Coins = 50 },
            new RewardBundle { Coins = 100 },
            new RewardBundle { Coins = 100, BoosterId = BoosterIds.SecondShot, BoosterCount = 1 }
        };

        private readonly SaveData _data;
        private readonly IClock _clock;
        private readonly EventBus _bus;

        public DailyRewards(SaveData data, IClock clock = null, EventBus bus = null)
        {
            _data = data;
            _clock = clock ?? SystemClock.Instance;
            _bus = bus;
        }

        public int Today => DayIndex.From(_clock.UtcNow);
        public int TrackPosition => _data.daily.trackPosition;

        /// <summary>A claim is available once per UTC day. A clock moved backwards never grants extra claims.</summary>
        public bool CanClaim => Today > _data.daily.lastClaimDay;

        public RewardBundle NextReward => Track[_data.daily.trackPosition % TrackLength];

        public TimeSpan TimeUntilNextClaim
        {
            get
            {
                if (CanClaim) return TimeSpan.Zero;
                DateTime now = _clock.UtcNow;
                DateTime tomorrow = now.Date.AddDays(1);
                return tomorrow - now;
            }
        }

        public bool TryClaim(WalletService wallet, InventoryService inventory, out RewardBundle reward)
        {
            reward = default;
            if (!CanClaim) return false;
            int position = _data.daily.trackPosition % TrackLength;
            reward = Track[position];
            wallet.Earn(reward.Coins, "daily");
            if (!string.IsNullOrEmpty(reward.BoosterId)) inventory.Add(reward.BoosterId, reward.BoosterCount);
            _data.daily.lastClaimDay = Today;
            _data.daily.trackPosition = (position + 1) % TrackLength;
            _data.daily.totalClaims++;
            _bus?.Publish(new DailyRewardClaimed { TrackPosition = position, Reward = reward });
            return true;
        }
    }

    public sealed class AchievementDef
    {
        public string Id;
        public string Title;
        public string Description;
        public Func<PlayerStats, ProgressionService, int> Measure;
        public int Goal;
        public int RewardCoins;
    }

    public struct AchievementUnlocked
    {
        public string Id;
        public string Title;
    }

    public sealed class AchievementService
    {
        public static readonly AchievementDef[] All =
        {
            new AchievementDef { Id = "first_win", Title = "First Topple", Description = "Win your first level.", Goal = 1, RewardCoins = 20, Measure = (s, p) => s.levelsWon },
            new AchievementDef { Id = "breaker_100", Title = "Butterfingers", Description = "Break 100 objects.", Goal = 100, RewardCoins = 40, Measure = (s, p) => s.objectsBroken },
            new AchievementDef { Id = "breaker_1000", Title = "Wrecking Crew", Description = "Break 1,000 objects.", Goal = 1000, RewardCoins = 120, Measure = (s, p) => s.objectsBroken },
            new AchievementDef { Id = "targets_50", Title = "Sharpshooter", Description = "Clear 50 crystal targets.", Goal = 50, RewardCoins = 40, Measure = (s, p) => s.targetsCleared },
            new AchievementDef { Id = "stars_30", Title = "Star Collector", Description = "Earn 30 stars.", Goal = 30, RewardCoins = 60, Measure = (s, p) => p != null ? p.TotalStars : 0 },
            new AchievementDef { Id = "stars_90", Title = "Constellation", Description = "Earn 90 stars.", Goal = 90, RewardCoins = 150, Measure = (s, p) => p != null ? p.TotalStars : 0 },
            new AchievementDef { Id = "three_star_10", Title = "Perfectionist", Description = "Three-star 10 levels.", Goal = 10, RewardCoins = 80, Measure = (s, p) => s.threeStarLevels },
            new AchievementDef { Id = "chain_master", Title = "Chain Reaction", Description = "Trigger every chain link in 5 levels.", Goal = 5, RewardCoins = 60, Measure = (s, p) => s.perfectChains },
            new AchievementDef { Id = "daily_7", Title = "Regular", Description = "Complete 7 daily challenges.", Goal = 7, RewardCoins = 100, Measure = (s, p) => s.dailyChallengesCompleted },
            new AchievementDef { Id = "endless_10", Title = "Marathon", Description = "Reach depth 10 in Endless.", Goal = 10, RewardCoins = 100, Measure = (s, p) => s.endlessBestDepth },
            new AchievementDef { Id = "world_complete", Title = "World Tour", Description = "Finish the whole campaign.", Goal = 1, RewardCoins = 300, Measure = (s, p) => p != null && p.TotalLevels > 0 && p.CompletedCount >= p.TotalLevels ? 1 : 0 }
        };

        private readonly SaveData _data;
        private readonly IClock _clock;
        private readonly EventBus _bus;
        private ProgressionService _progression;

        public AchievementService(SaveData data, IClock clock = null, EventBus bus = null)
        {
            _data = data;
            _clock = clock ?? SystemClock.Instance;
            _bus = bus;
        }

        public void Bind(ProgressionService progression)
        {
            _progression = progression;
        }

        public AchievementState State(string id)
        {
            for (int i = 0; i < _data.achievements.Count; i++)
            {
                if (_data.achievements[i].id == id) return _data.achievements[i];
            }

            var state = new AchievementState { id = id };
            _data.achievements.Add(state);
            return state;
        }

        public int Progress(AchievementDef def)
        {
            return Math.Min(def.Goal, def.Measure(_data.stats, _progression));
        }

        /// <summary>Re-evaluates every achievement; returns newly unlocked ones.</summary>
        public List<AchievementDef> Evaluate()
        {
            var unlocked = new List<AchievementDef>();
            for (int i = 0; i < All.Length; i++)
            {
                AchievementDef def = All[i];
                AchievementState state = State(def.Id);
                if (state.unlocked) continue;
                if (def.Measure(_data.stats, _progression) < def.Goal) continue;
                state.unlocked = true;
                state.unlockedUtc = DayIndex.Iso(_clock.UtcNow);
                unlocked.Add(def);
                _bus?.Publish(new AchievementUnlocked { Id = def.Id, Title = def.Title });
            }

            return unlocked;
        }

        public bool TryClaim(string id, WalletService wallet)
        {
            AchievementDef def = null;
            for (int i = 0; i < All.Length; i++)
            {
                if (All[i].Id == id) def = All[i];
            }

            if (def == null) return false;
            AchievementState state = State(id);
            if (!state.unlocked || state.claimed) return false;
            state.claimed = true;
            wallet.Earn(def.RewardCoins, "achievement:" + id);
            return true;
        }

        public int UnclaimedCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < All.Length; i++)
                {
                    AchievementState state = State(All[i].Id);
                    if (state.unlocked && !state.claimed) count++;
                }

                return count;
            }
        }
    }
}
