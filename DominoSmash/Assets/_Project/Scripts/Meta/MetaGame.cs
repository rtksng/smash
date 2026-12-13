using System.Collections.Generic;
using DominoSmash.Core;
using DominoSmash.Levels;

namespace DominoSmash.Meta
{
    /// <summary>
    /// Facade over the persistent meta-game. Owns no Unity objects, so it is fully unit-testable with
    /// <see cref="MemorySaveStorage"/> and <see cref="ManualClock"/>.
    /// </summary>
    public sealed class MetaGame
    {
        public const int ConsentPolicyVersion = 1;

        public SaveSystem SaveSystem { get; }
        public SaveData Data => SaveSystem.Data;
        public EventBus Bus { get; }
        public IClock Clock { get; }
        public ProgressionService Progression { get; }
        public WalletService Wallet { get; }
        public InventoryService Inventory { get; }
        public DailyRewards Daily { get; }
        public AchievementService Achievements { get; }
        public ChallengeService Challenges { get; }
        public AdPolicy AdPolicy { get; }
        public PurchaseProcessor Purchases { get; }
        public AnalyticsService Analytics { get; }

        public bool NeedsConsent => !Data.consent.answered || Data.consent.policyVersion < ConsentPolicyVersion;

        public MetaGame(SaveSystem saveSystem, LevelCatalog catalog, EventBus bus, IClock clock = null, AnalyticsService analytics = null)
        {
            SaveSystem = saveSystem;
            Bus = bus;
            Clock = clock ?? SystemClock.Instance;
            if (saveSystem.Data == null) saveSystem.Load();
            SaveData data = saveSystem.Data;
            bool fresh = data.stats.sessions == 0 && data.inventory.Count == 0 && data.levels.Count == 0;
            Progression = new ProgressionService(data, catalog, bus, Clock);
            Wallet = new WalletService(data, bus);
            Inventory = new InventoryService(data, bus);
            Daily = new DailyRewards(data, Clock, bus);
            Achievements = new AchievementService(data, Clock, bus);
            Achievements.Bind(Progression);
            Challenges = new ChallengeService(data, catalog, Clock);
            AdPolicy = new AdPolicy(data, Clock);
            Purchases = new PurchaseProcessor(data, Wallet, Inventory, bus);
            Analytics = analytics ?? new AnalyticsService();
            if (fresh) Inventory.GrantStarterPack();
            data.stats.sessions++;
            Analytics.SetConsent(data.consent.answered && data.consent.analytics);
            SaveSystem.MarkDirty();
        }

        public void SetConsent(bool analytics, bool crashReports, bool personalizedAds)
        {
            ConsentState consent = Data.consent;
            consent.answered = true;
            consent.analytics = analytics;
            consent.crashReports = crashReports;
            consent.personalizedAds = personalizedAds;
            consent.policyVersion = ConsentPolicyVersion;
            consent.answeredUtc = DayIndex.Iso(Clock.UtcNow);
            Analytics.SetConsent(analytics);
            SaveSystem.Save();
        }

        public LevelReward FinishCampaignLevel(LevelOutcome outcome, string mode)
        {
            LevelReward reward = Progression.RecordOutcome(outcome);
            if (reward.Coins > 0) Wallet.Earn(reward.Coins, "level");
            if (outcome.Victory) AdPolicy.NoteLevelFinished();
            Achievements.Evaluate();
            SaveSystem.MarkDirty();
            return reward;
        }

        /// <summary>Daily/endless results feed statistics and achievements but not campaign stars.</summary>
        public void FinishSideLevel(LevelOutcome outcome)
        {
            Progression.RecordOutcome(outcome, false);
            if (outcome.Victory) AdPolicy.NoteLevelFinished();
            Achievements.Evaluate();
            SaveSystem.MarkDirty();
        }

        public void NoteShotFired()
        {
            Data.stats.shotsFired++;
        }

        public void NoteRestart()
        {
            Data.stats.restarts++;
        }

        public void RecordEndlessRun(EndlessRun run)
        {
            PlayerStats stats = Data.stats;
            if (run.Depth > stats.endlessBestDepth) stats.endlessBestDepth = run.Depth;
            if (run.Score > stats.endlessBestScore) stats.endlessBestScore = run.Score;
            Data.challenges.endlessRuns++;
            Achievements.Evaluate();
            SaveSystem.MarkDirty();
        }

        public List<EndlessEntry> BuildEndlessPool(ILevelRepository repository)
        {
            var pool = new List<EndlessEntry>();
            LevelCatalog catalog = Progression.Catalog;
            List<string> ids = catalog.dailyPool != null && catalog.dailyPool.Count > 0 ? catalog.dailyPool : catalog.OrderedLevelIds();
            for (int i = 0; i < ids.Count; i++)
            {
                LevelDefinition level = repository.Load(ids[i]);
                if (level != null) pool.Add(new EndlessEntry { LevelId = ids[i], Difficulty = level.difficulty });
            }

            return pool;
        }
    }
}
