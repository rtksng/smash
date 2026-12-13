using UnityEngine;

namespace DominoSmash.UI
{
    /// <summary>Design tokens from Docs/DesignSystem.md. Every colour in the UI comes from here or from the stylesheet.</summary>
    public static class Palette
    {
        public static readonly Color Ink = Hex("#2B1F4F");
        public static readonly Color InkMuted = new Color(0.169f, 0.122f, 0.310f, 0.65f);
        public static readonly Color Paper = Hex("#FFF9EC");
        public static readonly Color Night = Hex("#3A2C80");
        public static readonly Color NightDeep = Hex("#1D1547");
        public static readonly Color NightOutline = Hex("#160F38");
        public static readonly Color Scrim = new Color(0.071f, 0.047f, 0.165f, 0.62f);

        public static readonly Color Target = Hex("#FF3D8B");
        public static readonly Color Protected = Hex("#3D7BFF");
        public static readonly Color Chain = Hex("#FFB020");
        public static readonly Color Success = Hex("#3CC23F");
        public static readonly Color Danger = Hex("#F2473E");
        public static readonly Color Star = Hex("#FFC83D");
        public static readonly Color White = Color.white;

        // Legacy names kept for callers outside the UI assembly.
        public static readonly Color Gold = Star;
        public static readonly Color Cream = Paper;
        public static readonly Color Coral = Danger;
        public static readonly Color Teal = Success;

        public static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;
        }

        /// <summary>Signature colour of worlds 1..8 (backgrounds, cards, emblems).</summary>
        public static Color World(int number)
        {
            switch ((Mathf.Max(1, number) - 1) % 8)
            {
                case 0: return Hex("#F2814A");
                case 1: return Hex("#3FA7E8");
                case 2: return Hex("#4DB85A");
                case 3: return Hex("#E8663D");
                case 4: return Hex("#2D8FD1");
                case 5: return Hex("#E0A325");
                case 6: return Hex("#D9434B");
                default: return Hex("#D94C9C");
            }
        }

        /// <summary>Darker partner of <see cref="World"/> for gradients and outlines.</summary>
        public static Color WorldDeep(int number)
        {
            Color c = World(number);
            return new Color(c.r * 0.55f, c.g * 0.50f, c.b * 0.62f, 1f);
        }
    }

    /// <summary>Surface colours of the toy-plastic slabs (buttons, plates, tiles).</summary>
    public enum Tone
    {
        Green,
        Blue,
        Gold,
        Red,
        Purple,
        Ivory,
        Gray,
        Night
    }

    public static class Tones
    {
        public static string Key(Tone tone)
        {
            switch (tone)
            {
                case Tone.Green: return "green";
                case Tone.Blue: return "blue";
                case Tone.Gold: return "gold";
                case Tone.Red: return "red";
                case Tone.Purple: return "purple";
                case Tone.Ivory: return "ivory";
                case Tone.Gray: return "gray";
                default: return "night";
            }
        }

        /// <summary>Outline colour of the slab: also the outline of white text set on it.</summary>
        public static Color Outline(Tone tone)
        {
            switch (tone)
            {
                case Tone.Green: return Palette.Hex("#18561F");
                case Tone.Blue: return Palette.Hex("#123F78");
                case Tone.Gold: return Palette.Hex("#7E4306");
                case Tone.Red: return Palette.Hex("#6E161C");
                case Tone.Purple: return Palette.Hex("#371C7E");
                case Tone.Ivory: return Palette.Hex("#5E4D40");
                case Tone.Gray: return Palette.Hex("#55556B");
                default: return Palette.NightOutline;
            }
        }

        /// <summary>Text and glyph colour that reads on the slab face.</summary>
        public static Color Ink(Tone tone)
        {
            return tone == Tone.Ivory || tone == Tone.Gray ? Palette.Ink : Color.white;
        }
    }

    public enum IconKind
    {
        None,
        Star,
        Coin,
        Crystal,
        Vase,
        Pause,
        Play,
        Restart,
        Home,
        Gear,
        Lock,
        Bag,
        Trophy,
        Gift,
        Infinity,
        Ball,
        Eye,
        TwoBalls,
        Close,
        Check,
        Back,
        Map,
        Bolt,
        Calendar,
        Lightbulb,
        Shield,
        Info,
        Chain,
        Domino,
        Video,
        Sound,
        Music,
        Vibrate,
        Plus,
        Next
    }

    /// <summary>Which sprite shows an <see cref="IconKind"/>: full-colour icons for things, white glyphs for actions.</summary>
    public static class Icons
    {
        /// <summary>Full-colour icon sprite (items, rewards, objectives), or a white glyph when the kind has none.</summary>
        public static string Colored(IconKind kind)
        {
            switch (kind)
            {
                case IconKind.Star: return "icon_star";
                case IconKind.Coin: return "icon_coin";
                case IconKind.Crystal: return "icon_crystal";
                case IconKind.Vase: return "icon_vase";
                case IconKind.Lock: return "icon_lock";
                case IconKind.Trophy: return "icon_trophy";
                case IconKind.Gift: return "icon_gift";
                case IconKind.Ball: return "icon_heavy_ball";
                case IconKind.TwoBalls: return "icon_two_balls";
                case IconKind.Lightbulb: return "icon_hint";
                case IconKind.Chain: return "icon_chain";
                case IconKind.Domino: return "icon_domino";
                default: return Glyph(kind);
            }
        }

        /// <summary>White glyph sprite for buttons and toasts.</summary>
        public static string Glyph(IconKind kind)
        {
            switch (kind)
            {
                case IconKind.Pause: return "glyph_pause";
                case IconKind.Play: return "glyph_play";
                case IconKind.Restart: return "glyph_restart";
                case IconKind.Home: return "glyph_home";
                case IconKind.Gear: return "glyph_gear";
                case IconKind.Lock: return "glyph_lock";
                case IconKind.Bag: return "glyph_cart";
                case IconKind.Trophy: return "glyph_trophy";
                case IconKind.Gift: return "glyph_gift";
                case IconKind.Infinity: return "glyph_infinity";
                case IconKind.Close: return "glyph_close";
                case IconKind.Check: return "glyph_check";
                case IconKind.Back: return "glyph_back";
                case IconKind.Map: return "glyph_map";
                case IconKind.Calendar: return "glyph_calendar";
                case IconKind.Lightbulb: return "glyph_bulb";
                case IconKind.Shield: return "glyph_shield";
                case IconKind.Info: return "glyph_info";
                case IconKind.Video: return "glyph_video";
                case IconKind.Sound: return "glyph_sound_on";
                case IconKind.Music: return "glyph_music_on";
                case IconKind.Vibrate: return "glyph_vibrate";
                case IconKind.Plus: return "glyph_plus";
                case IconKind.Next: return "glyph_next";
                case IconKind.Star: return "glyph_star";
                case IconKind.Bolt: return "glyph_star";
                case IconKind.Eye: return "glyph_target";
                default: return null;
            }
        }
    }
}
