using DominoSmash.Core;
using DominoSmash.Gameplay;
using DominoSmash.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace DominoSmash.UI
{
    /// <summary>Pause card: live goals, quick sound switches, resume, restart, settings and home.</summary>
    public sealed class PauseModal : UiScreen
    {
        private Label _subtitle;
        private GoalList _goals;
        private DsButton _sound;
        private DsButton _music;
        private DsButton _haptics;
        private DsButton _restart;
        private static float _lastSfx = 0.9f;
        private static float _lastMusic = 0.7f;

        public PauseModal()
        {
            IsModal = true;
        }

        protected override void Build()
        {
            var modal = UiKit.El("ds-modal", Safe);
            Slab panel = Layout.ModalPanel(modal, new Ribbon("Paused", Tone.Purple));
            _subtitle = UiKit.Text("", "modal__subtitle t-heading t-center", panel);
            Slab well = Layout.Well(panel);
            _goals = new GoalList();
            well.Add(_goals);
            var quick = UiKit.El("pause__quick", panel);
            _sound = UiKit.Round(IconKind.Sound, ToggleSound, Tone.Ivory, quick);
            _music = UiKit.Round(IconKind.Music, ToggleMusic, Tone.Ivory, quick);
            _haptics = UiKit.Round(IconKind.Vibrate, ToggleHaptics, Tone.Ivory, quick);
            UiKit.Btn("Resume", Resume, Tone.Green, panel, BtnSize.XL, IconKind.Play).AddToClassList("pause__resume");
            var row = UiKit.El("ds-modal__buttons", panel);
            _restart = UiKit.Btn("Restart", () =>
            {
                Router.Close(this);
                App.SetPaused(false);
                Router.Wipe(App.RetryLevel);
            }, Tone.Blue, row, BtnSize.M, IconKind.Restart);
            UiKit.Btn("Settings", () =>
            {
                Router.Get<SettingsScreen>().ReturnToGame = true;
                Router.Show<SettingsScreen>();
            }, Tone.Ivory, row, BtnSize.M, IconKind.Gear);
            var home = UiKit.Btn("Home", () =>
            {
                Router.Close(this);
                App.SetPaused(false);
                Router.Wipe(App.ExitToHome);
            }, Tone.Ivory, panel, BtnSize.M, IconKind.Home);
            home.AddToClassList("pause__home");
            Body = modal;
        }

        protected override void OnShow()
        {
            _subtitle.text = App.Play.Title;
            _goals.Show(App, App.Session != null && App.Session.State != SessionState.Intro);
            UiKit.SetVisible(_restart, App.Play.Mode != PlayModes.Endless);
            RefreshQuick();
        }

        private void RefreshQuick()
        {
            GameSettings s = App.Meta.Data.settings;
            _sound.SetIcon(s.sfxVolume > 0.001f ? "glyph_sound_on" : "glyph_sound_off");
            _sound.Tone = s.sfxVolume > 0.001f ? Tone.Ivory : Tone.Gray;
            _music.SetIcon(s.musicVolume > 0.001f ? "glyph_music_on" : "glyph_music_off");
            _music.Tone = s.musicVolume > 0.001f ? Tone.Ivory : Tone.Gray;
            _haptics.Tone = s.haptics ? Tone.Ivory : Tone.Gray;
        }

        private void ToggleSound()
        {
            GameSettings s = App.Meta.Data.settings;
            if (s.sfxVolume > 0.001f)
            {
                _lastSfx = s.sfxVolume;
                s.sfxVolume = 0f;
            }
            else
            {
                s.sfxVolume = Mathf.Max(0.2f, _lastSfx);
            }

            SaveQuick();
        }

        private void ToggleMusic()
        {
            GameSettings s = App.Meta.Data.settings;
            if (s.musicVolume > 0.001f)
            {
                _lastMusic = s.musicVolume;
                s.musicVolume = 0f;
            }
            else
            {
                s.musicVolume = Mathf.Max(0.2f, _lastMusic);
            }

            SaveQuick();
        }

        private void ToggleHaptics()
        {
            App.Meta.Data.settings.haptics = !App.Meta.Data.settings.haptics;
            SaveQuick();
        }

        private void SaveQuick()
        {
            App.ApplySettings();
            App.Meta.SaveSystem.MarkDirty();
            RefreshQuick();
        }

        private void Resume()
        {
            Router.Close(this);
            App.SetPaused(false);
        }

        public override bool OnBack()
        {
            Resume();
            return true;
        }
    }

    /// <summary>
    /// Win: a baked title bursts in over light rays, stars land one by one with sparkles, coins fly into the wallet
    /// and the next level is one big button away.
    /// </summary>
    public sealed class VictoryScreen : UiScreen
    {
        private VisualElement _rays;
        private VisualElement _glow;
        private IconView _title;
        private StarsView _stars;
        private Slab _panel;
        private ProgressBar _destruction;
        private Label _destructionText;
        private VisualElement _rewardRow;
        private IconView _coinIcon;
        private Label _coins;
        private VisualElement _notes;
        private CurrencyPill _wallet;
        private VisualElement _buttons;
        private DsButton _replay;
        private DsButton _next;
        private int _reward;
        private int _starCount;

        protected override void Build()
        {
            var dim = UiKit.El("scrim", Root, true);
            dim.style.backgroundColor = new Color(0.07f, 0.05f, 0.17f, 0.5f);
            _glow = UiKit.El("result__glow", Root);
            Skin.Paint(_glow, "fx_glow", new Color(1f, 0.82f, 0.3f, 0.6f));
            _rays = UiKit.El("result__rays", Root);
            Skin.Paint(_rays, "fx_rays", new Color(1f, 0.92f, 0.6f, 0.22f));
            _rays.usageHints = UsageHints.DynamicTransform;

            var top = UiKit.El("result__top", Safe);
            _wallet = new CurrencyPill("icon_coin");
            top.Add(_wallet);

            var column = UiKit.El("result__column", Safe);
            _title = new IconView("title_smashed");
            _title.AddToClassList("result__title");
            column.Add(_title);
            _stars = new StarsView(true);
            _stars.AddToClassList("result__stars");
            column.Add(_stars);

            _panel = Layout.Paper(column, "result__panel");
            var row = UiKit.El("result__row", _panel);
            UiKit.Text("Destruction", "result__label t-strong", row);
            _destruction = new ProgressBar(Tone.Gold);
            row.Add(_destruction);
            _destructionText = UiKit.Text("0%", "result__value", row);
            _rewardRow = UiKit.El("result__reward", _panel);
            _coinIcon = UiKit.Icon("icon_coin", 110f, _rewardRow);
            _coins = UiKit.Text("+0", "result__coins t-display", _rewardRow);
            _notes = UiKit.El("result__notes", _panel);

            _buttons = UiKit.El("result__buttons", column);
            UiKit.Round(IconKind.Home, () => Router.Wipe(App.ExitToHome), Tone.Ivory, _buttons, BtnSize.L);
            _replay = UiKit.Round(IconKind.Restart, () => Router.Wipe(App.RetryLevel), Tone.Blue, _buttons, BtnSize.L);
            _next = UiKit.Btn("Next", OnNext, Tone.Green, _buttons, BtnSize.XL, IconKind.Next);
            _next.AddToClassList("result__next");
        }

        private void OnNext()
        {
            if (App.Play.Mode == PlayModes.Endless) Router.Wipe(App.ContinueEndless);
            else if (App.Play.Mode == PlayModes.Daily) Router.Wipe(App.ExitToHome);
            else Router.Wipe(App.NextLevel);
        }

        protected override void OnShow()
        {
            PlayContext play = App.Play;
            AttemptResult result = play.LastResult;
            _starCount = Mathf.Clamp(result.Stars, 0, 3);
            _title.Set(_starCount >= 3 ? "title_perfect" : _starCount == 2 ? "title_great" : "title_smashed");
            _title.FitHeight(190f);
            _stars.SetImmediate(0);
            _destruction.SetValue(0f);
            _destructionText.text = Mathf.RoundToInt(result.Destruction * 100f) + "%";
            _reward = play.LastReward.Coins + play.LastBonusCoins;
            _coins.text = "+0";
            UiKit.SetVisible(_rewardRow, _reward > 0);
            _wallet.SetValue(App.Meta.Wallet.Coins - _reward);
            _notes.Clear();
            UiKit.SetVisible(_replay, play.Mode != PlayModes.Endless);
            if (play.Mode == PlayModes.Endless)
            {
                Note("Depth " + (play.Endless?.Depth ?? 0) + "  •  Score " + (play.Endless?.Score ?? 0) + "  (+" + play.LastEndlessGain + ")", Tone.Purple);
                _next.SetText("Continue");
            }
            else if (play.Mode == PlayModes.Daily)
            {
                Note(play.LastBonusCoins > 0 ? "Daily challenge complete!" : "Already completed today. Nice replay!", Tone.Blue);
                _next.SetText("Done");
            }
            else
            {
                if (play.LastReward.NewBest) Note("New best!", Tone.Gold);
                if (play.LastReward.UnlockedWorld) Note("New world unlocked!", Tone.Green);
                bool hasNext = App.Meta.Progression.NextLevelAfter(play.LevelId) != null;
                _next.SetText(hasNext ? "Next" : "Finish");
            }

            if (result.ChainLinksTotal > 0) Note("Chain links " + result.ChainLinksActivated + "/" + result.ChainLinksTotal, result.ChainLinksActivated >= result.ChainLinksTotal ? Tone.Gold : Tone.Ivory);
            UiKit.SetVisible(_notes, _notes.childCount > 0);
        }

        private void Note(string text, Tone tone)
        {
            var chip = UiKit.El("result__note", _notes);
            chip.Add(new SkinLayer("btn_" + Tones.Key(tone == Tone.Night ? Tone.Purple : tone)));
            Label l = UiKit.Text(text, "result__note-text", chip);
            l.style.color = Tones.Ink(tone);
            l.style.unityTextOutlineColor = Tones.Outline(tone);
        }

        protected override void Enter()
        {
            Motion.FadeIn(Root, 0.25f);
            Motion.Pop(_title, 0.25f, 0.55f, 0.05f);
            Motion.Pop(_glow, 0.4f, 0.7f, 0.05f);
            Motion.Spin(_rays, 10f);
            Motion.FadeIn(_rays, 0.6f, 0.1f);
            Motion.SlideIn(_panel, new Vector2(0f, 120f), 0.4f, 0.3f);
            Motion.SlideIn(_buttons, new Vector2(0f, 160f), 0.4f, 0.55f + 0.32f * _starCount);
            // The session already played the victory stinger when the result was decided.
            App.PlaySfx("pop");
            float destruction = App.Play.LastResult.Destruction;
            _destruction.SetValue(destruction, true, 0.55f);
            _stars.Reveal(_starCount, OnStar, 0.45f, 0.32f);
            float coinsAt = 0.6f + 0.32f * _starCount;
            if (_reward > 0) Root.schedule.Execute(FlyCoins).StartingIn((long)(coinsAt * 1000f));
            if (_starCount >= 3) Root.schedule.Execute(() => Router.Fx.Confetti(Root.worldBound, 70)).StartingIn((long)(coinsAt * 1000f));
        }

        private void OnStar(int index)
        {
            App.PlaySfx("star" + (index + 1));
            VisualElement slot = _stars.Slot(index);
            Color[] gold = { Palette.Star, Color.white, Palette.Hex("#FFE873") };
            Router.Fx.Burst(UiKit.Center(slot), 14, "fx_sparkle", gold, 1100f, 0.65f, 56f, 900f);
            Motion.Shake(_panel, 4f, 0.18f);
        }

        private void FlyCoins()
        {
            if (!IsVisible) return;
            int count = Mathf.Clamp(_reward / 8 + 4, 4, 12);
            Motion.CountUp(_coins, 0, _reward, 0.8f, "+");
            Router.Fx.FlyTo("icon_coin", UiKit.Center(_coinIcon), _wallet.IconAnchor, count, 76f, () =>
            {
                _wallet.Pulse();
                App.PlaySfx("coin");
            });
            _wallet.SetValue(App.Meta.Wallet.Coins, true);
        }

        protected override void OnHide()
        {
            Motion.Kill(_rays);
        }

        public override bool OnBack()
        {
            Router.Wipe(App.ExitToHome);
            return true;
        }
    }

    /// <summary>Miss: what went wrong in one line, then the fastest way back in (retry, hint, revive).</summary>
    public sealed class FailureScreen : UiScreen
    {
        private IconView _title;
        private Slab _panel;
        private IconView _reasonIcon;
        private Label _reason;
        private Label _detail;
        private Label _endless;
        private VisualElement _buttons;
        private DsButton _retry;
        private DsButton _hint;
        private DsButton _revive;
        private DsButton _endRun;

        protected override void Build()
        {
            var dim = UiKit.El("scrim", Root, true);
            dim.style.backgroundColor = new Color(0.07f, 0.05f, 0.17f, 0.62f);
            var column = UiKit.El("result__column result__column--fail", Safe);
            _title = new IconView("title_so_close");
            _title.AddToClassList("result__title");
            column.Add(_title);
            _panel = Layout.Paper(column, "result__panel");
            var reasonRow = UiKit.El("fail__reason", _panel);
            _reasonIcon = UiKit.Icon("icon_crystal", 120f, reasonRow);
            var texts = UiKit.El("fail__texts", reasonRow);
            _reason = UiKit.Text("", "fail__reason-text t-heading", texts);
            _detail = UiKit.Text("", "t-caption", texts);
            _endless = UiKit.Text("", "fail__endless t-strong t-center", _panel);

            _buttons = UiKit.El("fail__buttons", column);
            _retry = UiKit.Btn("Try again", () => Router.Wipe(App.RetryLevel), Tone.Green, _buttons, BtnSize.XL, IconKind.Restart);
            _hint = UiKit.Btn("Hint", () => App.UseHint(), Tone.Gold, _buttons, BtnSize.L, IconKind.Lightbulb);
            _revive = UiKit.Btn("Revive", () => App.WatchRewardedAd("endless_revive", ok =>
            {
                if (ok) App.ReviveEndless();
            }), Tone.Blue, _buttons, BtnSize.L, IconKind.Video);
            _endRun = UiKit.Btn("End run", App.EndEndless, Tone.Ivory, _buttons, BtnSize.M, IconKind.Close);
            DsButton home = UiKit.Round(IconKind.Home, () => Router.Wipe(App.ExitToHome), Tone.Ivory, _buttons);
            home.AddToClassList("fail__home");
        }

        protected override void OnShow()
        {
            PlayContext play = App.Play;
            AttemptResult result = play.LastResult;
            int remaining = result.TargetsTotal - result.TargetsCleared;
            _detail.text = "";
            if (!string.IsNullOrEmpty(play.FailNote))
            {
                _title.Set("title_not_quite");
                _reasonIcon.Set("icon_chain");
                _reason.text = play.FailNote;
            }
            else if (result.Reason == FailReason.ProtectedBroken)
            {
                _title.Set("title_oops");
                _reasonIcon.Set("icon_vase");
                _reason.text = result.ProtectedLost > 1 ? result.ProtectedLost + " vases broke!" : "A vase broke!";
                _detail.text = "Find a path that keeps the blue vases safe.";
            }
            else
            {
                _title.Set(remaining == 1 ? "title_so_close" : "title_not_quite");
                bool blocks = App.Play.Level.objectives.toppleBlocks;
                _reasonIcon.Set(blocks ? "icon_domino" : "icon_crystal");
                string noun = blocks ? "block" : "crystal";
                _reason.text = remaining == 1 ? "1 " + noun + " is still standing" : remaining + " " + noun + "s are still standing";
                if (result.TimedOut) _detail.text = "The chain reaction ran out of time.";
            }

            UiKit.SetVisible(_detail, _detail.text.Length > 0);
            _title.FitHeight(180f);
            bool endless = play.Mode == PlayModes.Endless;
            UiKit.SetVisible(_retry, !endless);
            UiKit.SetVisible(_hint, !endless && App.CanUseHint);
            bool free = play.FailStreak >= 3;
            _hint.SetText(free ? "Free hint" : "Hint");
            _hint.SetIcon(free ? "glyph_bulb" : "glyph_video");
            bool canRevive = endless && play.Endless != null && play.Endless.CanRevive && App.Ads.IsReady(AdFormat.Rewarded) && App.Meta.AdPolicy.CanOfferRewarded();
            UiKit.SetVisible(_revive, canRevive);
            UiKit.SetVisible(_endRun, endless);
            _endless.text = endless && play.Endless != null ? "Depth " + play.Endless.Depth + "  •  Score " + play.Endless.Score : "";
            UiKit.SetVisible(_endless, endless);
        }

        protected override void Enter()
        {
            Motion.FadeIn(Root, 0.25f);
            Motion.Pop(_title, 0.4f, 0.45f, 0.05f, () => Motion.Shake(_title, 10f, 0.3f));
            Motion.SlideIn(_panel, new Vector2(0f, 120f), 0.38f, 0.2f);
            Motion.SlideIn(_buttons, new Vector2(0f, 160f), 0.38f, 0.32f);
            App.PlaySfx("pop");
        }

        public override bool OnBack()
        {
            Router.Wipe(App.ExitToHome);
            return true;
        }
    }

    /// <summary>End of an endless run: depth reached, score counting up, personal best.</summary>
    public sealed class EndlessSummaryScreen : UiScreen
    {
        private IconView _title;
        private Slab _panel;
        private Label _depth;
        private Label _score;
        private Label _best;
        private VisualElement _newBest;
        private VisualElement _buttons;

        protected override void Build()
        {
            Layout.Background(Root, Palette.Hex("#7A4FD6"), Palette.Hex("#22165A"), 0.07f);
            var column = UiKit.El("result__column", Safe);
            _title = new IconView("title_run_over");
            _title.AddToClassList("result__title");
            column.Add(_title);
            _panel = Layout.Paper(column, "result__panel endless__panel");
            UiKit.Text("Depth reached", "t-caption t-center", _panel);
            _depth = UiKit.Text("0", "endless__depth t-display", _panel);
            UiKit.Text("Score", "t-caption t-center endless__score-label", _panel);
            _score = UiKit.Text("0", "endless__score t-display", _panel);
            _newBest = UiKit.El("result__note endless__best-chip", _panel);
            _newBest.Add(new SkinLayer("btn_gold"));
            UiKit.Text("New best!", "result__note-text", _newBest).style.unityTextOutlineColor = Tones.Outline(Tone.Gold);
            _best = UiKit.Text("", "t-caption t-center", _panel);
            _buttons = UiKit.El("result__buttons", column);
            UiKit.Btn("Home", () => Router.Wipe(App.ExitToHome), Tone.Ivory, _buttons, BtnSize.L, IconKind.Home);
            UiKit.Btn("Play again", () => Router.Wipe(App.StartEndless), Tone.Green, _buttons, BtnSize.XL, IconKind.Infinity).AddToClassList("result__next");
        }

        protected override void OnShow()
        {
            EndlessRun run = App.Play.Endless;
            PlayerStats stats = App.Meta.Data.stats;
            int depth = run?.Depth ?? 0;
            int score = run?.Score ?? 0;
            _title.FitHeight(180f);
            _depth.text = depth.ToString();
            _score.text = "0";
            bool best = score > 0 && score >= stats.endlessBestScore;
            UiKit.SetVisible(_newBest, best);
            _best.text = "Best: depth " + stats.endlessBestDepth + "  •  score " + stats.endlessBestScore;
        }

        protected override void Enter()
        {
            Motion.FadeIn(Root, 0.25f);
            Motion.Pop(_title, 0.4f, 0.45f, 0.05f);
            Motion.SlideIn(_panel, new Vector2(0f, 120f), 0.38f, 0.2f);
            Motion.SlideIn(_buttons, new Vector2(0f, 160f), 0.38f, 0.4f);
            int score = App.Play.Endless?.Score ?? 0;
            Motion.CountUp(_score, 0, score, Mathf.Clamp(score * 0.002f, 0.6f, 1.4f), "", null, 0.45f);
            if (_newBest.style.display != DisplayStyle.None) Motion.Pop(_newBest, 0.3f, 0.4f, 1.2f);
        }

        public override bool OnBack()
        {
            Router.Wipe(App.ExitToHome);
            return true;
        }
    }
}
