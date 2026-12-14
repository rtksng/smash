using System;
using System.Collections.Generic;
using DominoSmash.Core;
using DominoSmash.Gameplay;
using DominoSmash.Levels;
using DominoSmash.Meta;
using DominoSmash.UI;
using UnityEngine;

namespace DominoSmash.App
{
    /// <summary>Play flow: campaign, daily challenge and endless runs, boosters, hints and attempt results.</summary>
    public sealed partial class AppRoot
    {
        private const float VictoryScreenDelay = 1.35f;
        private const float FailureScreenDelay = 0.9f;

        private readonly HashSet<string> _armed = new HashSet<string>();
        private bool _usedBoosterThisAttempt;
        private bool _inBackdrop;
        private bool _resultPending;
        private float _resultTimer;
        private bool _dailyRewardOffered;
        private List<EndlessEntry> _endlessPool;

        private void SubscribeEvents()
        {
            _subscriptions.Add(_bus.Subscribe<AttemptFinishedEvent>(OnAttemptFinished));
            _subscriptions.Add(_bus.Subscribe<ShotFiredEvent>(OnShotFired));
        }

        // ------------------------------------------------------------------ menus

        private void GoHome()
        {
            _ui.Router.Show<HomeScreen>();
            ShowSaveNotices();
            if (!_dailyRewardOffered && _meta.Daily.CanClaim)
            {
                _dailyRewardOffered = true;
                _ui.Router.Show<DailyRewardModal>();
            }
        }

        /// <summary>The next campaign level, built but idle, behind the menus.</summary>
        private void ShowBackdrop()
        {
            _resultPending = false;
            _armed.Clear();
            string id = _meta.Progression.NextLevelToPlay();
            if (id == null)
            {
                List<string> all = _levels.Catalog.OrderedLevelIds();
                id = all.Count > 0 ? all[0] : null;
            }

            if (id == null) return;
            _inBackdrop = true;
            _play.AwaitingStart = false;
            _session.HoldIntro = true;
            _session.AimLocked = true;
            _time.SetPaused(false);
            _session.Load(_levels.Load(id), new SessionOptions { PlayIntro = true, ShowTrajectory = false, HighDetail = _quality.Tier != QualityTier.Low, Seed = 1 });
            Screen.sleepTimeout = SleepTimeout.SystemSetting;
        }

        public void ExitToHome()
        {
            if (!_inBackdrop && _session.IsPlaying && _play.Mode == PlayModes.Campaign)
                _analytics.Track(new AnalyticsEvent("level_abandoned").Add("level_id", _play.LevelId)
                    .Add("shots", _session.ShotsUsed).Add("attempt", _play.Attempt));
            CancelPendingResult();
            _ui.Router.CloseAllModals();
            _time.SetPaused(false);
            _audio.SetMusicDuck(false);
            if (_play.Mode == PlayModes.Endless && _play.Endless != null && !_play.Endless.Over)
            {
                _play.Endless.End();
                _meta.RecordEndlessRun(_play.Endless);
            }

            _play.Level = null;
            _play.LevelId = null;
            ShowBackdrop();
            PlayMusic(0);
            GoHome();
            _meta.SaveSystem.Flush();
            _analytics.Flush();
        }

        // ------------------------------------------------------------------ starting levels

        public void PlayCampaignLevel(string levelId)
        {
            if (levelId == null || !_meta.Progression.IsUnlocked(levelId) || !_levels.Contains(levelId)) return;
            _play.Mode = PlayModes.Campaign;
            _play.Modifier = ChallengeModifier.None;
            _play.Endless = null;
            if (_play.LevelId != levelId) _play.FailStreak = 0;
            if (_levels.Catalog.TryLocate(levelId, out int world, out int index))
            {
                _play.WorldNumber = world;
                _play.IndexInWorld = index + 1;
                WorldEntry entry = _levels.Catalog.FindWorld(world);
                _play.WorldName = entry != null ? entry.name : "";
            }

            _meta.Progression.RecordAttemptStarted(levelId);
            StartLevel(_levels.Load(levelId));
        }

        public void PlayDailyChallenge()
        {
            DailyChallengeInfo info = _meta.Challenges.Today();
            if (info.LevelId == null || !_levels.Contains(info.LevelId))
            {
                _ui.Router.Toast(IconKind.Calendar, "Today's challenge isn't available.");
                return;
            }

            _play.Mode = PlayModes.Daily;
            _play.Modifier = info.Modifier;
            _play.Endless = null;
            if (_play.LevelId != info.LevelId) _play.FailStreak = 0;
            _play.WorldNumber = 0;
            _play.IndexInWorld = 0;
            _play.WorldName = "Daily";
            StartLevel(_levels.Load(info.LevelId));
        }

        public void StartEndless()
        {
            if (_endlessPool == null) _endlessPool = _meta.BuildEndlessPool(_levels);
            if (_endlessPool.Count == 0)
            {
                _ui.Router.Toast(IconKind.Infinity, "Endless mode needs more levels.");
                return;
            }

            _play.Mode = PlayModes.Endless;
            _play.Modifier = ChallengeModifier.None;
            _play.Endless = new EndlessRun(_endlessPool, (ulong)DateTime.UtcNow.Ticks);
            _play.FailStreak = 0;
            _play.WorldName = "Endless";
            LoadNextEndlessLevel();
        }

        public void ContinueEndless()
        {
            if (_play.Endless == null || _play.Endless.Over)
            {
                StartEndless();
                return;
            }

            MaybeShowInterstitial(LoadNextEndlessLevel);
        }

        private void LoadNextEndlessLevel()
        {
            string id = _play.Endless.Advance();
            if (id == null)
            {
                EndEndless();
                return;
            }

            StartLevel(_levels.Load(id));
        }

        public void ReviveEndless()
        {
            if (_play.Mode != PlayModes.Endless || _play.Endless == null || !_play.Endless.CanRevive || _play.Level == null) return;
            _play.Endless.Revive();
            RestartAttempt();
        }

        public void EndEndless()
        {
            CancelPendingResult();
            if (_play.Endless != null && !_play.Endless.Over)
            {
                _play.Endless.End();
                _meta.RecordEndlessRun(_play.Endless);
            }

            _ui.Router.Show<EndlessSummaryScreen>();
        }

        public void NextLevel()
        {
            string next = _play.LevelId != null ? _meta.Progression.NextLevelAfter(_play.LevelId) : _meta.Progression.NextLevelToPlay();
            if (next == null || !_meta.Progression.IsUnlocked(next))
            {
                ExitToHome();
                _ui.Router.Toast(IconKind.Trophy, "You've smashed every level. More worlds are on the way!");
                return;
            }

            MaybeShowInterstitial(() => PlayCampaignLevel(next));
        }

        public void RetryLevel()
        {
            if (_play.Level == null || _play.Mode == PlayModes.Endless) return;
            _analytics.Track(new AnalyticsEvent("level_restart").Add("level_id", _play.LevelId)
                .Add("shots", _session.ShotsUsed).Add("attempt", _play.Attempt));
            _meta.NoteRestart();
            if (_play.Mode == PlayModes.Campaign) _meta.Progression.RecordAttemptStarted(_play.LevelId);
            RestartAttempt();
        }

        private SessionOptions BuildSessionOptions()
        {
            GameSettings settings = _meta.Data.settings;
            var options = new SessionOptions
            {
                PlayIntro = true,
                ShowTrajectory = settings.showAimArc,
                // Everyone sees the whole predicted path up to the first impact, with the impact marker.
                PreviewMultiplier = 1f,
                HighDetail = _quality.Tier != QualityTier.Low,
                Seed = 1
            };
            if (_play.Mode == PlayModes.Daily)
            {
                switch (_play.Modifier)
                {
                    case ChallengeModifier.HeavyBall:
                        options.ProjectileOverride = "heavy";
                        break;
                    case ChallengeModifier.NoArc:
                        options.ShowTrajectory = false;
                        break;
                    case ChallengeModifier.PerfectChain:
                        options.RequireAllChainLinks = true;
                        break;
                }
            }

            return options;
        }

        private void StartLevel(LevelDefinition level)
        {
            CancelPendingResult();
            _ui.Router.CloseAllModals();
            _time.SetPaused(false);
            _audio.SetMusicDuck(false);
            _armed.Clear();
            _usedBoosterThisAttempt = false;
            _inBackdrop = false;
            _play.Level = level;
            _play.LevelId = level.id;
            _play.Attempt = 1;
            _play.HintUsed = false;
            _play.FailNote = null;
            _play.LastBonusCoins = 0;
            _play.LastEndlessGain = 0;
            _play.LastReward = default;
            // Only daily rules need a separate briefing. Campaign goals stay on the HUD.
            bool card = _play.Mode == PlayModes.Daily;
            _play.AwaitingStart = card;
            _session.HoldIntro = card;
            _session.AimLocked = card;
            _session.Load(level, BuildSessionOptions());
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            PlayMusic(Mathf.Max(1, level.world));
            _ui.Router.Show<HudScreen>();
            _analytics.LevelStart(level.id, _play.Mode, _play.Attempt);
        }

        /// <summary>Instant restart of the current level (aim kept, boosters disarmed).</summary>
        private void RestartAttempt()
        {
            CancelPendingResult();
            _ui.Router.CloseAllModals();
            _time.SetPaused(false);
            _audio.SetMusicDuck(false);
            _armed.Clear();
            _usedBoosterThisAttempt = false;
            _play.Attempt++;
            _play.FailNote = null;
            _play.AwaitingStart = false;
            _session.HoldIntro = false;
            _session.AimLocked = false;
            _session.Restart(BuildSessionOptions());
            _ui.Router.Show<HudScreen>();
            _analytics.LevelStart(_play.LevelId, _play.Mode, _play.Attempt);
        }

        public void SetPaused(bool paused)
        {
            _time.SetPaused(paused);
            _audio.SetMusicDuck(paused);
        }

        public void Fire()
        {
            if (_session != null && !_inBackdrop && !_play.AwaitingStart) _session.Fire();
        }

        /// <summary>PLAY on the level-start card: the intro finishes and aiming unlocks. Boosters chosen there stay armed.</summary>
        public void ConfirmLevelStart()
        {
            if (!_play.AwaitingStart || _inBackdrop) return;
            _play.AwaitingStart = false;
            _session.HoldIntro = false;
            _session.AimLocked = false;
            _ui.Router.Close(_ui.Router.Get<LevelStartModal>());
            _ui.Router.Get<HudScreen>()?.Refresh();
        }

        /// <summary>One-off messages about changes made to the save (such as the Long Sight refund), shown once.</summary>
        private void ShowSaveNotices()
        {
            List<string> notices = _meta.Data.notices;
            if (notices == null || notices.Count == 0) return;
            for (int i = 0; i < notices.Count; i++) _ui.Router.Toast(IconKind.Coin, notices[i]);
            notices.Clear();
            _meta.SaveSystem.MarkDirty();
        }

        // ------------------------------------------------------------------ boosters

        public bool IsBoosterArmed(string boosterId)
        {
            return _armed.Contains(boosterId);
        }

        public bool ToggleBooster(string boosterId)
        {
            if (_inBackdrop || _session.Level == null || _play.Mode == PlayModes.Daily) return false;
            bool canChange = (_play.AwaitingStart || _session.State == SessionState.Aiming) && _session.ShotsUsed == 0;
            if (_armed.Contains(boosterId))
            {
                if (!canChange) return true;
                _armed.Remove(boosterId);
                ApplyBooster(boosterId, false);
                return true;
            }

            if (!canChange || _meta.Inventory.Count(boosterId) <= 0) return false;
            _armed.Add(boosterId);
            ApplyBooster(boosterId, true);
            return true;
        }

        private void ApplyBooster(string boosterId, bool on)
        {
            SessionOptions options = _session.Options;
            switch (boosterId)
            {
                case BoosterIds.HeavyBall:
                    options.ProjectileOverride = on ? "heavy" : BuildSessionOptions().ProjectileOverride;
                    break;
                case BoosterIds.SecondShot:
                    _session.AddShots(on ? 1 : -1);
                    break;
            }

            _session.RefreshPreview();
            PlaySfx(on ? "unlock" : "back");
        }

        private void OnShotFired(ShotFiredEvent e)
        {
            if (_inBackdrop) return;
            _meta.NoteShotFired();
            if (e.ShotIndex != 1 || _armed.Count == 0) return;
            foreach (string id in _armed)
            {
                if (!_meta.Inventory.TryConsume(id)) continue;
                _usedBoosterThisAttempt = true;
                _analytics.BoosterUsed(id, _play.LevelId);
            }

            _meta.SaveSystem.MarkDirty();
        }

        // ------------------------------------------------------------------ hints

        public bool CanUseHint
        {
            get
            {
                LevelDefinition level = _play.Level;
                if (level == null || _play.Mode == PlayModes.Endless || level.solution == null || !level.solution.hasSolution) return false;
                return _play.FailStreak >= 3 || (_ads.IsReady(AdFormat.Rewarded) && _meta.AdPolicy.CanOfferRewarded());
            }
        }

        public void UseHint()
        {
            if (!CanUseHint) return;
            if (_play.FailStreak >= 3)
            {
                ApplyHintNow();
                return;
            }

            WatchRewardedAd("hint", ok =>
            {
                if (ok) ApplyHintNow();
            });
        }

        private void ApplyHintNow()
        {
            if (_play.Mode == PlayModes.Campaign) _meta.Progression.RecordAttemptStarted(_play.LevelId);
            RestartAttempt();
            if (_session.ApplyHint(0.35f))
            {
                _play.HintUsed = true;
                _analytics.Track(new AnalyticsEvent("hint_used").Add("level_id", _play.LevelId).Add("fail_streak", _play.FailStreak));
                _ui.Router.Toast(IconKind.Lightbulb, "The cannon now points close to a solution. Fine-tune and fire!");
            }
        }

        // ------------------------------------------------------------------ results

        private void OnAttemptFinished(AttemptFinishedEvent e)
        {
            if (_inBackdrop || e.Level == null || e.Level.id != _play.LevelId) return;
            AttemptResult result = e.Result;
            _play.LastResult = result;
            _play.FailNote = result.Reason == FailReason.ChainIncomplete
                ? "Every chain link must trigger today: " + result.ChainLinksActivated + "/" + result.ChainLinksTotal
                : null;

            var outcome = new LevelOutcome
            {
                LevelId = e.Level.id,
                Victory = result.Victory,
                Stars = result.Stars,
                Destruction = result.Destruction,
                Seconds = result.Duration,
                TargetsCleared = result.TargetsCleared,
                ObjectsBroken = result.Breaks,
                ShotsUsed = e.ShotsUsed,
                AllChainLinks = result.ChainLinksTotal > 0 && result.ChainLinksActivated >= result.ChainLinksTotal,
                UsedBooster = _usedBoosterThisAttempt
            };

            _play.LastReward = default;
            _play.LastBonusCoins = 0;
            _play.LastEndlessGain = 0;
            switch (_play.Mode)
            {
                case PlayModes.Campaign:
                    _play.LastReward = _meta.FinishCampaignLevel(outcome, _play.Mode);
                    if (_play.LastReward.Coins > 0) _analytics.Economy("earn", "coins", _play.LastReward.Coins, "level");
                    break;
                case PlayModes.Daily:
                    _meta.FinishSideLevel(outcome);
                    if (result.Victory)
                    {
                        _play.LastBonusCoins = _meta.Challenges.CompleteDaily(result.Stars, _meta.Wallet);
                        if (_play.LastBonusCoins > 0) _analytics.Economy("earn", "coins", _play.LastBonusCoins, "daily");
                    }

                    break;
                case PlayModes.Endless:
                    _meta.FinishSideLevel(outcome);
                    if (result.Victory && _play.Endless != null) _play.LastEndlessGain = _play.Endless.RecordWin(result.Stars, result.Destruction);
                    break;
            }

            _play.FailStreak = result.Victory ? 0 : _play.FailStreak + 1;
            _analytics.Track(new AnalyticsEvent("attempt_summary").Add("level_id", e.Level.id)
                .Add("shots", e.ShotsUsed).Add("allowance", _session.ShotsAvailable)
                .Add("attempt", _play.Attempt).Add("hint", _play.HintUsed ? 1 : 0));
            _analytics.LevelEnd(e.Level.id, _play.Mode, result.Victory, result.Stars, result.Destruction, result.Duration, result.Reason.ToString(), _play.Attempt);
            _meta.SaveSystem.MarkDirty();
            _resultPending = true;
            _resultTimer = result.Victory ? VictoryScreenDelay : FailureScreenDelay;
        }

        private void TickResult(float deltaTime)
        {
            if (!_resultPending) return;
            _resultTimer -= deltaTime;
            if (_resultTimer > 0f) return;
            _resultPending = false;
            Screen.sleepTimeout = SleepTimeout.SystemSetting;
            if (_play.LastResult.Victory) _ui.Router.Show<VictoryScreen>();
            else _ui.Router.Show<FailureScreen>();
        }

        private void CancelPendingResult()
        {
            _resultPending = false;
            _resultTimer = 0f;
        }

        private void PlayMusic(int world)
        {
            AudioLibrary library = _config.Audio;
            if (library == null || library.Music == null || library.Music.Length == 0) return;
            int count = library.Music.Length;
            int index = world <= 0 || count == 1 ? 0 : 1 + (world - 1) % (count - 1);
            _audio.PlayMusic(library.Music[index]);
        }
    }
}
