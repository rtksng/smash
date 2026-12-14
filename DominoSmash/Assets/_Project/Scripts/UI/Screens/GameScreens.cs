using System.Collections.Generic;
using DominoSmash.Core;
using DominoSmash.Gameplay;
using DominoSmash.Levels;
using DominoSmash.Meta;
using DominoSmash.Physics;
using UnityEngine;
using UnityEngine.UIElements;

namespace DominoSmash.UI
{
    public enum GoalKind
    {
        Targets,
        Protected,
        Chain,
        Destruction
    }

    /// <summary>One win condition of the current level, with its live count.</summary>
    public struct Goal
    {
        public GoalKind Kind;
        public string Icon;
        public string Text;
        public int Current;
        public int Total;

        /// <summary>Protected goals count what is still intact; they fail, they never "complete" early.</summary>
        public bool Failed => Kind == GoalKind.Protected && Current < Total;

        public bool Met => Kind == GoalKind.Protected ? Current >= Total : Current >= Total;

        public string Count => Kind == GoalKind.Destruction ? Current + "%" : Current + "/" + Total;
    }

    /// <summary>Reads a level's win conditions the same way <see cref="OutcomeEvaluator"/> judges them.</summary>
    public static class GoalBook
    {
        public static void Build(List<Goal> goals, LevelDefinition level, SimulationContext context, PlayContext play, float destruction)
        {
            goals.Clear();
            if (level == null) return;
            ObjectiveDefinition o = level.objectives;
            int targets = context != null && context.TargetsTotal > 0 ? context.TargetsTotal : level.CountRole(ObjectRoles.Target);
            int guarded = context != null && context.ProtectedTotal > 0 ? context.ProtectedTotal : level.CountRole(ObjectRoles.Protected);
            int chain = context != null && context.ChainLinksTotal > 0 ? context.ChainLinksTotal : CountChainLinks(level);
            if (o.clearAllTargets && targets > 0)
            {
                goals.Add(new Goal
                {
                    Kind = GoalKind.Targets,
                    Icon = o.toppleBlocks ? "icon_domino" : "icon_crystal",
                    Text = o.toppleBlocks ? (targets == 1 ? "Knock down the block" : "Knock down all " + targets + " blocks") : targets == 1 ? "Smash the crystal" : "Smash all " + targets + " crystals",
                    Current = context != null ? context.TargetsCleared : 0,
                    Total = targets
                });
            }

            if (o.protectAll && guarded > 0)
            {
                goals.Add(new Goal
                {
                    Kind = GoalKind.Protected,
                    Icon = "icon_vase",
                    Text = guarded == 1 ? "Keep the vase safe" : "Keep all " + guarded + " vases safe",
                    Current = guarded - (context != null ? context.ProtectedLost : 0),
                    Total = guarded
                });
            }

            bool chainRule = o.requireAllMechanisms || (play != null && play.Mode == PlayModes.Daily && play.Modifier == ChallengeModifier.PerfectChain);
            if (chainRule && chain > 0)
            {
                goals.Add(new Goal
                {
                    Kind = GoalKind.Chain,
                    Icon = "icon_chain",
                    Text = "Set off every chain link",
                    Current = context != null ? context.ChainLinksActivated : 0,
                    Total = chain
                });
            }

            if (o.minDestruction > 0.001f)
            {
                int needed = Mathf.RoundToInt(o.minDestruction * 100f);
                goals.Add(new Goal
                {
                    Kind = GoalKind.Destruction,
                    Icon = "icon_domino",
                    Text = "Knock down " + needed + "% of the level",
                    Current = Mathf.RoundToInt(destruction * 100f),
                    Total = needed
                });
            }
        }

        public static int CountChainLinks(LevelDefinition level)
        {
            int n = 0;
            for (int i = 0; i < level.objects.Count; i++)
            {
                if (level.objects[i].chainLink) n++;
            }

            return n;
        }

        /// <summary>One line that says what to do: "Smash all 3 crystals · keep the vase safe".</summary>
        public static string Sentence(List<Goal> goals)
        {
            if (goals.Count == 0) return "Cause as much chaos as you can!";
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < goals.Count; i++)
            {
                string t = goals[i].Text;
                if (i > 0)
                {
                    sb.Append("  •  ");
                    t = char.ToLowerInvariant(t[0]) + t.Substring(1);
                }

                sb.Append(t);
            }

            return sb.ToString();
        }

        /// <summary>Destruction needed for the third star when the level has no chain links.</summary>
        public static float ThreeStarDestruction(ObjectiveDefinition o)
        {
            return Mathf.Min(0.95f, o.twoStarDestruction + 0.3f);
        }
    }

    /// <summary>Compact live counter for one goal: icon, count, a check when met, a shake when it fails.</summary>
    public sealed class GoalChip : VisualElement
    {
        private readonly IconView _icon;
        private readonly Label _count;
        private readonly IconView _badge;
        private GoalKind _kind;
        private int _shown = int.MinValue;
        private bool _met;
        private bool _failed;

        public VisualElement Icon => _icon;

        public GoalChip()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("goal");
            Add(new SkinLayer("plate_night_pill"));
            _icon = new IconView("icon_crystal");
            _icon.AddToClassList("goal__icon");
            Add(_icon);
            _count = UiKit.Text("0/0", "goal__count t-num", this);
            _badge = new IconView("badge_check");
            _badge.AddToClassList("goal__badge");
            _badge.style.display = DisplayStyle.None;
            Add(_badge);
        }

        public void Set(Goal goal, bool animate)
        {
            bool changed = _shown != goal.Current || _kind != goal.Kind;
            _kind = goal.Kind;
            _shown = goal.Current;
            if (_icon.Sprite != goal.Icon) _icon.Set(goal.Icon);
            _count.text = goal.Count;
            bool met = goal.Kind != GoalKind.Protected && goal.Met;
            bool failed = goal.Failed;
            EnableInClassList("goal--met", met);
            EnableInClassList("goal--failed", failed);
            if (met != _met)
            {
                _met = met;
                _badge.Set(met ? "badge_check" : "badge_dot");
                _badge.style.display = met ? DisplayStyle.Flex : DisplayStyle.None;
                if (met && animate) Motion.Pop(_badge, 0.3f, 0.36f);
            }

            if (failed && !_failed && animate)
            {
                Motion.Shake(this, 16f, 0.45f);
                UiKit.Feedback("back");
            }

            _failed = failed;
            if (changed && animate && !failed) Motion.Bump(_icon, 0.3f, 0.3f);
        }

        public void ResetState()
        {
            _shown = int.MinValue;
            _met = false;
            _failed = false;
            _badge.style.display = DisplayStyle.None;
            RemoveFromClassList("goal--met");
            RemoveFromClassList("goal--failed");
        }
    }

    /// <summary>Destruction meter shown during the reaction, with the star thresholds marked on it.</summary>
    public sealed class StarMeter : VisualElement
    {
        private readonly ProgressBar _bar;
        private readonly IconView _two;
        private readonly IconView _three;
        private readonly Label _value;
        private bool _twoLit;
        private bool _threeLit;

        public StarMeter()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("meter");
            var track = UiKit.El("meter__track", this);
            _bar = new ProgressBar(Tone.Gold);
            track.Add(_bar);
            _two = Notch(track);
            _three = Notch(track);
            _value = UiKit.Text("0%", "meter__value t-num", this);
        }

        private static IconView Notch(VisualElement parent)
        {
            var star = new IconView("icon_star_empty");
            star.AddToClassList("meter__star");
            parent.Add(star);
            return star;
        }

        public void Setup(float two, float three, bool showThree)
        {
            _two.style.left = Length.Percent(Mathf.Clamp01(two) * 100f);
            _three.style.left = Length.Percent(Mathf.Clamp01(three) * 100f);
            UiKit.SetVisible(_three, showThree);
            _twoLit = _threeLit = false;
            _two.Set("icon_star_empty");
            _three.Set("icon_star_empty");
            _bar.SetValue(0f);
            _value.text = "0%";
            _setupTwo = two;
            _setupThree = three;
        }

        private float _setupTwo;
        private float _setupThree;

        public void SetValue(float destruction)
        {
            _bar.SetValue(destruction, true);
            _value.text = Mathf.RoundToInt(destruction * 100f) + "%";
            if (!_twoLit && destruction >= _setupTwo)
            {
                _twoLit = true;
                _two.Set("icon_star");
                Motion.Pop(_two, 1.8f, 0.34f);
                UiKit.Feedback("star");
            }

            if (!_threeLit && _three.style.display != DisplayStyle.None && destruction >= _setupThree)
            {
                _threeLit = true;
                _three.Set("icon_star");
                Motion.Pop(_three, 1.8f, 0.34f);
                UiKit.Feedback("star");
            }
        }
    }

    /// <summary>
    /// In-game HUD. The level's goals are always on screen with live counters; the info button explains the level
    /// (and pauses). Aiming feedback shows what lifting the finger will do: fire, cancel, or nothing yet.
    /// </summary>
    public sealed class HudScreen : UiScreen
    {
        private const float PollSeconds = 0.2f;

        private VisualElement _top;
        private Label _levelLabel;
        private Label _levelName;
        private VisualElement _chips;
        private Label _goalLine;
        private StarMeter _meter;
        private readonly List<Goal> _goals = new List<Goal>();
        private readonly List<GoalChip> _chipViews = new List<GoalChip>();

        private VisualElement _bottom;
        private VisualElement _boosterBar;
        private readonly List<DsButton> _boosterButtons = new List<DsButton>();
        private readonly List<string> _boosterIds = new List<string>();
        private VisualElement _shotsBox;
        private Label _ballCount;
        private readonly List<VisualElement> _shotPips = new List<VisualElement>();
        private VisualElement _statusPill;
        private Label _status;
        private DsButton _fire;
        private DsButton _restart;
        private DsButton _info;
        private VisualElement _powerBox;
        private DsSlider _power;

        private VisualElement _cancelRing;
        private CoachMark _coach;

        private SubscriptionBag _subs;
        private float _pollTimer;
        private float _statusFlash;
        private string _statusShown;
        private float _coachTimer;
        private bool _coachCovered;
        private bool _aimLesson;
        private bool _cancelLesson;
        private bool _draggedOnce;
        private bool _wasDragging;
        private int _cancelSeen;
        private int _earlySeen;
        private SessionState _state;

        protected override void Build()
        {
            Layout.Shade(Root, true, 420f, 0.5f);
            Layout.Shade(Root, false, 380f, 0.45f);

            _cancelRing = Overlay("aim-cancel");
            Skin.Paint(_cancelRing, "fx_ring", Color.white);
            var x = new IconView("glyph_close");
            x.AddToClassList("aim-cancel__x");
            _cancelRing.Add(x);
            _cancelRing.style.display = DisplayStyle.None;
            _cancelRing.usageHints = UsageHints.DynamicTransform;

            // Top: pause, level plate, info; goals underneath.
            _top = UiKit.El("hud__top", Safe);
            var bar = UiKit.El("hud__bar", _top);
            UiKit.Round(IconKind.Pause, OpenPause, Tone.Purple, bar);
            var plate = UiKit.El("hud__plate", bar);
            plate.Add(new SkinLayer("plate_night_pill"));
            _levelLabel = UiKit.Text("Level 1", "hud__level t-display", plate);
            _levelName = UiKit.Text("", "hud__name", plate);
            _info = UiKit.Round(IconKind.Info, OpenInfo, Tone.Blue, bar);
            _chips = UiKit.El("hud__chips", _top);
            _goalLine = UiKit.Text("", "goal__line t-hud", _top);
            _meter = new StarMeter();
            _top.Add(_meter);
            _meter.style.display = DisplayStyle.None;

            // Coach marks sit under the goals, in the band the aim camera keeps clear above the targets and the arc.
            _coach = new CoachMark();
            _coach.AddToClassList("hud__coach");
            _top.Add(_coach);

            // Bottom: boosters left, shots and status centre, restart / fire right.
            _bottom = UiKit.El("hud__bottom", Safe);
            _boosterBar = UiKit.El("hud__boosters", _bottom);
            for (int i = 0; i < BoosterIds.All.Length; i++)
            {
                string id = BoosterIds.All[i];
                var slot = UiKit.El("hud__booster", _boosterBar);
                var b = new DsButton(null, () => OnBooster(id), Tone.Ivory, BtnSize.L, BoosterIcon(id), true);
                b.TapSound = null;
                slot.Add(b);
                UiKit.Text(BoosterCaption(id), "hud__caption t-hud", slot);
                _boosterButtons.Add(b);
                _boosterIds.Add(id);
            }

            var centre = UiKit.El("hud__centre", _bottom);
            _statusPill = UiKit.El("hud__status", centre);
            _statusPill.Add(new SkinLayer("plate_night_pill"));
            _status = UiKit.Text("", "hud__status-text", _statusPill);
            _statusPill.style.opacity = 0f;
            _shotsBox = UiKit.El("hud__shots", centre);
            _ballCount = UiKit.Text("", "goal__count t-num", _shotsBox);

            var right = UiKit.El("hud__right", _bottom);
            _powerBox = UiKit.El("hud__power", right);
            UiKit.Text("POWER", "hud__caption t-hud", _powerBox);
            _power = new DsSlider(0.55f, 1f, true);
            _power.AddToClassList("hud__power-slider");
            _power.Changed += v => App.Session?.Aim.SetPower(v);
            _powerBox.Add(_power);
            _fire = UiKit.Btn("FIRE", () => App.Fire(), Tone.Red, right, BtnSize.L, IconKind.Eye);
            _fire.AddToClassList("hud__fire");
            _fire.TapSound = null;
            _restart = UiKit.Round(IconKind.Restart, () => App.RetryLevel(), Tone.Blue, right);
            _restart.AddToClassList("hud__restart");
        }

        private static string BoosterIcon(string id)
        {
            return id == BoosterIds.SecondShot ? "icon_two_balls" : "icon_heavy_ball";
        }

        private static string BoosterCaption(string id)
        {
            return id == BoosterIds.SecondShot ? "+1 Shot" : "Heavy";
        }

        private void OpenPause()
        {
            App.SetPaused(true);
            Router.Show<PauseModal>();
        }

        private void OpenInfo()
        {
            App.SetPaused(true);
            Router.Show<LevelInfoModal>();
        }

        private void OnBooster(string id)
        {
            if (App.ToggleBooster(id))
            {
                UiKit.Feedback(App.IsBoosterArmed(id) ? "unlock" : "back");
            }
            else if (App.Meta.Inventory.Count(id) <= 0)
            {
                UiKit.Feedback("tap");
                Router.Get<ShopScreen>().ReturnToGame = true;
                App.SetPaused(true);
                Router.Show<ShopScreen>();
                return;
            }
            else
            {
                UiKit.Feedback("back");
            }

            RefreshBoosters();
        }

        protected override void OnShow()
        {
            _subs = new SubscriptionBag();
            _subs.Add(App.Bus.Subscribe<TargetProgressEvent>(e => RefreshGoals(true)));
            _subs.Add(App.Bus.Subscribe<ProtectedHitEvent>(e => RefreshGoals(true)));
            _subs.Add(App.Bus.Subscribe<InventoryChanged>(e => RefreshBoosters()));
            _subs.Add(App.Bus.Subscribe<SessionStateChanged>(e => OnState(e.Current)));
            _subs.Add(App.Bus.Subscribe<ShotFiredEvent>(e => RefreshShots()));
            if (App.Session != null) App.Session.TargetRejected += OnRejected;
            Refresh();
            if (App.Play.AwaitingStart) Router.Show<LevelStartModal>();
        }

        protected override void Enter()
        {
            Motion.FadeIn(Root, 0.2f);
            Motion.SlideIn(_top, new Vector2(0f, -160f), 0.36f, 0.05f);
            Motion.SlideIn(_bottom, new Vector2(0f, 200f), 0.36f, 0.1f);
        }

        protected override void OnHide()
        {
            if (App.Session != null) App.Session.TargetRejected -= OnRejected;
            _subs?.Dispose();
            _coach.Hide();
            _cancelRing.style.display = DisplayStyle.None;
            Motion.Kill(_fire);
        }

        /// <summary>Called by the app after a (re)start.</summary>
        public void Refresh()
        {
            PlayContext play = App.Play;
            LevelDefinition level = play.Level;
            _levelLabel.text = level != null && level.campaignNumber > 0 && (play.Mode == PlayModes.Campaign || play.Mode == PlayModes.Custom)
                ? "Level " + level.campaignNumber + "  /  " + level.DifficultyName : play.Title;
            _levelName.text = play.Mode == PlayModes.Daily ? ChallengeText.Describe(play.Modifier) : level != null ? level.name : "";
            UiKit.SetVisible(_levelName, _levelName.text.Length > 0);

            for (int i = 0; i < _chipViews.Count; i++) _chipViews[i].ResetState();
            RefreshGoals(false);
            _meter.style.display = DisplayStyle.None;
            if (level != null)
            {
                ObjectiveDefinition o = level.objectives;
                bool chain = GoalBook.CountChainLinks(level) > 0;
                _meter.Setup(o.twoStarDestruction, GoalBook.ThreeStarDestruction(o), !chain);
            }

            bool allowPower = level != null && level.cannon.allowPower;
            UiKit.SetVisible(_powerBox, allowPower);
            if (allowPower)
            {
                _power.SetRange(level.cannon.minPower, 1f);
                _power.Value = App.Session != null ? App.Session.Aim.Power : 1f;
            }

            UiKit.SetVisible(_restart, play.Mode != PlayModes.Endless);
            RefreshBoosters();
            RefreshShots();
            OnState(App.Session != null ? App.Session.State : SessionState.Idle);
            SetupLessons(play, level);
        }

        private void SetupLessons(PlayContext play, LevelDefinition level)
        {
            TutorialState tutorial = App.Meta.Data.tutorial;
            bool release = !App.Meta.Data.settings.fireWithButton;
            _draggedOnce = false;
            _wasDragging = false;
            if (App.Session != null)
            {
                _cancelSeen = App.Session.Input.CancelCount;
                _earlySeen = App.Session.Input.EarlyReleaseCount;
            }

            // Release-to-fire is taught until the first shot fired that way, also to players who knew the FIRE button.
            _aimLesson = !tutorial.aimShown || (release && !tutorial.releaseShown);
            _cancelLesson = release && tutorial.releaseShown && !tutorial.cancelShown;
            _coach.Hide();
            _coachTimer = 0f;
            if (play.AwaitingStart) return;
            if (_aimLesson)
            {
                ShowCoach(AimLessonText(), 1, 0f);
                return;
            }

            if (!tutorial.fireShown && !release)
            {
                ShowCoach("Happy with the aim? Tap FIRE!", 0, 0f);
                return;
            }

            if (level != null && !tutorial.protectShown && level.CountRole(ObjectRoles.Protected) > 0)
            {
                tutorial.protectShown = true;
                App.Meta.SaveSystem.MarkDirty();
                ShowCoach("Keep the blue vases safe!", 0, 4.5f);
                return;
            }

            if (level != null && !string.IsNullOrEmpty(level.hint) && play.Attempt <= 1) ShowCoach(level.hint, 0, 4f);
        }

        private string AimLessonText()
        {
            return App.Meta.Data.settings.fireWithButton ? "Tap a block, then FIRE" : "Tap a block to shoot";
        }

        private void ShowCoach(string text, int gesture, float seconds)
        {
            _coach.Show(text, gesture);
            _coachTimer = seconds;
        }

        private void RefreshGoals(bool animate)
        {
            LevelSession session = App.Session;
            float destruction = session?.Context != null && NeedsDestruction() ? session.Context.ComputeDestruction() : 0f;
            GoalBook.Build(_goals, App.Play.Level, session?.Context, App.Play, destruction);
            while (_chipViews.Count < _goals.Count)
            {
                var chip = new GoalChip();
                _chips.Add(chip);
                _chipViews.Add(chip);
            }

            for (int i = 0; i < _chipViews.Count; i++)
            {
                bool used = i < _goals.Count;
                UiKit.SetVisible(_chipViews[i], used);
                if (used) _chipViews[i].Set(_goals[i], animate);
            }

            if (!animate) _goalLine.text = GoalBook.Sentence(_goals);
        }

        private bool NeedsDestruction()
        {
            LevelDefinition level = App.Play.Level;
            return level != null && level.objectives.minDestruction > 0.001f;
        }

        private void RefreshBoosters()
        {
            LevelSession session = App.Session;
            bool canChange = App.Play.AwaitingStart || (session != null && session.State == SessionState.Aiming && session.ShotsUsed == 0);
            for (int i = 0; i < _boosterButtons.Count; i++)
            {
                string id = _boosterIds[i];
                DsButton b = _boosterButtons[i];
                int count = App.Meta.Inventory.Count(id);
                bool armed = App.IsBoosterArmed(id);
                b.Tone = armed ? Tone.Gold : Tone.Ivory;
                b.Interactable = canChange || armed;
                if (armed) b.SetBadge("", true);
                else b.SetBadge(count > 0 ? count.ToString() : "+");
            }

            UiKit.SetVisible(_boosterBar, App.Play.Mode != PlayModes.Daily);
        }

        private void OnRejected(string message) => FlashStatus(message, Palette.Hex("#FFE27A"), 1.2f);

        private void RefreshShots()
        {
            LevelSession session = App.Session;
            int total = session != null ? session.ShotsAvailable : 1;
            int used = session != null ? session.ShotsUsed : 0;
            _ballCount.text = (total - used) + " ";
            while (_shotPips.Count < Mathf.Min(5, total))
            {
                var pip = new IconView("icon_heavy_ball");
                pip.AddToClassList("hud__pip");
                _shotsBox.Add(pip);
                _shotPips.Add(pip);
            }

            for (int i = 0; i < _shotPips.Count; i++)
            {
                UiKit.SetVisible(_shotPips[i], i < (total > 5 ? 1 : total));
                _shotPips[i].style.opacity = i < total - used ? 1f : 0.28f;
            }

            UiKit.SetVisible(_shotsBox, true);
        }

        private void OnState(SessionState state)
        {
            SessionState previous = _state;
            _state = state;
            bool aiming = state == SessionState.Aiming;
            bool buttonMode = App.Meta.Data.settings.fireWithButton;
            UiKit.SetVisible(_fire, buttonMode && (aiming || state == SessionState.Intro));
            _fire.Interactable = aiming;
            if (aiming && buttonMode && !Motion.Reduced)
            {
                Motion.Kill(_fire);
                Motion.Breathe(_fire, 0.03f, 1.4f);
            }

            bool reacting = state == SessionState.Flight || state == SessionState.Reaction;
            if (reacting && previous != SessionState.Flight && previous != SessionState.Reaction)
            {
                _meter.style.display = DisplayStyle.Flex;
                Motion.Pop(_meter, 0.7f, 0.3f);
                _coach.Hide();
                TutorialState tutorial = App.Meta.Data.tutorial;
                bool release = !App.Meta.Data.settings.fireWithButton;
                if (!tutorial.fireShown || !tutorial.aimShown || (release && !tutorial.releaseShown))
                {
                    tutorial.fireShown = true;
                    tutorial.aimShown = true;
                    if (release) tutorial.releaseShown = true;
                    App.Meta.SaveSystem.MarkDirty();
                }

                _aimLesson = false;
            }
            else if (!reacting && state != SessionState.Victory && state != SessionState.Failure)
            {
                _meter.style.display = DisplayStyle.None;
            }

            _cancelRing.style.display = DisplayStyle.None;
            SetStatus(null, Color.white);
            RefreshShots();
            RefreshBoosters();
            RefreshGoals(true);
        }

        public override void Tick(float deltaTime)
        {
            // Coach marks step aside while a card covers the HUD; the cards explain the same things.
            bool covered = Router.TopModal != null;
            if (covered != _coachCovered)
            {
                _coachCovered = covered;
                _coach.style.visibility = covered ? Visibility.Hidden : Visibility.Visible;
            }

            LevelSession session = App.Session;
            if (session == null) return;
            if (_coachTimer > 0f)
            {
                _coachTimer -= deltaTime;
                if (_coachTimer <= 0f) _coach.Hide();
            }

            if (_state == SessionState.Flight || _state == SessionState.Reaction)
            {
                _pollTimer -= deltaTime;
                if (_pollTimer <= 0f && session.Context != null)
                {
                    _pollTimer = PollSeconds;
                    float destruction = session.Context.ComputeDestruction();
                    _meter.SetValue(destruction);
                    RefreshGoals(true);
                }
            }

            if (_state == SessionState.Aiming) TickAiming(session, deltaTime);
        }

        private void TickAiming(LevelSession session, float deltaTime)
        {
            AimInput input = session.Input;
            bool release = input.FireWith == FireControl.Release;
            if (input.IsDragging)
            {
                _draggedOnce = true;
                // The status pill takes over while dragging; the lesson would only cover the view.
                if (_aimLesson && _coach.Showing) _coach.Hide();
            }
            else if (_wasDragging && _aimLesson && _draggedOnce)
            {
                if (release)
                {
                    // The drag ended without a shot (cancelled, too short or still moving): show the lesson again.
                    ShowCoach(AimLessonText(), 1, 0f);
                }
                else
                {
                    _aimLesson = false;
                    App.Meta.Data.tutorial.aimShown = true;
                    App.Meta.SaveSystem.MarkDirty();
                    if (!App.Meta.Data.tutorial.fireShown) ShowCoach("Happy with the aim? Tap FIRE!", 0, 0f);
                }
            }

            _wasDragging = input.IsDragging;

            // Cancel circle where the drag began.
            bool ring = release && input.IsDragging && input.LeftStart;
            if (ring)
            {
                IPanel panel = Root.panel;
                if (panel != null)
                {
                    float scale = panel.visualTree.layout.height / Mathf.Max(1f, Screen.height);
                    Vector2 at = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(input.DragStart.x, Screen.height - input.DragStart.y));
                    float size = AimInput.CancelRadiusPixels * scale * 2f;
                    bool inside = input.InCancelZone;
                    float shown = inside ? size * 1.25f : size;
                    _cancelRing.style.width = shown;
                    _cancelRing.style.height = shown;
                    _cancelRing.style.translate = new Translate(at.x - shown * 0.5f, at.y - shown * 0.5f);
                    _cancelRing.style.unityBackgroundImageTintColor = inside ? Palette.Danger : new Color(1f, 1f, 1f, 0.85f);
                    if (_cancelRing.style.display != DisplayStyle.Flex)
                    {
                        _cancelRing.style.display = DisplayStyle.Flex;
                        if (_cancelLesson)
                        {
                            _cancelLesson = false;
                            App.Meta.Data.tutorial.cancelShown = true;
                            App.Meta.SaveSystem.MarkDirty();
                            ShowCoach("Changed your mind? Drag back into the circle and let go to cancel", 0, 3.5f);
                        }
                    }
                }
            }
            else if (_cancelRing.style.display == DisplayStyle.Flex)
            {
                _cancelRing.style.display = DisplayStyle.None;
            }

            // What lifting the finger will do.
            if (input.CancelCount != _cancelSeen)
            {
                _cancelSeen = input.CancelCount;
                _earlySeen = input.EarlyReleaseCount;
                FlashStatus("Shot cancelled", Color.white, 1.1f);
                UiKit.Feedback("back");
            }
            else if (input.EarlyReleaseCount != _earlySeen)
            {
                _earlySeen = input.EarlyReleaseCount;
                FlashStatus("Hold still a moment, then let go", Palette.Hex("#FFE27A"), 1.8f);
            }

            if (_statusFlash > 0f)
            {
                _statusFlash -= deltaTime;
                if (_statusFlash <= 0f) SetStatus(null, Color.white);
                return;
            }

            if (!release || !input.IsDragging || !input.LeftStart) SetStatus(null, Color.white);
            else if (input.InCancelZone) SetStatus("Let go to cancel", Palette.Hex("#FF8A80"));
            else if (input.ReadyToFire) SetStatus("Let go to fire!", Palette.Hex("#9CFF7A"));
            else SetStatus("Aiming...", new Color(1f, 1f, 1f, 0.85f));
        }

        private void FlashStatus(string text, Color color, float seconds)
        {
            _statusFlash = seconds;
            SetStatus(text, color);
        }

        private void SetStatus(string text, Color color)
        {
            if (text == _statusShown) return;
            _statusShown = text;
            if (text == null)
            {
                Motion.Kill(_statusPill);
                Motion.Play(_statusPill, Motion.CurrentOpacity(_statusPill), 0f, 0.12f, Ease.OutQuad, Motion.SetOpacity);
                return;
            }

            _status.text = text;
            _status.style.color = color;
            Motion.Kill(_statusPill);
            Motion.Play(_statusPill, Motion.CurrentOpacity(_statusPill), 1f, 0.1f, Ease.OutQuad, Motion.SetOpacity);
            Motion.Play(_statusPill, 0.85f, 1f, 0.2f, Ease.OutBack, Motion.SetScale);
        }

        public override bool OnBack()
        {
            OpenPause();
            return true;
        }
    }

    /// <summary>Goal rows (icon, sentence, count) for the level-start, info and pause cards.</summary>
    public sealed class GoalList : VisualElement
    {
        private readonly List<Goal> _goals = new List<Goal>();

        public GoalList()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("goal-list");
        }

        public void Show(IAppFlow app, bool live)
        {
            Clear();
            LevelSession session = app.Session;
            SimulationContext context = live ? session?.Context : null;
            float destruction = context != null ? context.ComputeDestruction() : 0f;
            GoalBook.Build(_goals, app.Play.Level, context, app.Play, destruction);
            if (_goals.Count == 0)
            {
                UiKit.Text("Cause as much chaos as you can!", "t-body t-center", this);
                return;
            }

            for (int i = 0; i < _goals.Count; i++)
            {
                Goal g = _goals[i];
                var row = UiKit.El("goal-row" + (i == _goals.Count - 1 ? " goal-row--last" : ""), this);
                UiKit.Icon(g.Icon, 88f, row);
                UiKit.Text(g.Text, "goal-row__text t-body t-strong", row);
                if (live) UiKit.Text(g.Count, "goal-row__count", row);
            }
        }
    }

    /// <summary>
    /// Shown before the first attempt of a campaign level while the level waits behind it: what to do, the
    /// boosters to take, and PLAY.
    /// </summary>
    public sealed class LevelStartModal : UiScreen
    {
        private Ribbon _ribbon;
        private Label _name;
        private GoalList _goals;
        private VisualElement _boosterBox;
        private readonly List<DsButton> _boosters = new List<DsButton>();
        private DsButton _play;

        public LevelStartModal()
        {
            IsModal = true;
        }

        protected override void Build()
        {
            var modal = UiKit.El("ds-modal", Safe);
            _ribbon = new Ribbon("Level 1", Tone.Gold);
            Slab panel = Layout.ModalPanel(modal, _ribbon, Close);
            _name = UiKit.Text("", "modal__subtitle t-heading t-center", panel);
            Layout.Section(panel, "Goals");
            Slab well = Layout.Well(panel);
            _goals = new GoalList();
            well.Add(_goals);
            _boosterBox = UiKit.El("start__boosters", panel);
            Layout.Section(_boosterBox, "Boosters");
            var row = UiKit.El("start__booster-row", _boosterBox);
            for (int i = 0; i < BoosterIds.All.Length; i++)
            {
                string id = BoosterIds.All[i];
                var slot = UiKit.El("start__booster", row);
                var b = new DsButton(null, () => Toggle(id), Tone.Ivory, BtnSize.XL, id == BoosterIds.SecondShot ? "icon_two_balls" : "icon_heavy_ball", true);
                b.TapSound = null;
                slot.Add(b);
                BoosterDef def = BoosterCatalog.Get(id);
                UiKit.Text(def != null ? def.Name : id, "start__booster-name t-strong", slot);
                _boosters.Add(b);
            }

            _play = UiKit.Btn("PLAY", Play, Tone.Green, panel, BtnSize.XL);
            _play.AddToClassList("start__play");
            Body = modal;
        }

        private void Toggle(string id)
        {
            if (App.ToggleBooster(id))
            {
                UiKit.Feedback(App.IsBoosterArmed(id) ? "unlock" : "back");
            }
            else if (App.Meta.Inventory.Count(id) <= 0)
            {
                UiKit.Feedback("tap");
                Router.Get<ShopScreen>().ReturnToGame = true;
                Router.Show<ShopScreen>();
                return;
            }

            RefreshBoosters();
        }

        protected override void OnShow()
        {
            PlayContext play = App.Play;
            _ribbon.Text = play.Title;
            _name.text = play.Level != null ? play.Level.name : "";
            _goals.Show(App, false);
            UiKit.SetVisible(_boosterBox, play.Mode != PlayModes.Daily);
            RefreshBoosters();
        }

        protected override void Enter()
        {
            base.Enter();
            Motion.Kill(_play);
            _play.schedule.Execute(() =>
            {
                if (IsVisible) Motion.Breathe(_play, 0.03f, 1.5f);
            }).StartingIn(450);
        }

        protected override void OnHide()
        {
            Motion.Kill(_play);
        }

        private void RefreshBoosters()
        {
            for (int i = 0; i < _boosters.Count; i++)
            {
                string id = BoosterIds.All[i];
                int count = App.Meta.Inventory.Count(id);
                bool armed = App.IsBoosterArmed(id);
                _boosters[i].Tone = armed ? Tone.Gold : Tone.Ivory;
                if (armed) _boosters[i].SetBadge("", true);
                else _boosters[i].SetBadge(count > 0 ? count.ToString() : "+");
            }
        }

        private void Play()
        {
            // The app closes this card and refreshes the HUD.
            App.ConfirmLevelStart();
        }

        private void Close()
        {
            Router.Close(this);
            Router.Wipe(App.ExitToHome);
        }

        public override bool OnBack()
        {
            Close();
            return true;
        }
    }

    /// <summary>"?" card: goals with live counts, the machines in this level, the level's tip and the controls.</summary>
    public sealed class LevelInfoModal : UiScreen
    {
        private Label _subtitle;
        private GoalList _goals;
        private VisualElement _mechanics;
        private VisualElement _mechanicsBox;
        private VisualElement _tipBox;
        private Label _tip;
        private Label _controls;

        public LevelInfoModal()
        {
            IsModal = true;
        }

        protected override void Build()
        {
            var modal = UiKit.El("ds-modal", Safe);
            Slab panel = Layout.ModalPanel(modal, new Ribbon("How to Win", Tone.Blue));
            _subtitle = UiKit.Text("", "modal__subtitle t-heading t-center", panel);
            Slab well = Layout.Well(panel);
            _goals = new GoalList();
            well.Add(_goals);
            _mechanicsBox = UiKit.El("info__mechanics-box", panel);
            Layout.Section(_mechanicsBox, "In this level");
            _mechanics = UiKit.El("info__mechanics", _mechanicsBox);
            _tipBox = UiKit.El("info__tip", panel);
            UiKit.Icon("icon_hint", 80f, _tipBox);
            _tip = UiKit.Text("", "t-body info__tip-text", _tipBox);
            var controls = UiKit.El("info__controls", panel);
            UiKit.Icon("glyph_hand", 64f, controls, Palette.Ink);
            _controls = UiKit.Text("", "t-caption info__controls-text", controls);
            var buttons = UiKit.El("ds-modal__buttons", panel);
            UiKit.Btn("Got it", Close, Tone.Green, buttons, BtnSize.L, IconKind.Check);
            Body = modal;
        }

        protected override void OnShow()
        {
            PlayContext play = App.Play;
            LevelDefinition level = play.Level;
            _subtitle.text = play.Title + (level != null && play.Mode == PlayModes.Campaign ? "  •  " + level.name : "");
            _goals.Show(App, App.Session != null && App.Session.State != SessionState.Intro);
            _mechanics.Clear();
            int shown = 0;
            if (level != null)
            {
                var seen = new HashSet<string>();
                for (int i = 0; i < level.objects.Count && shown < 6; i++)
                {
                    LevelObjectDefinition o = level.objects[i];
                    string key = MechanicKey(o);
                    if (key == null || !seen.Add(key)) continue;
                    AddMechanic(key);
                    shown++;
                }
            }

            UiKit.SetVisible(_mechanicsBox, shown > 0);
            bool tip = level != null && !string.IsNullOrEmpty(level.hint);
            UiKit.SetVisible(_tipBox, tip);
            if (tip) _tip.text = level.hint;
            _controls.text = App.Meta.Data.settings.fireWithButton
                ? "Tap a block, then tap FIRE."
                : "Tap a block to shoot. For a precise shot, drag to aim, hold still and release. A blocked tap costs no ball.";
            if (!App.Meta.Data.tutorial.infoShown)
            {
                App.Meta.Data.tutorial.infoShown = true;
                App.Meta.SaveSystem.MarkDirty();
            }
        }

        private static string MechanicKey(LevelObjectDefinition o)
        {
            switch (o.type)
            {
                case LevelObjectTypes.Domino: return "domino";
                case LevelObjectTypes.Ramp: return "ramp";
                case LevelObjectTypes.Pendulum: return "pendulum";
                case LevelObjectTypes.Seesaw: return "seesaw";
                case LevelObjectTypes.Gear: return "gear";
                case LevelObjectTypes.Spring: return "spring";
                case LevelObjectTypes.Conveyor: return "conveyor";
                case LevelObjectTypes.Mover: return "mover";
                case LevelObjectTypes.Plate: return "plate";
                case LevelObjectTypes.Magnet: return "magnet";
                case LevelObjectTypes.PopCrate: return "popcrate";
                case LevelObjectTypes.GravityZone: return "gravity";
                case LevelObjectTypes.Rope: return "rope";
                case LevelObjectTypes.Weight: return "weight";
                case LevelObjectTypes.Bridge: return "bridge";
            }

            return o.material == MaterialIds.Glass ? "glass" : null;
        }

        private void AddMechanic(string key)
        {
            string title;
            string text;
            switch (key)
            {
                case "domino": title = "Dominoes"; text = "Topple into each other in a chain."; break;
                case "ramp": title = "Ramps"; text = "Send rolling things up or sideways."; break;
                case "pendulum": title = "Pendulums"; text = "Swing hard once they are set loose."; break;
                case "seesaw": title = "Seesaws"; text = "Tip over when one end is hit or loaded."; break;
                case "gear": title = "Gears"; text = "Turn together when one is driven."; break;
                case "spring": title = "Spring pads"; text = "Launch whatever lands on them."; break;
                case "conveyor": title = "Conveyors"; text = "Carry things along once running."; break;
                case "mover": title = "Movers"; text = "Platforms and rams that slide between two points."; break;
                case "plate": title = "Pressure plates"; text = "Set off linked machines when something heavy lands."; break;
                case "magnet": title = "Magnets"; text = "Pull metal, including an iron cannonball."; break;
                case "popcrate": title = "Pop crates"; text = "Burst when struck and push everything nearby."; break;
                case "gravity": title = "Gravity zones"; text = "Change which way things fall inside them."; break;
                case "rope": title = "Ropes"; text = "Snap when the cannonball cuts through them."; break;
                case "weight": title = "Weights"; text = "Heavy blocks that hit hard when they drop."; break;
                case "bridge": title = "Bridges"; text = "Planks that break apart under a hard blow."; break;
                default: title = "Glass"; text = "Shatters at the lightest touch."; break;
            }

            var row = UiKit.El("mechanic", _mechanics);
            var badge = UiKit.El("mechanic__badge", row);
            badge.Add(new SkinLayer("panel_night"));
            UiKit.Icon("glyph_mech_" + key, 70f, badge);
            var texts = UiKit.El("mechanic__texts", row);
            UiKit.Text(title, "mechanic__title t-strong", texts);
            UiKit.Text(text, "t-caption", texts);
        }

        private void Close()
        {
            Router.Close(this);
            App.SetPaused(false);
        }

        protected override void OnScrimTap()
        {
            Close();
        }

        public override bool OnBack()
        {
            Close();
            return true;
        }
    }
}
