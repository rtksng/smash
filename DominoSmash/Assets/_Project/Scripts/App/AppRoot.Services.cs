using System;
using System.Collections.Generic;
using DominoSmash.Core;
using DominoSmash.Gameplay;
using DominoSmash.Meta;
using DominoSmash.UI;
using UnityEngine;

namespace DominoSmash.App
{
    /// <summary>Settings, privacy, store, ads and UI sound effects.</summary>
    public sealed partial class AppRoot
    {
        private void CreateMonetization()
        {
            // No ads SDK or store account is configured in this repository: both are stand-ins that the UI labels
            // as simulated. Real adapters implement IAdsService / IStoreService (see Docs/Deployment.md).
            var ads = new SimulatedAdsService();
            ads.Presenting += (format, placement, finish) => _ui.Router.Get<SimulatedAdModal>().Present(format, placement, finish);
            ads.SetPersonalized(_meta.Data.consent.answered && _meta.Data.consent.personalizedAds);
            _ads = ads;
            _store = new SimulatedStoreService();
            _store.Initialize(ok =>
            {
                if (!ok) Log.Warn("Store", "Store initialization failed; purchases are unavailable.");
            });
        }

        public void ApplySettings()
        {
            if (_meta == null) return;
            GameSettings s = _meta.Data.settings;
            _audio.SfxVolume = s.sfxVolume;
            _audio.MusicVolume = s.musicVolume;
            _haptics.Enabled = s.haptics;
            _cameraDirector.ReducedMotion = s.reducedMotion;
            _cameraDirector.ShakeScale = s.reducedMotion || !s.screenShake ? 0f : 1f;
            _time.SlowMotionEnabled = s.slowMotion;
            _session.Input.Sensitivity = 70f * Mathf.Clamp(s.aimSensitivity, 0.3f, 2.5f);
            _session.Input.InvertPitch = s.invertAim;
            _session.Input.FireWith = s.fireWithButton ? FireControl.Button : FireControl.Release;
            _trajectory.HighContrast = s.highContrastAim;
            _quality.SetPreference(s.qualityTier, s.targetFrameRate);
            ApplyVfxDensity();
            _ui.ApplyAccessibilityClasses();
            if (_session.Level != null && !_inBackdrop)
            {
                bool arc = s.showAimArc;
                if (_play.Mode == PlayModes.Daily && _play.Modifier == ChallengeModifier.NoArc) arc = false;
                _session.Options.ShowTrajectory = arc;
                _trajectory.SetVisible(arc && _session.State == SessionState.Aiming);
                _session.RefreshPreview();
            }
        }

        public void SetConsent(bool analytics, bool crashReports, bool personalizedAds)
        {
            _meta.SetConsent(analytics, crashReports, personalizedAds);
            _crash.SetConsent(crashReports);
            _ads.SetPersonalized(personalizedAds);
        }

        public bool BuyBoosterWithCoins(string boosterId)
        {
            BoosterDef def = BoosterCatalog.Get(boosterId);
            if (def == null || !_meta.Inventory.TryBuyWithCoins(boosterId, _meta.Wallet)) return false;
            _analytics.Economy("spend", "booster_" + boosterId, def.CoinPrice, "shop");
            _meta.SaveSystem.MarkDirty();
            PlaySfx("coin");
            return true;
        }

        public void BuyProduct(string productId, Action<PurchaseResult> done)
        {
            _store.Purchase(productId, result =>
            {
                ProductDef product = ProductCatalog.Get(productId);
                bool restoreOwned = result.Status == PurchaseStatus.AlreadyOwned && product != null && product.Kind == ProductKind.NonConsumable;
                if (result.Status == PurchaseStatus.Succeeded || restoreOwned)
                {
                    _meta.Purchases.Grant(productId, result.TransactionId);
                    _meta.SaveSystem.Save();
                    _analytics.Track(new AnalyticsEvent("purchase").Add("product_id", productId).Add("status", result.Status.ToString()));
                }

                done?.Invoke(result);
            });
        }

        public void RestorePurchases(Action<bool> done)
        {
            _store.RestorePurchases((ok, owned) =>
            {
                if (ok && owned != null) _meta.Purchases.ApplyRestored(owned);
                _meta.SaveSystem.Save();
                done?.Invoke(ok);
            });
        }

        public void WatchRewardedAd(string placement, Action<bool> done)
        {
            if (!_ads.IsReady(AdFormat.Rewarded) || !_meta.AdPolicy.CanOfferRewarded())
            {
                _ui.Router.Toast(IconKind.Play, "No reward video is available right now. Try again later.");
                done?.Invoke(false);
                return;
            }

            bool wasPaused = _time.IsPaused;
            _time.SetPaused(true);
            _audio.SetMusicDuck(true);
            _ads.Show(AdFormat.Rewarded, placement, result =>
            {
                _time.SetPaused(wasPaused);
                _audio.SetMusicDuck(wasPaused);
                if (result.Kind == AdResultKind.Completed || result.Kind == AdResultKind.Skipped) _meta.AdPolicy.NoteRewardedShown();
                _analytics.AdShown("rewarded", placement, result.RewardEarned);
                _meta.SaveSystem.MarkDirty();
                done?.Invoke(result.RewardEarned);
            });
        }

        /// <summary>Interstitials appear only between levels, after a win, within the pacing rules of <see cref="AdPolicy"/>.</summary>
        private void MaybeShowInterstitial(Action then)
        {
            bool won = _play.LastResult.Victory;
            if (!_ads.IsReady(AdFormat.Interstitial) || !_meta.AdPolicy.ShouldShowInterstitial(won, _meta.Progression.CompletedCount))
            {
                then();
                return;
            }

            _audio.SetMusicDuck(true);
            _ads.Show(AdFormat.Interstitial, "between_levels", result =>
            {
                _audio.SetMusicDuck(false);
                if (result.Kind == AdResultKind.Completed || result.Kind == AdResultKind.Skipped) _meta.AdPolicy.NoteInterstitialShown();
                _analytics.AdShown("interstitial", "between_levels", result.Kind == AdResultKind.Completed);
                _meta.SaveSystem.MarkDirty();
                then();
            });
        }

        public void ResetProgress()
        {
            CancelPendingResult();
            _analytics.SetConsent(false);
            _save.ResetAll();
            _meta = new MetaGame(_save, _levels.Catalog, _bus, SystemClock.Instance, _analytics);
            _crash.SetConsent(false);
            _ads.SetPersonalized(false);
            _endlessPool = null;
            _dailyRewardOffered = false;
            _play.Level = null;
            _play.LevelId = null;
            _play.FailStreak = 0;
            ApplySettings();
            ShowBackdrop();
            PlayMusic(0);
            _ui.Router.Get<ConsentScreen>().Completed = GoHome;
            _ui.Router.Show<ConsentScreen>();
        }

        public void PlaySfx(string id)
        {
            AudioLibrary library = _config.Audio;
            if (library == null || _audio == null) return;
            AudioClip clip;
            float volume = 0.6f;
            float pitch = 1f;
            switch (id)
            {
                case "whoosh":
                    clip = library.Whoosh;
                    volume = 0.4f;
                    pitch = 1.15f;
                    break;
                case "pop":
                    clip = library.Pop;
                    volume = 0.5f;
                    break;
                case "toggle":
                    clip = library.Tap;
                    volume = 0.4f;
                    pitch = 1.25f;
                    break;
                case "chime":
                    clip = library.Chime;
                    break;
                case "star1":
                case "star2":
                case "star3":
                    // Each star of the result rings a little higher than the one before.
                    clip = library.Star;
                    volume = 0.85f;
                    pitch = 1f + 0.12f * (id[4] - '1');
                    break;
                case "tap":
                    clip = library.Tap;
                    break;
                case "back":
                    clip = library.Back;
                    break;
                case "star":
                    clip = library.Star;
                    volume = 0.85f;
                    break;
                case "coin":
                    clip = library.Coin;
                    break;
                case "unlock":
                    clip = library.Unlock;
                    break;
                default:
                    clip = library.Tap;
                    break;
            }

            if (clip != null) _audio.Play(clip, volume, pitch, 0f, 0.9f);
        }
    }
}
