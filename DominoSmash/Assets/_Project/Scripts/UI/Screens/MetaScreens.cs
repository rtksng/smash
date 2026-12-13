using System;
using System.Collections.Generic;
using DominoSmash.Core;
using DominoSmash.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace DominoSmash.UI
{
    /// <summary>Grouped settings cards: sound, controls, accessibility, graphics, privacy and data.</summary>
    public sealed class SettingsScreen : UiScreen
    {
        public bool ReturnToGame;
        private DsSlider _music;
        private DsSlider _sfx;
        private DsSlider _sensitivity;
        private DsToggle _haptics;
        private DsToggle _reducedMotion;
        private DsToggle _shake;
        private DsToggle _slowMo;
        private DsToggle _arc;
        private DsToggle _invert;
        private DsToggle _contrast;
        private DsToggle _largeText;
        private Segmented _fireWith;
        private Segmented _quality;
        private Segmented _fps;
        private Label _version;
        private ScrollView _scroll;
        private VisualElement _header;
        private bool _loading;

        protected override void Build()
        {
            Layout.MenuBackground(Root);
            var column = Layout.Column(Safe);
            Layout.Header(column, "Settings", Back, out _);
            _header = column[0];
            _scroll = Layout.Scroll(column);

            Slab sound = Card("Sound & feel");
            _music = SliderRow(sound, "glyph_music_on", "Music", 0f, 1f);
            _sfx = SliderRow(sound, "glyph_sound_on", "Sound effects", 0f, 1f);
            _haptics = ToggleRow(sound, "glyph_vibrate", "Vibration", true);

            Slab controls = Card("Controls");
            var fireRow = Row(controls, "glyph_hand", "Fire with", false);
            fireRow.AddToClassList("ds-setting--stacked");
            _fireWith = new Segmented("Lift finger", "FIRE button");
            fireRow.Add(_fireWith);
            _sensitivity = SliderRow(controls, "glyph_target", "Aim speed", 0.4f, 2f);
            _invert = ToggleRow(controls, null, "Invert up / down", false);
            _arc = ToggleRow(controls, null, "Show the aim path", false);
            _slowMo = ToggleRow(controls, null, "Slow-motion moments", true);

            Slab access = Card("Accessibility");
            _reducedMotion = ToggleRow(access, null, "Reduce motion", false);
            _shake = ToggleRow(access, null, "Screen shake", false);
            _contrast = ToggleRow(access, null, "High-contrast aim", false);
            _largeText = ToggleRow(access, null, "Larger text", true);

            Slab graphics = Card("Graphics");
            var qualityRow = Row(graphics, null, "Quality", false);
            qualityRow.AddToClassList("ds-setting--stacked");
            _quality = new Segmented("Auto", "Low", "Mid", "High");
            qualityRow.Add(_quality);
            var fpsRow = Row(graphics, null, "Frame rate", true);
            fpsRow.AddToClassList("ds-setting--stacked");
            _fps = new Segmented("30 (saver)", "60");
            fpsRow.Add(_fps);

            Slab data = Card("Privacy & data");
            var buttons = UiKit.El("settings__buttons", data);
            UiKit.Btn("Privacy choices", () =>
            {
                Router.Get<ConsentScreen>().Completed = () => Router.Show<SettingsScreen>();
                Router.Show<ConsentScreen>();
            }, Tone.Ivory, buttons, BtnSize.M, IconKind.Shield);
            UiKit.Btn("Restore purchases", () => App.RestorePurchases(ok => Router.Toast(ok ? IconKind.Check : IconKind.Close, ok ? "Purchases restored." : "Restore failed. Try again later.")),
                Tone.Ivory, buttons, BtnSize.M, IconKind.Bag);
            UiKit.Btn("Credits & licenses", () => Router.Show<CreditsScreen>(), Tone.Ivory, buttons, BtnSize.M, IconKind.Star);
            UiKit.Btn("Reset progress", () => Router.Get<ConfirmModal>().Ask("Reset everything?", "Stars, coins, boosters and settings will be erased. This cannot be undone.", "Reset", () =>
            {
                App.ResetProgress();
                Router.Toast(IconKind.Restart, "Progress reset.");
                Router.Show<HomeScreen>();
            }, Tone.Red), Tone.Red, buttons, BtnSize.M, IconKind.Restart);
            _version = UiKit.Text("", "settings__version t-hud", _scroll);

            RegisterChanges();
        }

        private Slab Card(string title)
        {
            Slab card = Layout.Card(_scroll, "settings__card");
            UiKit.Text(title, "settings__title t-heading", card);
            return card;
        }

        private static VisualElement Row(VisualElement parent, string glyph, string title, bool last)
        {
            var row = UiKit.El("ds-setting" + (last ? " ds-setting--last" : ""), parent);
            var head = UiKit.El("ds-setting__head", row);
            if (glyph != null) UiKit.Icon(glyph, 56f, head, Palette.Ink).AddToClassList("ds-setting__icon");
            UiKit.Text(title, "ds-setting__label", head);
            return row;
        }

        private static DsSlider SliderRow(VisualElement parent, string glyph, string title, float min, float max)
        {
            var row = Row(parent, glyph, title, false);
            var s = new DsSlider(min, max);
            s.AddToClassList("ds-setting__slider");
            row.Add(s);
            return s;
        }

        private static DsToggle ToggleRow(VisualElement parent, string glyph, string title, bool last)
        {
            var row = Row(parent, glyph, title, last);
            var t = new DsToggle();
            row.Add(t);
            TouchArea.Row(row, t);
            return t;
        }

        private void RegisterChanges()
        {
            _music.Changed += _ => Changed();
            _sfx.Changed += _ => Changed();
            _sensitivity.Changed += _ => Changed();
            foreach (DsToggle t in new[] { _haptics, _reducedMotion, _shake, _slowMo, _arc, _invert, _contrast, _largeText }) t.Changed += _ => Changed();
            _fireWith.Changed += _ => Changed();
            _quality.Changed += _ => Changed();
            _fps.Changed += _ => Changed();
        }

        protected override void OnShow()
        {
            _loading = true;
            GameSettings s = App.Meta.Data.settings;
            _music.Value = s.musicVolume;
            _sfx.Value = s.sfxVolume;
            _sensitivity.Value = s.aimSensitivity;
            _haptics.Value = s.haptics;
            _reducedMotion.Value = s.reducedMotion;
            _shake.Value = s.screenShake;
            _slowMo.Value = s.slowMotion;
            _arc.Value = s.showAimArc;
            _invert.Value = s.invertAim;
            _contrast.Value = s.highContrastAim;
            _largeText.Value = s.largeText;
            _fireWith.Index = s.fireWithButton ? 1 : 0;
            _quality.Index = Mathf.Clamp(s.qualityTier + 1, 0, 3);
            _fps.Index = s.targetFrameRate >= 60 ? 1 : 0;
            _version.text = App.VersionLabel;
            _loading = false;
        }

        protected override void Enter()
        {
            Motion.FadeIn(Root, 0.2f);
            Motion.SlideIn(_header, new Vector2(0f, -100f), 0.3f);
            int n = Mathf.Min(_scroll.contentContainer.childCount, 4);
            for (int i = 0; i < n; i++) Motion.SlideIn(_scroll.contentContainer[i], new Vector2(0f, 80f), 0.32f, 0.04f + 0.05f * i);
        }

        private void Changed()
        {
            if (_loading) return;
            GameSettings s = App.Meta.Data.settings;
            s.musicVolume = _music.Value;
            s.sfxVolume = _sfx.Value;
            s.aimSensitivity = _sensitivity.Value;
            s.haptics = _haptics.Value;
            s.reducedMotion = _reducedMotion.Value;
            s.screenShake = _shake.Value;
            s.slowMotion = _slowMo.Value;
            s.showAimArc = _arc.Value;
            s.invertAim = _invert.Value;
            s.highContrastAim = _contrast.Value;
            s.largeText = _largeText.Value;
            s.fireWithButton = _fireWith.Index == 1;
            s.qualityTier = Mathf.Clamp(_quality.Index - 1, -1, 2);
            s.targetFrameRate = _fps.Index == 1 ? 60 : 30;
            App.ApplySettings();
            App.Meta.SaveSystem.MarkDirty();
        }

        private void Back()
        {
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
            UiKit.Feedback("back");
            Back();
            return true;
        }
    }

    /// <summary>Boosters for coins, free coins for an optional video, and the store's products.</summary>
    public sealed class ShopScreen : UiScreen
    {
        public bool ReturnToGame;
        private CurrencyPill _coins;
        private VisualElement _boosters;
        private VisualElement _products;
        private DsButton _watch;
        private Label _watchNote;
        private Label _storeNote;
        private ScrollView _scroll;
        private VisualElement _header;
        private SubscriptionBag _subs;

        protected override void Build()
        {
            Layout.MenuBackground(Root);
            var column = Layout.Column(Safe);
            VisualElement right = Layout.Header(column, "Shop", Back, out _);
            _header = column[0];
            _coins = new CurrencyPill("icon_coin");
            right.Add(_coins);
            _scroll = Layout.Scroll(column);

            UiKit.Text("Boosters", "shop__section t-display", _scroll);
            UiKit.Text("Every level can be solved without them. They just make it easier.", "shop__caption t-hud", _scroll);
            _boosters = UiKit.El("shop__list", _scroll);

            UiKit.Text("Free coins", "shop__section t-display", _scroll);
            Slab free = Layout.Card(_scroll, "shop-item");
            UiKit.Icon("icon_coin", 120f, free).AddToClassList("shop-item__icon");
            var texts = UiKit.El("shop-item__texts", free);
            UiKit.Text("+25 coins", "shop-item__name t-heading", texts);
            _watchNote = UiKit.Text("Watch an optional video. Up to 12 a day.", "t-caption", texts);
            _watch = UiKit.Btn("Watch", WatchAd, Tone.Blue, free, BtnSize.S, IconKind.Video);
            _watch.AddToClassList("shop-item__buy");

            UiKit.Text("Support the game", "shop__section t-display", _scroll);
            _storeNote = UiKit.Text("", "shop__caption t-hud", _scroll);
            _products = UiKit.El("shop__list", _scroll);
        }

        protected override void OnShow()
        {
            _subs = new SubscriptionBag();
            _subs.Add(App.Bus.Subscribe<CoinsChanged>(e => _coins.SetValue(e.Coins, true)));
            _coins.SetValue(App.Meta.Wallet.Coins);
            BuildBoosters();
            BuildProducts();
            _watch.Interactable = App.Ads.IsReady(AdFormat.Rewarded) && App.Meta.AdPolicy.CanOfferRewarded();
        }

        protected override void OnHide()
        {
            _subs?.Dispose();
        }

        protected override void Enter()
        {
            Motion.FadeIn(Root, 0.2f);
            Motion.SlideIn(_header, new Vector2(0f, -100f), 0.3f);
            int n = Mathf.Min(_boosters.childCount, 4);
            for (int i = 0; i < n; i++) Motion.SlideIn(_boosters[i], new Vector2(0f, 80f), 0.32f, 0.05f + 0.05f * i);
        }

        private void BuildBoosters()
        {
            _boosters.Clear();
            for (int i = 0; i < BoosterCatalog.All.Length; i++)
            {
                BoosterDef booster = BoosterCatalog.All[i];
                Slab card = Layout.Card(_boosters, "shop-item");
                var iconBox = UiKit.El("shop-item__icon-box", card);
                UiKit.Icon(booster.Id == BoosterIds.SecondShot ? "icon_two_balls" : "icon_heavy_ball", 120f, iconBox);
                int owned = App.Meta.Inventory.Count(booster.Id);
                if (owned > 0)
                {
                    var badge = new Badge();
                    badge.AddToClassList("shop-item__owned");
                    badge.SetText(owned.ToString());
                    iconBox.Add(badge);
                }

                var texts = UiKit.El("shop-item__texts", card);
                UiKit.Text(booster.Name, "shop-item__name t-heading", texts);
                UiKit.Text(booster.Description, "t-caption", texts);
                DsButton buy = UiKit.Btn(booster.CoinPrice.ToString(), () => BuyBooster(booster, card), Tone.Gold, card, BtnSize.S);
                buy.SetIcon("icon_coin");
                buy.AddToClassList("shop-item__buy");
                buy.TapSound = null;
                buy.Interactable = App.Meta.Wallet.CanAfford(booster.CoinPrice) && owned < InventoryService.MaxStack;
            }
        }

        private void BuyBooster(BoosterDef booster, VisualElement card)
        {
            if (App.BuyBoosterWithCoins(booster.Id))
            {
                App.PlaySfx("coin");
                Router.Fx.Burst(UiKit.Center(card), 12, "fx_sparkle", new[] { Palette.Star, Color.white }, 900f, 0.6f, 48f, 700f);
                BuildBoosters();
            }
            else
            {
                UiKit.Feedback("back");
                Router.Toast(IconKind.Coin, "Not enough coins yet. Play levels to earn more.");
            }
        }

        private void BuildProducts()
        {
            _products.Clear();
            IStoreService store = App.Store;
            _storeNote.text = store.IsSimulated ? "Test store: no real money is charged in this build." : "";
            UiKit.SetVisible(_storeNote, store.IsSimulated);
            if (!store.IsReady)
            {
                UiKit.Text("Store unavailable right now.", "shop__caption t-hud", _products);
                return;
            }

            IReadOnlyList<StoreProduct> products = store.Products;
            for (int i = 0; i < products.Count; i++)
            {
                StoreProduct product = products[i];
                bool owned = product.Kind == ProductKind.NonConsumable && App.Meta.Data.ownedProducts.Contains(product.Id);
                Slab card = Layout.Card(_products, "shop-item");
                card.Add(ProductArt(ProductCatalog.Get(product.Id)));
                var texts = UiKit.El("shop-item__texts", card);
                UiKit.Text(product.Title, "shop-item__name t-heading", texts);
                UiKit.Text(product.Description, "t-caption", texts);
                DsButton buy = UiKit.Btn(owned ? "Owned" : product.LocalizedPrice, () => Buy(product.Id), Tone.Green, card, BtnSize.S);
                buy.AddToClassList("shop-item__buy");
                buy.Interactable = !owned && product.Available;
            }
        }

        /// <summary>
        /// A product's picture, made from what it contains: the familiar "no ads" sign for Remove Ads, a pile of coins
        /// that grows with the amount, and both booster balls for a bundle.
        /// </summary>
        private static VisualElement ProductArt(ProductDef def)
        {
            var box = UiKit.El("shop-item__icon-box shop-art");
            if (def == null)
            {
                UiKit.Icon("icon_gift", 120f, box);
            }
            else if (def.RemovesAds)
            {
                var sign = UiKit.El("no-ads", box);
                UiKit.El("no-ads__shadow", sign);
                var disc = UiKit.El("no-ads__disc", sign);
                UiKit.Text("ADS", "no-ads__text", disc);
                UiKit.El("no-ads__bar", disc);
            }
            else if (def.Boosters.Count > 0)
            {
                UiKit.Icon("icon_heavy_ball", 92f, box).AddToClassList("shop-art__back");
                UiKit.Icon("icon_two_balls", 92f, box).AddToClassList("shop-art__front");
            }
            else
            {
                int coins = def.Coins >= 1000 ? 3 : 2;
                for (int i = 0; i < coins; i++) UiKit.AddClasses(UiKit.Icon("icon_coin", 84f, box), "shop-art__coin shop-art__coin--" + (coins == 3 ? "pile" : "pair") + i);
            }

            return box;
        }

        private void Buy(string productId)
        {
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
            if (ReturnToGame)
            {
                ReturnToGame = false;
                if (!App.Play.AwaitingStart) App.SetPaused(false);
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
            UiKit.Feedback("back");
            Back();
            return true;
        }
    }

    /// <summary>Trophy cards with progress and a claim button for earned rewards.</summary>
    public sealed class AchievementsScreen : UiScreen
    {
        private ScrollView _list;
        private CurrencyPill _count;
        private VisualElement _header;

        protected override void Build()
        {
            Layout.MenuBackground(Root);
            var column = Layout.Column(Safe);
            VisualElement right = Layout.Header(column, "Trophies", () => Router.Show<HomeScreen>(), out _);
            _header = column[0];
            _count = new CurrencyPill("icon_trophy");
            right.Add(_count);
            _list = Layout.Scroll(column);
        }

        protected override void OnShow()
        {
            _list.Clear();
            AchievementService service = App.Meta.Achievements;
            int unlocked = 0;
            for (int i = 0; i < AchievementService.All.Length; i++)
            {
                AchievementDef def = AchievementService.All[i];
                AchievementState state = service.State(def.Id);
                if (state.unlocked) unlocked++;
                _list.Add(BuildCard(service, def, state));
            }

            _count.SetValue(unlocked);
        }

        private VisualElement BuildCard(AchievementService service, AchievementDef def, AchievementState state)
        {
            Slab card = Layout.Card(null, "trophy");
            var icon = UiKit.Icon("icon_trophy", 120f, card);
            icon.AddToClassList("trophy__icon");
            if (!state.unlocked) icon.style.opacity = 0.35f;
            var texts = UiKit.El("trophy__texts", card);
            UiKit.Text(def.Title, "trophy__name t-heading", texts);
            UiKit.Text(def.Description, "t-caption", texts);
            int progress = Mathf.Min(service.Progress(def), def.Goal);
            var bar = UiKit.El("trophy__progress", texts);
            var p = new ProgressBar(state.unlocked ? Tone.Green : Tone.Gold);
            p.SetValue(def.Goal > 0 ? progress / (float)def.Goal : 1f);
            bar.Add(p);
            UiKit.Text(progress + "/" + def.Goal, "trophy__count", bar);
            if (state.unlocked && !state.claimed)
            {
                DsButton claim = UiKit.Btn("+" + def.RewardCoins, () => Claim(def, card), Tone.Gold, card, BtnSize.S);
                claim.SetIcon("icon_coin");
                claim.TapSound = null;
                claim.AddToClassList("trophy__claim");
                claim.schedule.Execute(() => Motion.Breathe(claim, 0.04f, 1.2f)).StartingIn(400);
            }
            else if (state.claimed)
            {
                UiKit.Icon("badge_check", 72f, card).AddToClassList("trophy__done");
            }

            return card;
        }

        private void Claim(AchievementDef def, VisualElement card)
        {
            if (!App.Meta.Achievements.TryClaim(def.Id, App.Meta.Wallet)) return;
            App.PlaySfx("coin");
            App.Meta.SaveSystem.MarkDirty();
            Router.Fx.FlyTo("icon_coin", UiKit.Center(card), _count.IconAnchor, 6, 64f, () => App.PlaySfx("coin"));
            Router.Toast(IconKind.Coin, "+" + def.RewardCoins + " coins");
            OnShow();
        }

        protected override void Enter()
        {
            Motion.FadeIn(Root, 0.2f);
            Motion.SlideIn(_header, new Vector2(0f, -100f), 0.3f);
            int n = Mathf.Min(_list.contentContainer.childCount, 6);
            for (int i = 0; i < n; i++) Motion.SlideIn(_list.contentContainer[i], new Vector2(0f, 80f), 0.3f, 0.04f + 0.04f * i);
        }

        protected override void OnHide()
        {
            for (int i = 0; i < _list.contentContainer.childCount; i++)
            {
                VisualElement claim = _list.contentContainer[i].Q(className: "trophy__claim");
                if (claim != null) Motion.Kill(claim);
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
        protected override void Build()
        {
            Layout.MenuBackground(Root);
            var column = Layout.Column(Safe);
            Layout.Header(column, "Credits", () => Router.Show<SettingsScreen>(), out _);
            ScrollView scroll = Layout.Scroll(column);
            var logo = new IconView("logo");
            logo.AddToClassList("credits__logo");
            scroll.Add(logo);
            Slab card = Layout.Card(scroll, "credits__card");
            UiKit.Text("Made for this game", "t-heading", card);
            UiKit.Text(
                "Game design, code, levels, 3D meshes, particles, interface art and sounds were created for this project. " +
                "3D shapes are generated procedurally at runtime, interface art is rendered by the project's own tools, and every sound effect is synthesized.",
                "t-body credits__text", card);
            Slab fonts = Layout.Card(scroll, "credits__card");
            UiKit.Text("Fonts", "t-heading", fonts);
            UiKit.Text("Lilita One © 2011 Juan Montoreano, with Reserved Font Name Lilita.\nFredoka © 2016 The Fredoka Project Authors.\nBoth are used under the SIL Open Font License 1.1.",
                "t-body credits__text", fonts);
            Slab tech = Layout.Card(scroll, "credits__card");
            UiKit.Text("Technology", "t-heading", tech);
            UiKit.Text("Built with Unity (Unity Technologies) using the Universal Render Pipeline, PhysX, the Input System, Addressables and UI Toolkit, under the Unity Terms of Service.\n\n" +
                       "Inspired by the physics-puzzle genre. Not affiliated with or endorsed by any other game or publisher.",
                "t-body credits__text", tech);
        }

        public override bool OnBack()
        {
            Router.Show<SettingsScreen>();
            return true;
        }
    }

    /// <summary>Seven-day gift track. Missing a day never resets it; today's gift glows.</summary>
    public sealed class DailyRewardModal : UiScreen
    {
        private VisualElement _grid;
        private DsButton _claim;
        private Label _status;
        private VisualElement _today;

        public DailyRewardModal()
        {
            IsModal = true;
        }

        protected override void Build()
        {
            var modal = UiKit.El("ds-modal ds-modal--wide", Safe);
            Slab panel = Layout.ModalPanel(modal, new Ribbon("Daily Gifts", Tone.Gold), () => Router.Close(this));
            UiKit.Text("Come back any day. Missing a day never resets your track.", "t-caption t-center daily__intro", panel);
            _grid = UiKit.El("daily__grid", panel);
            _status = UiKit.Text("", "daily__status t-strong t-center", panel);
            _claim = UiKit.Btn("Claim", Claim, Tone.Green, panel, BtnSize.XL, IconKind.Gift);
            _claim.AddToClassList("daily__claim");
            _claim.TapSound = null;
            Body = modal;
        }

        protected override void OnShow()
        {
            _grid.Clear();
            _today = null;
            DailyRewards daily = App.Meta.Daily;
            int position = daily.TrackPosition % DailyRewards.TrackLength;
            for (int i = 0; i < DailyRewards.TrackLength; i++)
            {
                RewardBundle reward = DailyRewards.Track[i];
                bool claimed = i < position;
                bool today = i == position && daily.CanClaim;
                bool last = i == DailyRewards.TrackLength - 1;
                Slab cell = Layout.Card(_grid, "daily__cell" + (last ? " daily__cell--big" : ""), today ? Palette.Hex("#FFD86B") : (Color?)null);
                if (claimed) cell.AddToClassList("daily__cell--claimed");
                UiKit.Text("Day " + (i + 1), "daily__day t-strong", cell);
                var art = UiKit.El("daily__art", cell);
                UiKit.Icon("icon_coin", last ? 104f : 84f, art);
                if (!string.IsNullOrEmpty(reward.BoosterId)) UiKit.Icon(reward.BoosterId == BoosterIds.SecondShot ? "icon_two_balls" : "icon_heavy_ball", last ? 104f : 72f, art).AddToClassList("daily__booster");
                UiKit.Text(reward.Coins.ToString(), "daily__amount t-num", cell);
                if (claimed) UiKit.Icon("badge_check", 64f, cell).AddToClassList("daily__check");
                if (today) _today = cell;
            }

            _claim.Interactable = daily.CanClaim;
            TimeSpan wait = daily.TimeUntilNextClaim;
            _status.text = daily.CanClaim ? "Today: " + daily.NextReward : "Next gift in " + (int)wait.TotalHours + "h " + wait.Minutes + "m";
            _claim.SetText(daily.CanClaim ? "Claim" : "Come back later");
        }

        protected override void Enter()
        {
            base.Enter();
            if (_today != null) _today.schedule.Execute(() => Motion.Bob(_today, 7f, 1.3f)).StartingIn(400);
        }

        protected override void OnHide()
        {
            if (_today != null) Motion.Kill(_today);
        }

        private void Claim()
        {
            MetaGame meta = App.Meta;
            VisualElement from = _today;
            if (!meta.Daily.TryClaim(meta.Wallet, meta.Inventory, out RewardBundle reward)) return;
            App.PlaySfx("unlock");
            if (from != null)
            {
                Vector2 at = UiKit.Center(from);
                Router.Fx.Burst(at, 18, "fx_sparkle", new[] { Palette.Star, Color.white, Palette.Hex("#FF9A86") }, 1200f, 0.7f, 56f, 900f);
                Router.Fx.Confetti(Root.worldBound, 40);
            }

            Router.Toast(IconKind.Gift, "Daily gift: " + reward);
            meta.SaveSystem.MarkDirty();
            OnShow();
            Router.Get<HomeScreen>()?.Refresh();
        }

        protected override void OnScrimTap()
        {
            Router.Close(this);
        }
    }

    public sealed class ConfirmModal : UiScreen
    {
        private Ribbon _ribbon;
        private Label _body;
        private DsButton _ok;
        private Action _onConfirm;

        public ConfirmModal()
        {
            IsModal = true;
        }

        protected override void Build()
        {
            var modal = UiKit.El("ds-modal ds-modal--narrow", Safe);
            _ribbon = new Ribbon("", Tone.Blue);
            Slab panel = Layout.ModalPanel(modal, _ribbon);
            _body = UiKit.Text("", "t-body t-center confirm__body", panel);
            var row = UiKit.El("ds-modal__buttons", panel);
            DsButton cancel = UiKit.Btn("Cancel", () => Router.Close(this), Tone.Ivory, row, BtnSize.L);
            cancel.TapSound = "back";
            _ok = UiKit.Btn("OK", Confirm, Tone.Green, row, BtnSize.L);
            Body = modal;
        }

        public void Ask(string title, string body, string confirm, Action onConfirm, Tone tone = Tone.Green)
        {
            _ribbon.Text = title;
            _ribbon.SetTone(tone == Tone.Red ? Tone.Red : Tone.Blue);
            _body.text = body;
            _ok.SetText(confirm);
            _ok.Tone = tone;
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

    /// <summary>Stand-in shown by the simulated ads service: clearly labelled, closable after a short countdown.</summary>
    public sealed class SimulatedAdModal : UiScreen
    {
        private Label _title;
        private Label _countdown;
        private IconView _done;
        private DsButton _close;
        private Action<bool> _finish;
        private float _remaining;
        private bool _rewarded;

        public SimulatedAdModal()
        {
            IsModal = true;
        }

        protected override void Build()
        {
            Scrim.style.backgroundColor = new Color(0.05f, 0.03f, 0.12f, 0.95f);
            var col = UiKit.El("ad__column", Safe);
            var tag = UiKit.El("ad__tag", col);
            tag.Add(new SkinLayer("plate_night_pill"));
            UiKit.Text("SIMULATED AD", "ad__tag-text t-display", tag);
            _title = UiKit.Text("", "ad__title t-display", col);
            UiKit.Text("No ad SDK is configured in this build. Nothing is tracked or shown from the internet.", "ad__note t-hud", col);
            var ring = UiKit.El("ad__ring", col);
            Skin.Paint(ring, "fx_ring", Color.white);
            _countdown = UiKit.Text("", "ad__count t-display", ring);
            _done = new IconView("glyph_check");
            _done.AddToClassList("ad__done");
            _done.style.display = DisplayStyle.None;
            ring.Add(_done);
            _close = UiKit.Btn("Close", Close, Tone.Ivory, col, BtnSize.L, IconKind.Close);
            Body = col;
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
            _close.Interactable = done || !_rewarded;
            if (done) _countdown.text = "";
            UiKit.SetVisible(_done, done && _rewarded);
        }

        private void Close()
        {
            if (_rewarded && _remaining > 0f) return;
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
