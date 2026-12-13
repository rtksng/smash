using System.Collections.Generic;
using DominoSmash.Core;
using DominoSmash.Levels;
using DominoSmash.Meta;
using UnityEngine;
using UnityEngine.UIElements;

namespace DominoSmash.UI
{
    public sealed class SplashScreen : UiScreen
    {
        private ProgressBarElement _progress;
        private Label _status;

        protected override void Build(VisualElement root)
        {
            root.AddToClassList("center");
            root.style.backgroundColor = Palette.Hex("#FF8A5B");
            var logo = UiKit.El("col center", root);
            var icons = UiKit.El("row", logo);
            Color[] colors = { Palette.Sunflower, Palette.Teal, Palette.Sky, Palette.Lilac };
            for (int i = 0; i < 4; i++)
            {
                var block = UiKit.El(null, icons);
                block.style.width = 70;
                block.style.height = 150;
                block.style.marginLeft = 10;
                block.style.marginRight = 10;
                block.style.backgroundColor = colors[i];
                block.style.borderTopLeftRadius = block.style.borderTopRightRadius = block.style.borderBottomLeftRadius = block.style.borderBottomRightRadius = 18;
                block.style.rotate = new Rotate(new Angle(-8f + i * 9f, AngleUnit.Degree));
            }

            var title = UiKit.Text("DOMINO\nSMASH", "title", logo);
            title.style.fontSize = 150;
            title.style.marginTop = 40;
            UiKit.Text("One Shot. Total Chaos.", "subtitle", logo);
            var bar = UiKit.El("row", root);
            bar.style.width = 640;
            bar.style.marginTop = 120;
            _progress = new ProgressBarElement(Palette.Sunflower);
            bar.Add(_progress);
            _status = UiKit.Text("Loading...", "small light", root);
            _status.style.marginTop = 20;
        }

        public void SetProgress(float value, string status)
        {
            _progress?.SetValue(value);
            if (_status != null && status != null) _status.text = status;
        }
    }

    /// <summary>First-run privacy choices. Everything optional starts OFF; both buttons are equally prominent.</summary>
    public sealed class ConsentScreen : UiScreen
    {
        private Toggle _analytics;
        private Toggle _crash;
        private Toggle _ads;

        public System.Action Completed;

        protected override void Build(VisualElement root)
        {
            root.AddToClassList("center");
            root.style.backgroundColor = new Color(0.17f, 0.18f, 0.26f, 0.92f);
            var panel = UiKit.El("panel", root);
            panel.style.width = 920;
            var icon = new IconElement(IconKind.Shield, Palette.Teal);
            icon.AddToClassList("icon");
            icon.AddToClassList("icon--big");
            icon.style.alignSelf = Align.Center;
            panel.Add(icon);
            UiKit.Text("Your privacy", "heading", panel);
            UiKit.Text("Domino Smash plays fully offline and never collects your name, contacts, location or device identifiers. These options are off unless you turn them on, and you can change them any time in Settings.", "body", panel);
            _analytics = Row(panel, "Anonymous gameplay stats", "Level results that help us balance puzzles.");
            _crash = Row(panel, "Crash reports", "Error details when something breaks.");
            _ads = Row(panel, "Personalized ads", "If off, any ads you see are not personalized.");
            var buttons = UiKit.El("row", panel);
            buttons.style.marginTop = 24;
            var save = UiKit.Btn("Save choices", () => Finish(false), "btn btn--primary grow", buttons);
            var all = UiKit.Btn("Allow all", () => Finish(true), "btn btn--sky grow", buttons);
            save.style.flexBasis = 0;
            all.style.flexBasis = 0;
        }

        private static Toggle Row(VisualElement parent, string title, string detail)
        {
            var row = UiKit.El("setting-row", parent);
            var texts = UiKit.El("col grow", row);
            UiKit.Text(title, null, texts).style.fontSize = 38;
            UiKit.Text(detail, "small muted", texts);
            var toggle = new Toggle { value = false };
            toggle.AddToClassList("ds-toggle");
            row.Add(toggle);
            return toggle;
        }

        protected override void OnShow()
        {
            ConsentState consent = App.Meta.Data.consent;
            _analytics.value = consent.answered && consent.analytics;
            _crash.value = consent.answered && consent.crashReports;
            _ads.value = consent.answered && consent.personalizedAds;
        }

        private void Finish(bool all)
        {
            if (all)
            {
                _analytics.value = true;
                _crash.value = true;
                _ads.value = true;
            }

            App.SetConsent(_analytics.value, _crash.value, _ads.value);
            App.PlaySfx("tap");
            System.Action done = Completed;
            Completed = null;
            if (done != null) done();
            else Router.Show<SettingsScreen>();
        }

        public override bool OnBack()
        {
            return true;
        }
    }

    public sealed class HomeScreen : UiScreen
    {
        private Label _coins;
        private Label _playSub;
        private Label _dailyBadge;
        private Label _rewardBadge;
        private Label _achievementBadge;
        private Label _stars;
        private SubscriptionBag _subs;

        protected override void Build(VisualElement root)
        {
            var top = UiKit.El("topbar", root);
            UiKit.Pill(IconKind.Coin, Palette.Gold, out _coins, "pill", top);
            var right = UiKit.El("row", top);
            UiKit.Pill(IconKind.Star, Palette.Gold, out _stars, "pill", right);
            UiKit.IconBtn(IconKind.Gear, () => { App.PlaySfx("tap"); Router.Show<SettingsScreen>(); }, "btn btn--ghost btn--round", right);

            var center = UiKit.El("col center grow", root);
            var title = UiKit.Text("DOMINO\nSMASH", "title", center);
            title.style.fontSize = 140;
            UiKit.Text("One Shot. Total Chaos.", "subtitle", center);
            var play = UiKit.Btn("", OnPlay, "btn btn--primary btn--big", center);
            play.style.marginTop = 70;
            play.style.width = 640;
            play.style.height = 230;
            play.style.flexDirection = FlexDirection.Column;
            var playLabel = UiKit.Text("PLAY", null, play);
            playLabel.style.fontSize = 86;
            playLabel.pickingMode = PickingMode.Ignore;
            _playSub = UiKit.Text("Level 1", "small", play);
            _playSub.pickingMode = PickingMode.Ignore;
            _playSub.style.color = new Color(1f, 1f, 1f, 0.85f);

            var row = UiKit.El("row wrap", center);
            row.style.justifyContent = Justify.Center;
            row.style.marginTop = 40;
            row.style.maxWidth = 900;
            UiKit.Btn("Worlds", () => { App.PlaySfx("tap"); Router.Show<WorldMapScreen>(); }, "btn btn--ghost", row, IconKind.Map);
            var daily = UiKit.Btn("Daily", () => { App.PlaySfx("tap"); App.PlayDailyChallenge(); }, "btn btn--ghost", row, IconKind.Calendar);
            _dailyBadge = UiKit.Text("!", "badge", daily);
            UiKit.Btn("Endless", () => { App.PlaySfx("tap"); App.StartEndless(); }, "btn btn--ghost", row, IconKind.Infinity);

            var bottom = UiKit.El("row", root);
            bottom.style.justifyContent = Justify.Center;
            bottom.style.paddingBottom = 40;
            UiKit.IconBtn(IconKind.Bag, () => { App.PlaySfx("tap"); Router.Show<ShopScreen>(); }, "btn btn--sky btn--round", bottom, Color.white);
            var gift = UiKit.IconBtn(IconKind.Gift, () => { App.PlaySfx("tap"); Router.Show<DailyRewardModal>(); }, "btn btn--accent btn--round", bottom, Color.white);
            _rewardBadge = UiKit.Text("1", "badge", gift);
            var trophy = UiKit.IconBtn(IconKind.Trophy, () => { App.PlaySfx("tap"); Router.Show<AchievementsScreen>(); }, "btn btn--lilac btn--round", bottom, Color.white);
            _achievementBadge = UiKit.Text("1", "badge", trophy);
        }

        private void OnPlay()
        {
            App.PlaySfx("tap");
            string next = App.Meta.Progression.NextLevelToPlay();
            if (next != null) App.PlayCampaignLevel(next);
        }

        protected override void OnShow()
        {
            _subs = new SubscriptionBag();
            _subs.Add(App.Bus.Subscribe<CoinsChanged>(e => _coins.text = e.Coins.ToString()));
            Refresh();
        }

        protected override void OnHide()
        {
            _subs?.Dispose();
        }

        public void Refresh()
        {
            MetaGame meta = App.Meta;
            _coins.text = meta.Wallet.Coins.ToString();
            _stars.text = meta.Progression.TotalStars.ToString();
            string next = meta.Progression.NextLevelToPlay();
            if (next != null && App.Catalog.TryLocate(next, out int world, out int index))
            {
                _playSub.text = meta.Progression.CompletedCount >= meta.Progression.TotalLevels ? "All levels complete!" : "Level " + world + "-" + (index + 1);
            }

            UiKit.SetVisible(_dailyBadge, !meta.Challenges.Today().CompletedToday);
            UiKit.SetVisible(_rewardBadge, meta.Daily.CanClaim);
            int unclaimed = meta.Achievements.UnclaimedCount;
            _achievementBadge.text = unclaimed.ToString();
            UiKit.SetVisible(_achievementBadge, unclaimed > 0);
        }

        public override bool OnBack()
        {
            Router.Get<ConfirmModal>().Ask("Quit game?", "Your progress is saved.", "Quit", () => Application.Quit());
            return true;
        }
    }

    public sealed class WorldMapScreen : UiScreen
    {
        private ScrollView _list;

        protected override void Build(VisualElement root)
        {
            var top = UiKit.El("topbar", root);
            UiKit.IconBtn(IconKind.Back, () => { App.PlaySfx("back"); Router.Show<HomeScreen>(); }, "btn btn--ghost btn--round", top);
            UiKit.Text("Worlds", "title", top).style.fontSize = 72;
            UiKit.El(null, top).style.width = 132;
            _list = new ScrollView(ScrollViewMode.Vertical);
            _list.AddToClassList("scroll");
            _list.style.marginTop = 16;
            root.Add(_list);
        }

        protected override void OnShow()
        {
            _list.Clear();
            LevelCatalog catalog = App.Catalog;
            for (int i = 0; i < catalog.worlds.Count; i++)
            {
                WorldEntry world = catalog.worlds[i];
                bool unlocked = App.Meta.Progression.IsWorldUnlocked(world.number);
                int stars = App.Meta.Progression.WorldStars(world.number);
                var card = new Button(() =>
                {
                    if (!unlocked)
                    {
                        App.PlaySfx("back");
                        Router.Toast(IconKind.Lock, "Finish the previous world to unlock " + world.name + ".");
                        return;
                    }

                    App.PlaySfx("tap");
                    Router.Get<LevelSelectScreen>().World = world.number;
                    Router.Show<LevelSelectScreen>();
                }) { text = "" };
                card.AddToClassList("world-card");
                card.style.backgroundColor = Palette.World(world.number);
                if (!unlocked) card.AddToClassList("card--locked");
                UiKit.Text(world.number.ToString(), "world-card__number", card).pickingMode = PickingMode.Ignore;
                var texts = UiKit.El("col grow", card);
                texts.pickingMode = PickingMode.Ignore;
                UiKit.Text(world.name, "world-card__name", texts).pickingMode = PickingMode.Ignore;
                UiKit.Text(world.tagline, "world-card__tag", texts).pickingMode = PickingMode.Ignore;
                var status = UiKit.El("col center", card);
                status.pickingMode = PickingMode.Ignore;
                var icon = new IconElement(unlocked ? IconKind.Star : IconKind.Lock, unlocked ? Palette.Gold : Color.white);
                icon.AddToClassList("icon");
                icon.AddToClassList("icon--big");
                status.Add(icon);
                if (unlocked) UiKit.Text(stars + "/" + world.levels.Count * 3, "small", status).pickingMode = PickingMode.Ignore;
                _list.Add(card);
            }
        }

        public override bool OnBack()
        {
            Router.Show<HomeScreen>();
            return true;
        }
    }

    public sealed class LevelSelectScreen : UiScreen
    {
        public int World = 1;
        private Label _title;
        private Label _tag;
        private VisualElement _grid;

        protected override void Build(VisualElement root)
        {
            var top = UiKit.El("topbar", root);
            UiKit.IconBtn(IconKind.Back, () => { App.PlaySfx("back"); Router.Show<WorldMapScreen>(); }, "btn btn--ghost btn--round", top);
            _title = UiKit.Text("World", "title", top);
            _title.style.fontSize = 64;
            UiKit.El(null, top).style.width = 132;
            _tag = UiKit.Text("", "subtitle", root);
            _tag.style.fontSize = 36;
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("scroll");
            root.Add(scroll);
            _grid = UiKit.El("row wrap", scroll);
            _grid.style.justifyContent = Justify.Center;
            _grid.style.paddingTop = 20;
        }

        protected override void OnShow()
        {
            WorldEntry world = App.Catalog.FindWorld(World);
            _grid.Clear();
            if (world == null) return;
            _title.text = world.name;
            _tag.text = world.tagline;
            string next = App.Meta.Progression.NextLevelToPlay();
            for (int i = 0; i < world.levels.Count; i++)
            {
                string id = world.levels[i];
                LevelStatus status = App.Meta.Progression.GetStatus(id);
                var cell = new Button(() =>
                {
                    if (status == LevelStatus.Locked)
                    {
                        App.PlaySfx("back");
                        return;
                    }

                    App.PlaySfx("tap");
                    App.PlayCampaignLevel(id);
                }) { text = "" };
                cell.AddToClassList("level-cell");
                cell.AddToClassList("col");
                if (status == LevelStatus.Completed) cell.AddToClassList("level-cell--done");
                else if (status == LevelStatus.Locked) cell.AddToClassList("level-cell--locked");
                if (id == next && status == LevelStatus.Unlocked) cell.AddToClassList("level-cell--next");
                if (status == LevelStatus.Locked)
                {
                    var lockIcon = new IconElement(IconKind.Lock, new Color(0.17f, 0.18f, 0.26f, 0.4f));
                    lockIcon.AddToClassList("icon");
                    cell.Add(lockIcon);
                }
                else
                {
                    UiKit.Text((i + 1).ToString(), null, cell).pickingMode = PickingMode.Ignore;
                    var stars = new StarsView(false);
                    stars.AddToClassList("mini-stars");
                    stars.SetImmediate(App.Meta.Progression.StarsFor(id));
                    cell.Add(stars);
                }

                _grid.Add(cell);
            }
        }

        public override bool OnBack()
        {
            Router.Show<WorldMapScreen>();
            return true;
        }
    }
}
