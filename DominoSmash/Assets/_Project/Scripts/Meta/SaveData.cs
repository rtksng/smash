using System;
using System.Collections.Generic;

namespace DominoSmash.Meta
{
    public static class SaveSchema
    {
        /// <summary>
        /// v1: first format (coins and booster counts at the root).
        /// v2: wallet/inventory objects, settings split, consent record, ad pacing state.
        /// v3: Long Sight retired (refunded as coins), notices for the player, aiming and tutorial fields.
        /// </summary>
        public const int Current = 3;
    }

    /// <summary>
    /// Everything persisted for one player. JsonUtility-friendly (public fields, lists, nested serializable
    /// classes). Times are stored as UTC day indices or ISO-8601 strings, never DateTime.
    /// </summary>
    [Serializable]
    public sealed class SaveData
    {
        public int version = SaveSchema.Current;
        public string createdUtc = "";
        public string updatedUtc = "";
        public long saveCounter;
        public string installId = "";
        public GameSettings settings = new GameSettings();
        public ConsentState consent = new ConsentState();
        public List<LevelProgress> levels = new List<LevelProgress>();
        public Wallet wallet = new Wallet();
        public List<InventoryEntry> inventory = new List<InventoryEntry>();
        public DailyRewardState daily = new DailyRewardState();
        public List<AchievementState> achievements = new List<AchievementState>();
        public PlayerStats stats = new PlayerStats();
        public List<string> ownedProducts = new List<string>();
        public List<string> processedTransactions = new List<string>();
        public ChallengeState challenges = new ChallengeState();
        public AdPacingState ads = new AdPacingState();
        public TutorialState tutorial = new TutorialState();
        /// <summary>One-off messages about changes made to this save (refunds and the like), shown once and cleared.</summary>
        public List<string> notices = new List<string>();

        public LevelProgress FindLevel(string levelId)
        {
            for (int i = 0; i < levels.Count; i++)
            {
                if (levels[i].id == levelId) return levels[i];
            }

            return null;
        }

        public LevelProgress GetOrAddLevel(string levelId)
        {
            LevelProgress progress = FindLevel(levelId);
            if (progress != null) return progress;
            progress = new LevelProgress { id = levelId };
            levels.Add(progress);
            return progress;
        }
    }

    [Serializable]
    public sealed class GameSettings
    {
        public float musicVolume = 0.7f;
        public float sfxVolume = 0.9f;
        public bool haptics = true;
        public bool reducedMotion;
        public bool screenShake = true;
        public bool slowMotion = true;
        public bool showAimArc = true;
        /// <summary>-1 = automatic (adaptive), 0 = low, 1 = medium, 2 = high.</summary>
        public int qualityTier = -1;
        public int targetFrameRate = 60;
        public float aimSensitivity = 1f;
        public bool invertAim;
        public bool highContrastAim;
        public bool largeText;
        /// <summary>False: hold the aim still and lift the finger to fire. True: aim, then tap the FIRE button.</summary>
        public bool fireWithButton;
        public string language = "en";
    }

    [Serializable]
    public sealed class ConsentState
    {
        /// <summary>True once the player has answered the first-run privacy prompt.</summary>
        public bool answered;
        public bool analytics;
        public bool crashReports;
        public bool personalizedAds;
        public int policyVersion;
        public string answeredUtc = "";
    }

    [Serializable]
    public sealed class LevelProgress
    {
        public string id = "";
        public bool completed;
        public int stars;
        public float bestDestruction;
        public int attempts;
        public int wins;
        public float bestSeconds;
        public string firstCompletedUtc = "";
    }

    [Serializable]
    public sealed class Wallet
    {
        public int coins;
        public int lifetimeEarned;
        public int lifetimeSpent;
    }

    [Serializable]
    public sealed class InventoryEntry
    {
        public string id = "";
        public int count;
    }

    [Serializable]
    public sealed class DailyRewardState
    {
        /// <summary>UTC day index of the last claim (-1 = never).</summary>
        public int lastClaimDay = -1;
        /// <summary>Position in the 7-day reward track (0..6). Missing days pauses the track, never resets it.</summary>
        public int trackPosition;
        public int totalClaims;
    }

    [Serializable]
    public sealed class AchievementState
    {
        public string id = "";
        public bool unlocked;
        public bool claimed;
        public string unlockedUtc = "";
    }

    [Serializable]
    public sealed class PlayerStats
    {
        public int shotsFired;
        public int levelsWon;
        public int levelsLost;
        public int targetsCleared;
        public int objectsBroken;
        public int threeStarLevels;
        public int boostersUsed;
        public int perfectChains;
        public int dailyChallengesCompleted;
        public int endlessBestDepth;
        public int endlessBestScore;
        public int restarts;
        public double playSeconds;
        public int sessions;
    }

    [Serializable]
    public sealed class ChallengeState
    {
        public int dailyLastCompletedDay = -1;
        public int dailyStreak;
        public int dailyBestStars;
        public int endlessRuns;
    }

    [Serializable]
    public sealed class AdPacingState
    {
        public int levelsSinceInterstitial;
        public long lastInterstitialUnixSeconds;
        public int rewardedDay = -1;
        public int rewardedToday;
    }

    [Serializable]
    public sealed class TutorialState
    {
        public bool aimShown;
        public bool fireShown;
        public bool boostersShown;
        public bool protectShown;
        /// <summary>The level info card has been opened at least once.</summary>
        public bool infoShown;
        /// <summary>The "drag back to cancel" lesson has been shown.</summary>
        public bool cancelShown;
        /// <summary>The player has fired by lifting their finger (players from before release-to-fire get a lesson).</summary>
        public bool releaseShown;
    }
}
