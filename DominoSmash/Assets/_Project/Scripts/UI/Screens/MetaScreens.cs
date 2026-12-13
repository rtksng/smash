using System;
using System.Collections.Generic;
using DominoSmash.Core;
using DominoSmash.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace DominoSmash.UI
{
    public sealed class SettingsScreen : UiScreen
    {
        public bool ReturnToGame;
        private Slider _music;
        private Slider _sfx;
        private Slider _sensitivity;
        private Toggle _haptics;
        private Toggle _reducedMotion;
        private Toggle _shake;
        private Toggle _slowMo;
        private Toggle _arc;
        private Toggle _invert;
        private Toggle _contrast;
        private Toggle _largeText;
        private DropdownField _quality;
        private DropdownField _fps;
        private Label _version;
        private bool _loading;

        protected override void Build(VisualElement root)
        {
            root.style.backgroundColor = new Color(1f, 0.965f, 0.914f, 0.97f);
            var top = UiKit.El("topbar", root);
            UiKit.IconBtn(IconKind.Back, Back, "btn btn--ghost btn--round", top);
            UiKit.Text("Settings", "title title--ink", top).style.fontSize = 72;
            UiKit.El(null, top).style.width = 132;
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("scroll");
            root.Add(scroll);
            var panel = UiKit.El("panel", scroll);

            Section(panel, "Sound & feel");
            _music = SliderRow(panel, "Music", 0f, 1f);
            _sfx = SliderRow(panel, "Sound effects", 0f, 1f);
            _haptics = ToggleRow(panel, "Vibration");

            Section(panel, "Gameplay");
            _sensitivity = SliderRow(panel, "Aim sensitivity", 0.4f, 2f);
            _invert = ToggleRow(panel, "Invert vertical aim");
            _arc = ToggleRow(panel, "Show aim arc");
            _slowMo = ToggleRow(panel, "Slow-motion moments");

            Section(panel, "Accessibility");
            _reducedMotion = ToggleRow(panel, "Reduce motion");
            _shake = ToggleRow(panel, "Screen shake");
            _contrast = ToggleRow(panel, "High-contrast hints");
            _largeText = ToggleRow(panel, "Larger text");

            Section(panel, "Graphics");
            _quality = DropRow(panel, "Quality", new List<string> { "Auto", "Low", "Medium", "High" });
            _fps = DropRow(panel, "Frame rate", new List<string> { "30 FPS (battery saver)", "60 FPS" });

            Section(panel, "Privacy & data");
            UiKit.Btn("Privacy choices", () =>
            {
                Router.Get<ConsentScreen>().Completed = () => Router.Show<SettingsScreen>();
                Router.Show<ConsentScreen>();
            }, "btn btn--ghost", panel, IconKind.Shield);
            UiKit.Btn("Restore purchases", () => App.RestorePurchases(ok => Router.Toast(ok ? IconKind.Check : IconKind.Close, ok ? "Purchases restored." : "Restore failed. Try again later.")), "btn btn--ghost", panel, IconKind.Bag);
            UiKit.Btn("Credits & licenses", () => Router.Show<CreditsScreen>(), "btn btn--ghost", panel, IconKind.Star);
            UiKit.Btn("Reset progress", () => Router.Get<ConfirmModal>().Ask("Reset all progress?", "Stars, coins, boosters and settings will be erased. This cannot be undone.", "Reset", () =>
            {
                App.ResetProgress();
                Router.Toast(IconKind.Restart, "Progress reset.");
                Router.Show<HomeScreen>();
            }), "btn btn--accent", panel, IconKind.Restart);
            _version = UiKit.Text("", "small muted", panel);
            _version.style.unityTextAlign = TextAnchor.MiddleCenter;
            _version.style.marginTop = 20;

            RegisterChanges();
        }

        private static void Section(VisualElement parent, string title)
        {
            var label = UiKit.Text(title, "heading", parent);
            label.style.fontSize = 44;
            label.style.unityTextAlign = TextAnchor.MiddleLeft;
            label.style.marginTop = 26;
        }

        private static Slider SliderRow(VisualElement parent, string title, float min, float max)
        {
            var row = UiKit.El("setting-row", parent);
            UiKit.Text(title, null, row);
            var s = new Slider(min, max);
            s.AddToClassList("ds-slider");
            row.Add(s);
            return s;
        }

        private static Toggle ToggleRow(VisualElement parent, string title)
        {
            var row = UiKit.El("setting-row", parent);
            UiKit.Text(title, null, row);
            var t = new Toggle();
            t.AddToClassList("ds-toggle");
            row.Add(t);
            return t;
        }

        private static DropdownField DropRow(VisualElement parent, string title, List<string> choices)
        {
            var row = UiKit.El("setting-row", parent);
            UiKit.Text(title, null, row);
            var d = new DropdownField(choices, 0);
            d.AddToClassList("ds-dropdown");
            row.Add(d);
            return d;
        }

        private void RegisterChanges()
        {
            _music.RegisterValueChangedCallback(e => Changed());
            _sfx.RegisterValueChangedCallback(e => Changed());
            _sensitivity.RegisterValueChangedCallback(e => Changed());
            foreach (Toggle t in new[] { _haptics, _reducedMotion, _shake, _slowMo, _arc, _invert, _contrast, _largeText })
            {
                t.RegisterValueChangedCallback(e => Changed());
            }

            _quality.RegisterValueChangedCallback(e => Changed());
            _fps.RegisterValueChangedCallback(e => Changed());
        }

        protected override void OnShow()
        {
            _loading = true;
            GameSettings s = App.Meta.Data.settings;
            _music.value = s.musicVolume;
            _sfx.value = s.sfxVolume;
            _sensitivity.value = s.aimSensitivity;
            _haptics.value = s.haptics;
            _reducedMotion.value = s.reducedMotion;
            _shake.value = s.screenShake;
            _slowMo.value = s.slowMotion;
            _arc.value = s.showAimArc;
            _invert.value = s.invertAim;
            _contrast.value = s.highContrastAim;
            _largeText.value = s.largeText;
            _quality.index = s.qualityTier + 1;
            _fps.index = s.targetFrameRate >= 60 ? 1 : 0;
            _version.text = App.VersionLabel;
            _loading = false;
        }

        private void Changed()
        {
            if (_loading) return;
            GameSettings s = App.Meta.Data.settings;
            s.musicVolume = _music.value;
            s.sfxVolume = _sfx.value;
            s.aimSensitivity = _sensitivity.value;
            s.haptics = _haptics.value;
            s.reducedMotion = _reducedMotion.value;
            s.screenShake = _shake.value;
            s.slowMotion = _slowMo.value;
            s.showAimArc = _arc.value;
            s.invertAim = _invert.value;
            s.highContrastAim = _contrast.value;
            s.largeText = _largeText.value;
            s.qualityTier = Mathf.Clamp(_quality.index - 1, -1, 2);
            s.targetFrameRate = _fps.index == 1 ? 60 : 30;
            App.ApplySettings();
            App.Meta.SaveSystem.MarkDirty();
        }

        private void Back()
        {
            App.PlaySfx("back");
            if (ReturnToGame)
            {
                ReturnToGame = false;
                Router.Show<HudScreen>();
                Router.Show<PauseModal>();
            }
            else
            {
                Router.Show<HomeScreen>();
            }
        }

        public override bool OnBack()
        {
            Back();
            return true;
        }
    }

    public sealed class ShopScreen : UiScreen
    {
        public bool ReturnToGame;
        private Label _coins;
        private VisualElement _boosters;
        private VisualElement _products;
        private Button _watch;
        private Label _storeNote;

        protected override void Build(VisualElement root)
        {
            root.style.backgroundColor = new Color(1f, 0.965f, 0.914f, 0.97f);
            var top = UiKit.El("topbar", root);
            UiKit.IconBtn(IconKind.Back, Back, "btn btn--ghost btn--round", top);
            UiKit.Text("Shop", "title title--ink", top).style.fontSize = 72;
            UiKit.Pill(IconKind.Coin, Palette.Gold, out _coins, "pill", top);
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("scroll");
            root.Add(scroll);
            var boosterPanel = UiKit.El("panel", scroll);
            UiKit.Text("Boosters", "heading", boosterPanel);
            UiKit.Text("Every level can be solved without boosters. They just make things easier.", "small muted", boosterPanel);
            _boosters = UiKit.El("col", boosterPanel);
            var freePanel = UiKit.El("panel", scroll);
            UiKit.Text("Free coins", "heading", freePanel);
            _watch = UiKit.Btn("Watch a video: +25 coins", WatchAd, "btn btn--sky", freePanel, IconKind.Play);
            UiKit.Text("Optional. Up to 12 per day.", "small muted", freePanel);
            var iapPanel = UiKit.El("panel", scroll);
            UiKit.Text("Support the game", "heading", iapPanel);
            _storeNote = UiKit.Text("", "small muted", iapPanel);
            _products = UiKit.El("col", iapPanel);
        }

        protected override void OnShow()
        {
            _coins.text = App.Meta.Wallet.Coins.ToString();
            BuildBoosters();
            BuildProducts();
            _watch.SetEnabled(App.Ads.IsReady(AdFormat.Rewarded) && App.Meta.AdPolicy.CanOfferRewarded());
        }

        private void BuildBoosters()
        {
            _boosters.Clear();
            for (int i = 0; i < BoosterCatalog.All.Length; i++)
            {
                BoosterDef booster = BoosterCatalog.All[i];
                var card = UiKit.El("card shop-item", _boosters);
                var texts = UiKit.El("col grow", card);
                UiKit.Text(booster.Name + "  (" + App.Meta.Inventory.Count(booster.Id) + " owned)", null, texts).style.fontSize = 40;
                UiKit.Text(booster.Description, "small muted", texts);
                var buy = UiKit.Btn(booster.CoinPrice.ToString(), () =>
                {
                    if (App.BuyBoosterWithCoins(booster.Id))
                    {
                        App.PlaySfx("coin");
                        OnShow();
                    }
                    else
                    {
                        Router.Toast(IconKind.Coin, "Not enough coins yet — play levels to earn more.");
                    }
                }, "btn btn--small", card, IconKind.Coin);
                buy.SetEnabled(App.Meta.Wallet.CanAfford(booster.CoinPrice));
            }
        }

        private void BuildProducts()
        {
            _products.Clear();
            IStoreService store = App.Store;
            _storeNote.text = store.IsSimulated ? "Test store: no real money is charged in this build." : "";
            if (!store.IsReady)
            {
                UiKit.Text("Store unavailable right now.", "small muted", _products);
                return;
            }

            IReadOnlyList<StoreProduct> products = store.Products;
            for (int i = 0; i < products.Count; i++)
            {
                StoreProduct product = products[i];
                bool owned = product.Kind == ProductKind.NonConsumable && App.Meta.Data.ownedProducts.Contains(product.Id);
                var card = UiKit.El("card shop-item", _products);
                var texts = UiKit.El("col grow", card);
                UiKit.Text(product.Title, null, texts).style.fontSize = 40;
                UiKit.Text(product.Description, "small muted", texts);
                var buy = UiKit.Btn(owned ? "Owned" : product.LocalizedPrice, () => Buy(product.Id), "btn btn--small btn--primary", card);
                buy.SetEnabled(!owned && product.Available);
            }
        }

        private void Buy(string productId)
        {
            App.PlaySfx("tap");
            App.BuyProduct(productId, result =>
            {
                switch (result.Status)
                {
                    case PurchaseStatus.Succeeded:
                    case PurchaseStatus.AlreadyOwned:
                        OnShow();
                        break;
                    case PurchaseStatus.Cancelled:
                        break;
                    case PurchaseStatus.Pending:
                        Router.Toast(IconKind.Bag, "Purchase pending. It will arrive when the store confirms it.");
                        break;
                    default:
                        Router.Toast(IconKind.Close, "Purchase failed: " + (result.Error ?? result.Status.ToString()));
                        break;
                }
            });
        }

        private void WatchAd()
        {
            App.WatchRewardedAd("shop_coins", ok =>
            {
                if (!ok) return;
                App.Meta.Wallet.Earn(25, "rewarded_ad");
                App.Meta.SaveSystem.MarkDirty();
                App.PlaySfx("coin");
                OnShow();
            });
        }

        private void Back()
        {
            App.PlaySfx("back");
            if (ReturnToGame)
            {
                ReturnToGame = false;
                App.SetPaused(false);
                Router.Show<HudScreen>();
                Router.Get<HudScreen>().Refresh();
            }
            else
            {
                Router.Show<HomeScreen>();
            }
        }

        public override bool OnBack()
        {
            Back();
            return true;
        }
    }

    public sealed class AchievementsScreen : UiScreen
    {
        private ScrollView _list;

        protected override void Build(VisualElement root)
        {
            root.style.backgroundColor = new Color(1f, 0.965f, 0.914f, 0.97f);
            var top = UiKit.El("topbar", root);
            UiKit.IconBtn(IconKind.Back, () => { App.PlaySfx("back"); Router.Show<HomeScreen>(); }, "btn btn--ghost btn--round", top);
            UiKit.Text("Achievements", "title title--ink", top).style.fontSize = 64;
            UiKit.El(null, top).style.width = 132;
            _list = new ScrollView(ScrollViewMode.Vertical);
            _list.AddToClassList("scroll");
            root.Add(_list);
        }

        protected override void OnShow()
        {
            _list.Clear();
            AchievementService service = App.Meta.Achievements;
            for (int i = 0; i < AchievementService.All.Length; i++)
            {
                AchievementDef def = AchievementService.All[i];
                AchievementState state = service.State(def.Id);
                var card = UiKit.El("card", _list);
                var row = UiKit.El("row", card);
                var icon = new IconElement(IconKind.Trophy, state.unlocked ? Palette.Gold : Palette.StarOff);
                icon.AddToClassList("icon");
                icon.AddToClassList("icon--big");
                icon.style.marginRight = 20;
                row.Add(icon);
                var texts = UiKit.El("col grow", row);
                UiKit.Text(def.Title, null, texts).style.fontSize = 42;
                UiKit.Text(def.Description, "small muted", texts);
                var bar = new ProgressBarElement(Palette.Teal);
                bar.style.marginTop = 10;
                bar.SetValue(service.Progress(def) / (float)def.Goal);
                texts.Add(bar);
                if (state.unlocked && !state.claimed)
                {
                    UiKit.Btn("+" + def.RewardCoins, () =>
                    {
                        if (service.TryClaim(def.Id, App.Meta.Wallet))
                        {
                            App.PlaySfx("coin");
                            App.Meta.SaveSystem.MarkDirty();
                            OnShow();
                        }
                    }, "btn btn--small", row, IconKind.Coin);
                }
                else if (state.claimed)
                {
                    var check = new IconElement(IconKind.Check, Palette.Teal);
                    check.AddToClassList("icon");
                    row.Add(check);
                }
            }
        }

        public override bool OnBack()
        {
            Router.Show<HomeScreen>();
            return true;
        }
    }

    public sealed class CreditsScreen : UiScreen
    {
        protected override void Build(VisualElement root)
        {
            root.style.backgroundColor = new Color(1f, 0.965f, 0.914f, 0.97f);
            var top = UiKit.El("topbar", root);
            UiKit.IconBtn(IconKind.Back, () => Router.Show<SettingsScreen>(), "btn btn--ghost btn--round", top);
            UiKit.Text("Credits", "title title--ink", top).style.fontSize = 72;
            UiKit.El(null, top).style.width = 132;
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("scroll");
            root.Add(scroll);
            var panel = UiKit.El("panel", scroll);
            UiKit.Text("Domino Smash", "heading", panel);
            UiKit.Text(
                "Original game design, code, levels, meshes, particles and sounds were created for this project. " +
                "All 3D shapes are generated procedurally at runtime and every sound effect is synthesized, so the game ships no third-party art or audio.\n\n" +
                "Built with Unity (Unity Technologies) using the Universal Render Pipeline, PhysX, the Input System, Addressables and UI Toolkit, under the Unity Terms of Service.\n\n" +
                "Inspired by the physics-puzzle genre. Not affiliated with or endorsed by any other game or publisher.",
                "body", panel);
        }

        public override bool OnBack()
        {
            Router.Show<SettingsScreen>();
            return true;
        }
    }

    public sealed class DailyRewardModal : UiScreen
    {
        private VisualElement _grid;
        private Button _claim;
        private Label _status;

        public DailyRewardModal()
        {
            IsModal = true;
        }

        protected override void Build(VisualElement root)
        {
            root.AddToClassList("center");
            var panel = UiKit.El("panel col center", root);
            panel.style.width = 960;
            UiKit.Text("Daily Gifts", "heading", panel);
            UiKit.Text("Come back any day — missing a day never resets your track.", "small muted", panel).style.unityTextAlign = TextAnchor.MiddleCenter;
            _grid = UiKit.El("daily-grid", panel);
            _status = UiKit.Text("", "small", panel);
            var row = UiKit.El("row", panel);
            _claim = UiKit.Btn("Claim", Claim, "btn btn--primary btn--big", row, IconKind.Gift);
            UiKit.IconBtn(IconKind.Close, () => Router.Close(this), "btn btn--ghost btn--round", row);
        }

        protected override void OnShow()
        {
            _grid.Clear();
            DailyRewards daily = App.Meta.Daily;
            for (int i = 0; i < DailyRewards.TrackLength; i++)
            {
                RewardBundle reward = DailyRewards.Track[i];
                var cell = UiKit.El("daily-cell col", _grid);
                bool claimed = i < daily.TrackPosition;
                bool today = i == daily.TrackPosition && daily.CanClaim;
                if (claimed) cell.AddToClassList("daily-cell--claimed");
                if (today) cell.AddToClassList("daily-cell--today");
                UiKit.Text("Day " + (i + 1), "small", cell);
                var icon = new IconElement(string.IsNullOrEmpty(reward.BoosterId) ? IconKind.Coin : IconKind.Gift, string.IsNullOrEmpty(reward.BoosterId) ? Palette.Gold : Palette.Coral);
                icon.AddToClassList("icon");
                icon.AddToClassList("icon--big");
                cell.Add(icon);
                UiKit.Text(reward.Coins.ToString(), "small", cell);
            }

            _claim.SetEnabled(daily.CanClaim);
            TimeSpan wait = daily.TimeUntilNextClaim;
            _status.text = daily.CanClaim ? "Today: " + daily.NextReward : "Next gift in " + (int)wait.TotalHours + "h " + wait.Minutes + "m";
        }

        private void Claim()
        {
            MetaGame meta = App.Meta;
            if (meta.Daily.TryClaim(meta.Wallet, meta.Inventory, out RewardBundle reward))
            {
                App.PlaySfx("coin");
                Router.Toast(IconKind.Gift, "Daily gift: " + reward);
                meta.SaveSystem.MarkDirty();
                OnShow();
                Router.Get<HomeScreen>()?.Refresh();
            }
        }
    }

    public sealed class ConfirmModal : UiScreen
    {
        private Label _title;
        private Label _body;
        private Button _ok;
        private Label _okLabel;
        private Action _onConfirm;

        public ConfirmModal()
        {
            IsModal = true;
        }

        protected override void Build(VisualElement root)
        {
            root.AddToClassList("center");
            var panel = UiKit.El("panel col center", root);
            panel.style.width = 820;
            _title = UiKit.Text("", "heading", panel);
            _body = UiKit.Text("", "body", panel);
            _body.style.unityTextAlign = TextAnchor.MiddleCenter;
            var row = UiKit.El("row", panel);
            UiKit.Btn("Cancel", () => Router.Close(this), "btn btn--ghost", row);
            _ok = UiKit.Btn("", Confirm, "btn btn--accent", row);
            _okLabel = UiKit.Text("OK", null, _ok);
            _okLabel.pickingMode = PickingMode.Ignore;
        }

        public void Ask(string title, string body, string confirm, Action onConfirm)
        {
            _title.text = title;
            _body.text = body;
            _okLabel.text = confirm;
            _onConfirm = onConfirm;
            Router.Show<ConfirmModal>();
        }

        private void Confirm()
        {
            Action action = _onConfirm;
            _onConfirm = null;
            Router.Close(this);
            action?.Invoke();
        }
    }

    /// <summary>Placeholder shown by the simulated ads service — clearly labelled, closable after a short countdown.</summary>
    public sealed class SimulatedAdModal : UiScreen
    {
        private Label _title;
        private Label _countdown;
        private Button _close;
        private Action<bool> _finish;
        private float _remaining;
        private bool _rewarded;

        public SimulatedAdModal()
        {
            IsModal = true;
        }

        protected override void Build(VisualElement root)
        {
            root.AddToClassList("center");
            root.AddToClassList("ad-sim");
            _title = UiKit.Text("", "title", root);
            _title.style.fontSize = 64;
            UiKit.Text("Simulated advertisement\nNo ad SDK is configured in this build.", "subtitle", root).style.fontSize = 36;
            _countdown = UiKit.Text("", "big-number light", root);
            _close = UiKit.Btn("Close", Close, "btn btn--ghost", root, IconKind.Close);
        }

        public void Present(AdFormat format, string placement, Action<bool> finish)
        {
            _finish = finish;
            _rewarded = format == AdFormat.Rewarded;
            _title.text = _rewarded ? "Reward video" : "Ad break";
            _remaining = _rewarded ? 3f : 2f;
            Router.Show<SimulatedAdModal>();
        }

        public override void Tick(float deltaTime)
        {
            if (_remaining > 0f)
            {
                _remaining -= deltaTime;
                _countdown.text = Mathf.CeilToInt(Mathf.Max(0f, _remaining)).ToString();
            }

            bool done = _remaining <= 0f;
            _close.SetEnabled(done || !_rewarded);
            if (done) _countdown.text = _rewarded ? "Reward earned" : "";
        }

        private void Close()
        {
            bool completed = _remaining <= 0f;
            Action<bool> finish = _finish;
            _finish = null;
            Router.Close(this);
            finish?.Invoke(completed);
        }

        public override bool OnBack()
        {
            if (_remaining <= 0f || !_rewarded) Close();
            return true;
        }
    }
}
