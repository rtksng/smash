using System;
using DominoSmash.Core;
using DominoSmash.Levels;
using DominoSmash.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace DominoSmash.UI
{
    /// <summary>Boot screen: logo on a glowing playroom background, light rays and a progress bar.</summary>
    public sealed class SplashScreen : UiScreen
    {
        private ProgressBar _progress;
        private Label _status;
        private IconView _logo;
        private VisualElement _rays;

        protected override void Build()
        {
            Layout.Background(Root, Palette.Hex("#7C5EF2"), Palette.Hex("#1F1552"), 0.08f);
            var glow = UiKit.El("splash__glow", Root);
            Skin.Paint(glow, "fx_glow", new Color(1f, 0.78f, 0.36f, 0.5f));
            _rays = UiKit.El("splash__rays", Root);
            Skin.Paint(_rays, "fx_rays", new Color(1f, 0.95f, 0.8f, 0.13f));
            _rays.usageHints = UsageHints.DynamicTransform;

            var center = UiKit.El("splash__center", Safe);
            _logo = new IconView("logo");
            _logo.AddToClassList("splash__logo");
            center.Add(_logo);
            UiKit.Text("One shot. Total chaos.", "splash__tag t-hud", center);

            var bottom = UiKit.El("splash__bottom", Safe);
            _progress = new ProgressBar(Tone.Gold);
            _progress.AddToClassList("splash__bar");
            bottom.Add(_progress);
            _status = UiKit.Text("Loading...", "splash__status t-hud", bottom);
        }

        protected override void Enter()
        {
            Motion.FadeIn(Root, 0.2f);
            Motion.Pop(_logo, 0.55f, 0.6f, 0.1f, () => Motion.Breathe(_logo, 0.02f, 2.4f));
            Motion.Spin(_rays, 7f);
        }

        protected override void OnHide()
        {
            Motion.Kill(_rays);
            Motion.Kill(_logo);
        }

        public void SetProgress(float value, string status)
        {
            _progress?.SetValue(value, true);
            if (_status != null && status != null) _status.text = status;
        }
    }

    /// <summary>First-run privacy choices. Everything optional starts OFF; both buttons are equally prominent.</summary>
    public sealed class ConsentScreen : UiScreen
    {
        private DsToggle _analytics;
        private DsToggle _crash;
        private DsToggle _ads;
        private VisualElement _modal;

        public Action Completed;

        protected override void Build()
        {
            var dim = UiKit.El("scrim", Root, true);
            dim.style.backgroundColor = new Color(0.07f, 0.05f, 0.17f, 0.78f);
            var center = UiKit.El("consent__center", Safe);
            _modal = UiKit.El("ds-modal", center);
            Slab panel = Layout.ModalPanel(_modal, new Ribbon("Your Privacy", Tone.Blue));
            var intro = UiKit.El("consent__intro", panel);
            UiKit.Icon("glyph_shield", 96f, intro, Palette.Protected);
            UiKit.Text("Domino Smash plays fully offline and never collects your name, contacts, location or device identifiers. These options stay off unless you turn them on, and you can change them any time in Settings.",
                "t-body consent__text", intro);
            Slab well = Layout.Well(panel, "consent__rows");
            _analytics = Row(well, "Anonymous gameplay stats", "Level results that help us balance puzzles.", false);
            _crash = Row(well, "Crash reports", "Error details when something breaks.", false);
            _ads = Row(well, "Personalized ads", "If off, any ads you see are not personalized.", true);
            var buttons = UiKit.El("ds-modal__buttons", panel);
            UiKit.Btn("Save choices", () => Finish(false), Tone.Green, buttons, BtnSize.L);
            UiKit.Btn("Allow all", () => Finish(true), Tone.Blue, buttons, BtnSize.L);
            Body = _modal;
        }

        private static DsToggle Row(VisualElement parent, string title, string detail, bool last)
        {
            var row = UiKit.El("ds-setting" + (last ? " ds-setting--last" : ""), parent);
            var texts = UiKit.El("ds-setting__texts", row);
            UiKit.Text(title, "ds-setting__label", texts);
            UiKit.Text(detail, "t-caption", texts);
            var toggle = new DsToggle();
            row.Add(toggle);
            TouchArea.Row(row, toggle);
            return toggle;
        }

        protected override void OnShow()
        {
            ConsentState consent = App.Meta.Data.consent;
            _analytics.Value = consent.answered && consent.analytics;
            _crash.Value = consent.answered && consent.crashReports;
            _ads.Value = consent.answered && consent.personalizedAds;
        }

        protected override void Enter()
        {
            Motion.FadeIn(Root, 0.2f);
            Motion.Pop(_modal, 0.85f, 0.36f, 0.05f);
        }

        private void Finish(bool all)
        {
            if (all)
            {
                _analytics.SetValue(true, true);
                _crash.SetValue(true, true);
                _ads.SetValue(true, true);
            }

            App.SetConsent(_analytics.Value, _crash.Value, _ads.Value);
            Action done = Completed;
            Completed = null;
            if (done != null) done();
            else Router.Show<SettingsScreen>();
        }

        public override bool OnBack()
        {
            return true;
        }
    }

    /// <summary>
    /// Home: the next level waits in 3D behind the logo. Currency on top, side shortcuts with badges, and one
    /// unmistakable PLAY button at thumb height.
    /// </summary>
    public sealed class HomeScreen : UiScreen
    {
        private CurrencyPill _coins;
        private CurrencyPill _stars;
        private DsButton _play;
        private VisualElement _playWrap;
        private DsButton _daily;
        private DsButton _gifts;
        private DsButton _trophies;
        private IconView _logo;
        private VisualElement _top;
        private VisualElement _left;
        private VisualElement _right;
        private VisualElement _bottom;
        private SubscriptionBag _subs;

        protected override void Build()
        {
            Layout.Shade(Root, true, 560f, 0.6f);
            Layout.Shade(Root, false, 760f, 0.7f);

            _top = UiKit.El("home__top", Safe);
            _coins = new CurrencyPill("icon_coin", () => Router.Show<ShopScreen>());
            _top.Add(_coins);
            var topRight = UiKit.El("row", _top);
            _stars = new CurrencyPill("icon_star");
            topRight.Add(_stars);
            DsButton settings = UiKit.Round(IconKind.Gear, () => Router.Show<SettingsScreen>(), Tone.Purple, topRight);
            settings.AddToClassList("home__settings");

            _logo = new IconView("logo");
            _logo.AddToClassList("home__logo");
            Safe.Add(_logo);

            var middle = UiKit.El("home__middle", Safe);
            _left = UiKit.El("home__rail", middle);
            Shortcut(_left, IconKind.Bag, Tone.Gold, "Shop", () => Router.Show<ShopScreen>());
            _gifts = Shortcut(_left, IconKind.Gift, Tone.Red, "Gifts", () => Router.Show<DailyRewardModal>());
            _right = UiKit.El("home__rail", middle);
            _daily = Shortcut(_right, IconKind.Calendar, Tone.Blue, "Daily", () => Router.Wipe(App.PlayDailyChallenge));
            _trophies = Shortcut(_right, IconKind.Trophy, Tone.Purple, "Trophies", () => Router.Show<AchievementsScreen>());

            _bottom = UiKit.El("home__bottom", Safe);
            var modes = UiKit.El("home__modes", _bottom);
            UiKit.Btn("Worlds", () => Router.Show<WorldMapScreen>(), Tone.Blue, modes, BtnSize.M, IconKind.Map).AddToClassList("home__mode");
            UiKit.Btn("Endless", () => Router.Wipe(App.StartEndless), Tone.Purple, modes, BtnSize.M, IconKind.Infinity).AddToClassList("home__mode");
            // The idle "breathing" runs on a wrapper so pressing the button (which scales it) never stops it.
            _playWrap = UiKit.El("home__play-wrap", _bottom);
            _play = UiKit.Btn("PLAY", OnPlay, Tone.Green, _playWrap, BtnSize.XL);
            _play.AddToClassList("home__play");
            _play.SetSubText("Level 1");
        }

        private static DsButton Shortcut(VisualElement rail, IconKind icon, Tone tone, string caption, Action onClick)
        {
            var slot = UiKit.El("home__shortcut", rail);
            DsButton b = UiKit.Round(icon, onClick, tone, slot, BtnSize.L);
            UiKit.Text(caption, "home__caption t-hud", slot);
            return b;
        }

        private void OnPlay()
        {
            string next = App.Meta.Progression.NextLevelToPlay();
            if (next != null) Router.Wipe(() => App.PlayCampaignLevel(next));
        }

        protected override void OnShow()
        {
            _subs = new SubscriptionBag();
            _subs.Add(App.Bus.Subscribe<CoinsChanged>(e => _coins.SetValue(e.Coins, true)));
            Refresh();
        }

        protected override void Enter()
        {
            Motion.FadeIn(Root, 0.2f);
            Motion.SlideIn(_top, new Vector2(0f, -120f), 0.34f, 0.02f);
            Motion.Pop(_logo, 0.7f, 0.5f, 0.05f, () => Motion.Bob(_logo, 10f, 2.6f));
            Motion.SlideIn(_left, new Vector2(-220f, 0f), 0.34f, 0.12f);
            Motion.SlideIn(_right, new Vector2(220f, 0f), 0.34f, 0.12f);
            Motion.SlideIn(_bottom, new Vector2(0f, 240f), 0.36f, 0.08f);
            Motion.Kill(_playWrap);
            _playWrap.schedule.Execute(() =>
            {
                if (IsVisible) Motion.Breathe(_playWrap, 0.035f, 1.6f);
            }).StartingIn(500);
        }

        protected override void OnHide()
        {
            _subs?.Dispose();
            Motion.Kill(_playWrap);
            Motion.Kill(_logo);
        }

        public void Refresh()
        {
            MetaGame meta = App.Meta;
            _coins.SetValue(meta.Wallet.Coins);
            _stars.SetValue(meta.Progression.TotalStars);
            string next = meta.Progression.NextLevelToPlay();
            if (meta.Progression.CompletedCount >= meta.Progression.TotalLevels) _play.SetSubText("Replay any level");
            else if (next != null && App.Catalog.TryLocate(next, out int world, out int index)) _play.SetSubText("Level " + world + "-" + (index + 1));
            _daily.SetBadge(meta.Challenges.Today().CompletedToday ? null : "!");
            _gifts.SetBadge(meta.Daily.CanClaim ? "1" : null);
            int unclaimed = meta.Achievements.UnclaimedCount;
            _trophies.SetBadge(unclaimed > 0 ? unclaimed.ToString() : null);
        }

        public override bool OnBack()
        {
            Router.Get<ConfirmModal>().Ask("Quit game?", "Your progress is saved.", "Quit", () => Application.Quit(), Tone.Red);
            return true;
        }
    }

    /// <summary>Worlds as big tinted cards with emblem, progress and a lock for the ones still ahead.</summary>
    public sealed class WorldMapScreen : UiScreen
    {
        private ScrollView _list;
        private CurrencyPill _stars;
        private VisualElement _header;

        protected override void Build()
        {
            Layout.MenuBackground(Root);
            var column = Layout.Column(Safe);
            VisualElement right = Layout.Header(column, "Worlds", () => Router.Show<HomeScreen>(), out _);
            _header = right.parent;
            _stars = new CurrencyPill("icon_star");
            right.Add(_stars);
            _list = Layout.Scroll(column);
        }

        protected override void OnShow()
        {
            _list.Clear();
            _stars.SetValue(App.Meta.Progression.TotalStars);
            LevelCatalog catalog = App.Catalog;
            string next = App.Meta.Progression.NextLevelToPlay();
            int currentWorld = next != null && catalog.TryLocate(next, out int w, out _) ? w : -1;
            for (int i = 0; i < catalog.worlds.Count; i++) _list.Add(BuildCard(catalog.worlds[i], catalog.worlds[i].number == currentWorld));
        }

        private VisualElement BuildCard(WorldEntry world, bool current)
        {
            bool unlocked = App.Meta.Progression.IsWorldUnlocked(world.number);
            int stars = App.Meta.Progression.WorldStars(world.number);
            int maxStars = world.levels.Count * 3;
            Color tint = unlocked ? Palette.World(world.number) : Palette.Hex("#B9B9C9");
            Slab card = Layout.Card(null, "world-card", tint);
            var emblem = new IconView("world_" + Mathf.Clamp(world.number, 1, 8));
            emblem.AddToClassList("world-card__emblem");
            if (!unlocked) emblem.style.opacity = 0.45f;
            card.Add(emblem);
            var texts = UiKit.El("world-card__texts", card);
            UiKit.Text("WORLD " + world.number, "world-card__kicker", texts);
            var name = UiKit.Text(world.name, "world-card__name t-display", texts);
            name.style.unityTextOutlineColor = unlocked ? Palette.WorldDeep(world.number) : Palette.Hex("#55556B");
            UiKit.Text(unlocked ? world.tagline : "Finish World " + (world.number - 1) + " to unlock", "world-card__tag", texts);
            if (unlocked)
            {
                var progress = UiKit.El("world-card__progress", texts);
                UiKit.Icon("icon_star", 52f, progress);
                UiKit.Text(stars + "/" + maxStars, "world-card__count t-num", progress);
                var bar = new ProgressBar(Tone.Gold);
                bar.SetValue(maxStars > 0 ? stars / (float)maxStars : 0f);
                progress.Add(bar);
            }

            var side = UiKit.El("world-card__side", card);
            if (!unlocked) UiKit.Icon("icon_lock", 96f, side);
            else if (current)
            {
                var go = new Slab("round_green", "world-card__go");
                var play = new IconView("glyph_play");
                play.AddToClassList("world-card__play");
                go.Add(play);
                side.Add(go);
            }

            UiKit.Pressable(card, () =>
            {
                if (!unlocked)
                {
                    Motion.Shake(card, 10f, 0.32f);
                    UiKit.Feedback("back");
                    Router.Toast(IconKind.Lock, "Finish the previous world to unlock " + world.name + ".");
                    return;
                }

                Router.Get<LevelSelectScreen>().World = world.number;
                Router.Show<LevelSelectScreen>();
            }, unlocked ? "tap" : null);
            return card;
        }

        protected override void Enter()
        {
            Motion.FadeIn(Root, 0.2f);
            Motion.SlideIn(_header, new Vector2(0f, -100f), 0.3f);
            int n = Mathf.Min(_list.contentContainer.childCount, 6);
            for (int i = 0; i < n; i++) Motion.SlideIn(_list.contentContainer[i], new Vector2(0f, 90f), 0.34f, 0.05f + 0.05f * i);
        }

        public override bool OnBack()
        {
            Router.Show<HomeScreen>();
            return true;
        }
    }

    /// <summary>The levels of one world as a grid of domino tiles; the next one to play bobs and glows.</summary>
    public sealed class LevelSelectScreen : UiScreen
    {
        public int World = 1;
        private Label _title;
        private Label _tag;
        private VisualElement _grid;
        private VisualElement _background;
        private CurrencyPill _stars;
        private VisualElement _header;
        private ScrollView _scroll;

        protected override void Build()
        {
            var column = Layout.Column(Safe);
            VisualElement right = Layout.Header(column, "World", () => Router.Show<WorldMapScreen>(), out _title);
            _header = right.parent;
            _stars = new CurrencyPill("icon_star");
            right.Add(_stars);
            _tag = UiKit.Text("", "level-select__tag t-hud", column);
            _scroll = Layout.Scroll(column);
            _grid = UiKit.El("level-grid", _scroll);
        }

        protected override void OnShow()
        {
            _background?.RemoveFromHierarchy();
            _background = Layout.WorldBackground(Root, World);
            _background.SendToBack();
            WorldEntry world = App.Catalog.FindWorld(World);
            _grid.Clear();
            if (world == null) return;
            _title.text = world.name;
            _title.style.unityTextOutlineColor = Palette.WorldDeep(World);
            _tag.text = world.tagline;
            _stars.SetValue(App.Meta.Progression.WorldStars(World));
            string next = App.Meta.Progression.NextLevelToPlay();
            for (int i = 0; i < world.levels.Count; i++) _grid.Add(BuildTile(world.levels[i], i + 1, world.levels[i] == next));
            _scroll.scrollOffset = Vector2.zero;
        }

        private VisualElement BuildTile(string id, int number, bool isNext)
        {
            LevelStatus status = App.Meta.Progression.GetStatus(id);
            bool locked = status == LevelStatus.Locked;
            bool done = status == LevelStatus.Completed;
            bool current = isNext && !locked;
            var tile = UiKit.El("level-tile");
            if (current)
            {
                var glow = UiKit.El("level-tile__glow", tile);
                Skin.Paint(glow, "fx_glow", new Color(0.55f, 1f, 0.45f, 0.75f));
            }

            var face = UiKit.El("level-tile__face", tile);
            face.Add(new SkinLayer(locked ? "tile_locked" : current ? "tile_current" : done ? "tile_done" : "tile_open"));
            var top = UiKit.El("level-tile__top", face);
            if (locked)
            {
                UiKit.Icon("icon_lock", 84f, top);
            }
            else
            {
                Label num = UiKit.Text(number.ToString(), "level-tile__num", top);
                if (current) num.AddToClassList("level-tile__num--current");
                else if (done) num.AddToClassList("level-tile__num--done");
                var stars = new StarsView(false);
                stars.AddToClassList("level-tile__stars");
                stars.SetImmediate(App.Meta.Progression.StarsFor(id));
                face.Add(stars);
            }

            if (current) face.schedule.Execute(() => Motion.Bob(face, 9f, 1.5f)).StartingIn(350);
            UiKit.Pressable(tile, () =>
            {
                if (locked)
                {
                    Motion.Shake(tile, 8f, 0.3f);
                    UiKit.Feedback("back");
                    return;
                }

                Router.Wipe(() => App.PlayCampaignLevel(id));
            }, locked ? null : "tap");
            return tile;
        }

        protected override void Enter()
        {
            Motion.FadeIn(Root, 0.2f);
            Motion.SlideIn(_header, new Vector2(0f, -100f), 0.3f);
            int n = Mathf.Min(_grid.childCount, 20);
            for (int i = 0; i < n; i++)
            {
                VisualElement tile = _grid[i];
                Motion.Pop(tile, 0.6f, 0.3f, 0.04f + 0.022f * i);
            }
        }

        protected override void OnHide()
        {
            for (int i = 0; i < _grid.childCount; i++) Motion.Kill(_grid[i].Q(className: "level-tile__face"));
        }

        public override bool OnBack()
        {
            Router.Show<WorldMapScreen>();
            return true;
        }
    }
}
