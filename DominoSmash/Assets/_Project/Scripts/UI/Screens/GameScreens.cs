using DominoSmash.Core;
using DominoSmash.Gameplay;
using DominoSmash.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace DominoSmash.UI
{
    public sealed class HudScreen : UiScreen
    {
        private Label _title;
        private Label _targets;
        private Label _protected;
        private VisualElement _protectedPill;
        private Label _hint;
        private Button _fire;
        private Label _shots;
        private VisualElement _boosterBar;
        private readonly Button[] _boosterButtons = new Button[3];
        private readonly Label[] _boosterCounts = new Label[3];
        private Slider _power;
        private VisualElement _powerRow;
        private SubscriptionBag _subs;
        private float _hintTimer;
        private bool _aimHintPending;
        private bool _fireHintPending;
        private bool _aimed;

        protected override void Build(VisualElement root)
        {
            root.pickingMode = PickingMode.Ignore;
            var top = UiKit.El("hud-top", root);
            top.pickingMode = PickingMode.Ignore;
            UiKit.IconBtn(IconKind.Pause, () => { App.PlaySfx("tap"); App.SetPaused(true); Router.Show<PauseModal>(); }, "btn btn--ghost btn--round", top);
            var mid = UiKit.El("col center", top);
            mid.pickingMode = PickingMode.Ignore;
            _title = UiKit.Text("", "subtitle", mid);
            _title.style.fontSize = 36;
            _title.pickingMode = PickingMode.Ignore;
            var pills = UiKit.El("row", mid);
            pills.pickingMode = PickingMode.Ignore;
            var targetPill = UiKit.Pill(IconKind.Crystal, Palette.Pink, out _targets, "pill", pills);
            targetPill.pickingMode = PickingMode.Ignore;
            _protectedPill = UiKit.Pill(IconKind.Vase, Palette.Hex("#3D6FD8"), out _protected, "pill", pills);
            _protectedPill.pickingMode = PickingMode.Ignore;
            UiKit.IconBtn(IconKind.Restart, () => { App.PlaySfx("tap"); App.RetryLevel(); }, "btn btn--ghost btn--round", top);

            var center = UiKit.El("hud-center", root);
            center.pickingMode = PickingMode.Ignore;
            _hint = UiKit.Text("", "hint-bubble hint-bubble--hidden", center);
            _hint.pickingMode = PickingMode.Ignore;

            var bottom = UiKit.El("hud-bottom", root);
            bottom.pickingMode = PickingMode.Ignore;
            _boosterBar = UiKit.El("col", bottom);
            _boosterBar.pickingMode = PickingMode.Ignore;
            IconKind[] icons = { IconKind.Ball, IconKind.Eye, IconKind.TwoBalls };
            for (int i = 0; i < BoosterIds.All.Length; i++)
            {
                string id = BoosterIds.All[i];
                int index = i;
                var b = new Button(() => OnBooster(id)) { text = "" };
                b.AddToClassList("booster");
                var icon = new IconElement(icons[i], i == 0 ? Palette.Ink : i == 1 ? Palette.Teal : Palette.Coral);
                icon.AddToClassList("icon");
                icon.AddToClassList("icon--big");
                icon.style.width = 92;
                icon.style.height = 92;
                b.Add(icon);
                _boosterCounts[index] = UiKit.Text("0", "booster__count", b);
                _boosterButtons[index] = b;
                _boosterBar.Add(b);
            }

            var fireCol = UiKit.El("col center", bottom);
            fireCol.pickingMode = PickingMode.Ignore;
            _powerRow = UiKit.El("row", fireCol);
            _powerRow.style.marginBottom = 16;
            _power = new Slider("Power", 0.55f, 1f) { value = 1f };
            _power.AddToClassList("ds-slider");
            _power.style.width = 380;
            _power.RegisterValueChangedCallback(e => App.Session?.Aim.SetPower(e.newValue));
            _powerRow.Add(_power);
            _shots = UiKit.Text("", "pill pill--dark", fireCol);
            _shots.pickingMode = PickingMode.Ignore;
            _fire = UiKit.Btn("FIRE", () => App.Fire(), "btn btn--fire", fireCol);
        }

        private void OnBooster(string id)
        {
            App.PlaySfx("tap");
            if (!App.ToggleBooster(id))
            {
                if (App.Meta.Inventory.Count(id) <= 0)
                {
                    Router.Get<ShopScreen>().ReturnToGame = true;
                    App.SetPaused(true);
                    Router.Show<ShopScreen>();
                }
            }

            OnState(App.Session != null ? App.Session.State : SessionState.Idle);
        }

        protected override void OnShow()
        {
            _subs = new SubscriptionBag();
            _subs.Add(App.Bus.Subscribe<TargetProgressEvent>(e => RefreshCounts()));
            _subs.Add(App.Bus.Subscribe<ProtectedHitEvent>(e => RefreshCounts()));
            _subs.Add(App.Bus.Subscribe<InventoryChanged>(e => RefreshBoosters()));
            _subs.Add(App.Bus.Subscribe<SessionStateChanged>(e => OnState(e.Current)));
            Refresh();
        }

        protected override void OnHide()
        {
            _subs?.Dispose();
        }

        /// <summary>Called by the app after a (re)start.</summary>
        public void Refresh()
        {
            PlayContext play = App.Play;
            _title.text = play.Title;
            var level = play.Level;
            bool allowPower = level != null && level.cannon.allowPower;
            UiKit.SetVisible(_powerRow, allowPower);
            if (allowPower)
            {
                _power.lowValue = level.cannon.minPower;
                _power.SetValueWithoutNotify(App.Session != null ? App.Session.Aim.Power : 1f);
            }

            RefreshCounts();
            RefreshBoosters();
            OnState(App.Session != null ? App.Session.State : SessionState.Idle);
            TutorialState tutorial = App.Meta.Data.tutorial;
            _aimed = false;
            _aimHintPending = !tutorial.aimShown;
            _fireHintPending = !tutorial.fireShown;
            if (_aimHintPending) ShowHint("Drag anywhere to aim the cannon", 99f);
            else if (level != null && !tutorial.protectShown && level.CountRole(Levels.ObjectRoles.Protected) > 0)
            {
                tutorial.protectShown = true;
                ShowHint("Smash the crystals — but don't break the blue vases!", 4.5f);
            }
            else if (level != null && !string.IsNullOrEmpty(level.hint) && play.Attempt <= 1) ShowHint(level.hint, 4f);
            else if (play.Modifier != ChallengeModifier.None && play.Mode == PlayModes.Daily) ShowHint(ChallengeText.Describe(play.Modifier), 3.5f);
            else HideHint();
        }

        private void RefreshCounts()
        {
            var context = App.Session?.Context;
            if (context == null) return;
            _targets.text = context.TargetsCleared + "/" + context.TargetsTotal;
            int intact = context.ProtectedTotal - context.ProtectedLost;
            _protected.text = intact + "/" + context.ProtectedTotal;
            UiKit.SetVisible(_protectedPill, context.ProtectedTotal > 0);
        }

        private void RefreshBoosters()
        {
            bool aiming = App.Session != null && App.Session.State == SessionState.Aiming && App.Session.ShotsUsed == 0;
            for (int i = 0; i < BoosterIds.All.Length; i++)
            {
                string id = BoosterIds.All[i];
                int count = App.Meta.Inventory.Count(id);
                bool armed = App.IsBoosterArmed(id);
                _boosterCounts[i].text = count > 0 ? count.ToString() : "+";
                _boosterButtons[i].EnableInClassList("booster--active", armed);
                _boosterButtons[i].SetEnabled(aiming || armed);
            }

            bool endlessOrDaily = App.Play.Mode != PlayModes.Campaign;
            UiKit.SetVisible(_boosterBar, !endlessOrDaily || App.Play.Mode == PlayModes.Endless);
        }

        private void OnState(SessionState state)
        {
            bool aiming = state == SessionState.Aiming;
            _fire.SetEnabled(aiming);
            UiKit.SetVisible(_fire, aiming || state == SessionState.Intro);
            var session = App.Session;
            int left = session != null ? session.ShotsAvailable - session.ShotsUsed : 0;
            _shots.text = left > 1 ? left + " shots" : "";
            UiKit.SetVisible(_shots, left > 1 && aiming);
            if (state == SessionState.Flight && _fireHintPending)
            {
                _fireHintPending = false;
                App.Meta.Data.tutorial.fireShown = true;
                HideHint();
            }

            RefreshBoosters();
            RefreshCounts();
        }

        private void ShowHint(string text, float seconds)
        {
            _hint.text = text;
            _hint.RemoveFromClassList("hint-bubble--hidden");
            _hintTimer = seconds;
        }

        private void HideHint()
        {
            _hint.AddToClassList("hint-bubble--hidden");
            _hintTimer = 0f;
        }

        public override void Tick(float deltaTime)
        {
            var session = App.Session;
            if (session == null) return;
            if (_hintTimer > 0f)
            {
                _hintTimer -= deltaTime;
                if (_hintTimer <= 0f) HideHint();
            }

            if (_aimHintPending && session.Input.IsDragging)
            {
                _aimed = true;
            }

            if (_aimHintPending && _aimed && !session.Input.IsDragging)
            {
                _aimHintPending = false;
                App.Meta.Data.tutorial.aimShown = true;
                if (_fireHintPending) ShowHint("Happy with the aim? Tap FIRE!", 99f);
                else HideHint();
            }
        }

        public override bool OnBack()
        {
            App.SetPaused(true);
            Router.Show<PauseModal>();
            return true;
        }
    }

    public sealed class PauseModal : UiScreen
    {
        public PauseModal()
        {
            IsModal = true;
        }

        protected override void Build(VisualElement root)
        {
            root.AddToClassList("center");
            var panel = UiKit.El("panel col center", root);
            panel.style.width = 760;
            UiKit.Text("Paused", "heading", panel);
            UiKit.Btn("Resume", Resume, "btn btn--primary btn--big", panel, IconKind.Play).style.width = 600;
            UiKit.Btn("Restart", () =>
            {
                Router.Close(this);
                App.SetPaused(false);
                App.RetryLevel();
            }, "btn btn--sky", panel, IconKind.Restart).style.width = 600;
            UiKit.Btn("Settings", () =>
            {
                Router.Get<SettingsScreen>().ReturnToGame = true;
                Router.Show<SettingsScreen>();
            }, "btn btn--ghost", panel, IconKind.Gear).style.width = 600;
            UiKit.Btn("Home", () =>
            {
                Router.Close(this);
                App.SetPaused(false);
                App.ExitToHome();
            }, "btn btn--ghost", panel, IconKind.Home).style.width = 600;
        }

        private void Resume()
        {
            App.PlaySfx("tap");
            Router.Close(this);
            App.SetPaused(false);
        }

        public override bool OnBack()
        {
            Resume();
            return true;
        }
    }

    public sealed class VictoryScreen : UiScreen
    {
        private Label _title;
        private StarsView _stars;
        private ProgressBarElement _destruction;
        private Label _destructionText;
        private Label _coins;
        private Label _extra;
        private Button _next;
        private Label _nextLabel;
        private int _coinTarget;
        private float _coinShown;

        protected override void Build(VisualElement root)
        {
            root.AddToClassList("center");
            root.style.backgroundColor = new Color(0.17f, 0.18f, 0.26f, 0.35f);
            _title = UiKit.Text("SMASHED!", "title", root);
            _title.style.fontSize = 120;
            _stars = new StarsView(true);
            _stars.style.marginTop = 30;
            _stars.style.marginBottom = 30;
            root.Add(_stars);
            var panel = UiKit.El("panel col", root);
            panel.style.width = 820;
            var row = UiKit.El("row", panel);
            UiKit.Text("Destruction", "small", row).style.width = 250;
            _destruction = new ProgressBarElement(Palette.Coral);
            row.Add(_destruction);
            _destructionText = UiKit.Text("0%", "small", row);
            _destructionText.style.width = 110;
            _destructionText.style.unityTextAlign = TextAnchor.MiddleRight;
            var coinRow = UiKit.El("row center", panel);
            coinRow.style.marginTop = 24;
            var coin = new IconElement(IconKind.Coin, Palette.Gold);
            coin.AddToClassList("icon");
            coin.AddToClassList("icon--big");
            coinRow.Add(coin);
            _coins = UiKit.Text("+0", "big-number", coinRow);
            _coins.style.marginLeft = 16;
            _extra = UiKit.Text("", "small muted", panel);
            _extra.style.unityTextAlign = TextAnchor.MiddleCenter;
            _extra.style.whiteSpace = WhiteSpace.Normal;

            var buttons = UiKit.El("row center", root);
            buttons.style.marginTop = 24;
            UiKit.IconBtn(IconKind.Home, () => { App.PlaySfx("tap"); App.ExitToHome(); }, "btn btn--ghost btn--round", buttons);
            UiKit.IconBtn(IconKind.Restart, () => { App.PlaySfx("tap"); App.RetryLevel(); }, "btn btn--ghost btn--round", buttons);
            _next = UiKit.Btn("", OnNext, "btn btn--primary btn--big", buttons, IconKind.Play);
            _nextLabel = UiKit.Text("Next", null, _next);
            _nextLabel.pickingMode = PickingMode.Ignore;
        }

        private void OnNext()
        {
            App.PlaySfx("tap");
            if (App.Play.Mode == PlayModes.Endless) App.ContinueEndless();
            else if (App.Play.Mode == PlayModes.Daily) App.ExitToHome();
            else App.NextLevel();
        }

        protected override void OnShow()
        {
            PlayContext play = App.Play;
            AttemptResult result = play.LastResult;
            _title.text = result.Stars >= 3 ? "PERFECT!" : result.Stars == 2 ? "GREAT!" : "SMASHED!";
            _stars.Reveal(result.Stars, i => App.PlaySfx("star"));
            _destruction.SetValue(0f);
            float destruction = result.Destruction;
            Root.schedule.Execute(() => _destruction.SetValue(destruction)).StartingIn(300);
            _destructionText.text = Mathf.RoundToInt(destruction * 100f) + "%";
            _coinTarget = play.LastReward.Coins + play.LastBonusCoins;
            _coinShown = 0f;
            _coins.text = "+0";
            string extra = "";
            if (play.Mode == PlayModes.Endless)
            {
                extra = "Depth " + (play.Endless?.Depth ?? 0) + "   Score " + (play.Endless?.Score ?? 0) + "  (+" + play.LastEndlessGain + ")";
                _nextLabel.text = "Continue";
            }
            else if (play.Mode == PlayModes.Daily)
            {
                extra = play.LastBonusCoins > 0 ? "Daily challenge complete!" : "Already completed today — nice replay!";
                _nextLabel.text = "Done";
            }
            else
            {
                if (play.LastReward.NewBest) extra = "New best!";
                if (play.LastReward.UnlockedWorld) extra += (extra.Length > 0 ? "  " : "") + "New world unlocked!";
                bool hasNext = App.Meta.Progression.NextLevelAfter(play.LevelId) != null;
                _nextLabel.text = hasNext ? "Next" : "Finish";
            }

            if (result.ChainLinksTotal > 0) extra += (extra.Length > 0 ? "\n" : "") + "Chain links " + result.ChainLinksActivated + "/" + result.ChainLinksTotal;
            _extra.text = extra;
        }

        public override void Tick(float deltaTime)
        {
            if (_coinShown < _coinTarget)
            {
                _coinShown = Mathf.Min(_coinTarget, _coinShown + Mathf.Max(1f, _coinTarget * 1.6f) * deltaTime);
                _coins.text = "+" + Mathf.FloorToInt(_coinShown);
            }
        }

        public override bool OnBack()
        {
            App.ExitToHome();
            return true;
        }
    }

    public sealed class FailureScreen : UiScreen
    {
        private Label _title;
        private Label _reason;
        private Button _retry;
        private Button _hint;
        private Button _revive;
        private Button _endRun;
        private Label _endless;

        protected override void Build(VisualElement root)
        {
            root.AddToClassList("center");
            root.style.backgroundColor = new Color(0.17f, 0.18f, 0.26f, 0.45f);
            _title = UiKit.Text("So close!", "title", root);
            _title.style.fontSize = 110;
            var panel = UiKit.El("panel col center", root);
            panel.style.width = 820;
            _reason = UiKit.Text("", "reason", panel);
            _endless = UiKit.Text("", "small muted", panel);
            _retry = UiKit.Btn("Try again", () => { App.PlaySfx("tap"); App.RetryLevel(); }, "btn btn--primary btn--big", panel, IconKind.Restart);
            _retry.style.width = 640;
            _hint = UiKit.Btn("Show me a hint", () => { App.PlaySfx("tap"); App.UseHint(); }, "btn", panel, IconKind.Lightbulb);
            _hint.style.width = 640;
            _revive = UiKit.Btn("Revive (watch ad)", () =>
            {
                App.WatchRewardedAd("endless_revive", ok =>
                {
                    if (ok) App.ReviveEndless();
                });
            }, "btn btn--sky", panel, IconKind.Play);
            _revive.style.width = 640;
            _endRun = UiKit.Btn("End run", () => { App.PlaySfx("tap"); App.EndEndless(); }, "btn btn--ghost", panel, IconKind.Close);
            _endRun.style.width = 640;
            var home = UiKit.IconBtn(IconKind.Home, () => { App.PlaySfx("tap"); App.ExitToHome(); }, "btn btn--ghost btn--round", root);
            home.style.marginTop = 20;
        }

        protected override void OnShow()
        {
            PlayContext play = App.Play;
            AttemptResult result = play.LastResult;
            int remaining = result.TargetsTotal - result.TargetsCleared;
            switch (result.Reason)
            {
                case FailReason.ProtectedBroken:
                    _title.text = "Oops!";
                    _reason.text = result.ProtectedLost > 1 ? result.ProtectedLost + " vases broke!" : "A vase broke!";
                    break;
                default:
                    _title.text = remaining == 1 ? "So close!" : "Not quite!";
                    _reason.text = remaining == 1 ? "1 crystal is still standing" : remaining + " crystals are still standing";
                    if (result.TimedOut) _reason.text += "\n(the reaction ran out of time)";
                    break;
            }

            if (!string.IsNullOrEmpty(play.FailNote))
            {
                _title.text = "Not quite!";
                _reason.text = play.FailNote;
            }

            bool endless = play.Mode == PlayModes.Endless;
            UiKit.SetVisible(_retry, !endless);
            UiKit.SetVisible(_hint, !endless && App.CanUseHint);
            bool canRevive = endless && play.Endless != null && play.Endless.CanRevive && App.Ads.IsReady(AdFormat.Rewarded) && App.Meta.AdPolicy.CanOfferRewarded();
            UiKit.SetVisible(_revive, canRevive);
            UiKit.SetVisible(_endRun, endless);
            _endless.text = endless && play.Endless != null ? "Depth " + play.Endless.Depth + "   Score " + play.Endless.Score : "";
            UiKit.SetVisible(_endless, endless);
            _hint.Q<Label>().text = play.FailStreak >= 3 ? "Show me a hint (free)" : "Hint (watch ad)";
        }

        public override bool OnBack()
        {
            App.ExitToHome();
            return true;
        }
    }

    public sealed class EndlessSummaryScreen : UiScreen
    {
        private Label _depth;
        private Label _score;
        private Label _best;

        protected override void Build(VisualElement root)
        {
            root.AddToClassList("center");
            UiKit.Text("Run Over", "title", root);
            var panel = UiKit.El("panel col center", root);
            panel.style.width = 760;
            _depth = UiKit.Text("", "heading", panel);
            _score = UiKit.Text("", "big-number", panel);
            _best = UiKit.Text("", "small muted", panel);
            UiKit.Btn("Play again", () => { App.PlaySfx("tap"); App.StartEndless(); }, "btn btn--primary btn--big", panel, IconKind.Infinity).style.width = 600;
            UiKit.Btn("Home", () => { App.PlaySfx("tap"); App.ExitToHome(); }, "btn btn--ghost", panel, IconKind.Home).style.width = 600;
        }

        protected override void OnShow()
        {
            EndlessRun run = App.Play.Endless;
            PlayerStats stats = App.Meta.Data.stats;
            _depth.text = "Depth " + (run?.Depth ?? 0);
            _score.text = (run?.Score ?? 0).ToString();
            _best.text = "Best: depth " + stats.endlessBestDepth + ", score " + stats.endlessBestScore;
        }

        public override bool OnBack()
        {
            App.ExitToHome();
            return true;
        }
    }
}
