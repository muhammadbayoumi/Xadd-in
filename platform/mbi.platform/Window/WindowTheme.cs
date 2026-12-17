using System;
using System.Drawing;
using Oxygen.Tokens;

namespace mbi.platform.window
{
    /// <summary>
    /// The colours the window's frame, top row (A) and status line (E) are drawn in: one Oxygen pack's roles
    /// (oxygen.json, v0.1.0, #626), each translucent role laid over what is under it, because GDI+ fills opaque. The
    /// window's pack is Clay (Oxygen rule <c>app-window-follows-claude</c>, decision 0029). A Windows contrast theme
    /// takes Windows' own colours instead (<see cref="Contrast"/>), as the profile keeps contrast themes native (section 3).
    /// Which role each part takes is listed on W-S6 part 1's reference sheet (#306).
    /// </summary>
    public sealed class WindowTheme
    {
        private WindowTheme(string name, bool isDark, bool isContrast, Color background, Color foreground,
            Color mutedForeground, Color inactiveForeground, Color border, Color edge, Color hover, Color pressed,
            Color popover, Color popoverHover, Color closeHover, Color closeHoverForeground, Color warning,
            Color destructive, Color info, Color focus, Color toggleEdge, Color mainFill, Color mainForeground, Color mainBorder, Color mainHover)
        {
            Name = name;
            IsDark = isDark;
            IsContrast = isContrast;
            Background = background;
            Foreground = foreground;
            MutedForeground = mutedForeground;
            InactiveForeground = inactiveForeground;
            Border = border;
            Edge = edge;
            Hover = hover;
            Pressed = pressed;
            Popover = popover;
            PopoverHover = popoverHover;
            CloseHover = closeHover;
            CloseHoverForeground = closeHoverForeground;
            Warning = warning;
            Destructive = destructive;
            Info = info;
            Focus = focus;
            ToggleEdge = toggleEdge;
            MainFill = mainFill;
            MainForeground = mainForeground;
            MainBorder = mainBorder;
            MainHover = mainHover;
        }

        /// <summary>Makes the window's colours from one of Oxygen's packs.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="pack"/> is null.</exception>
        public static WindowTheme From(Pack pack)
        {
            if (pack == null) throw new ArgumentNullException(nameof(pack));
            var t = new WinFormsColors(pack.Colors);
            Color bg = t.Background;
            Color popover = Over(bg, t.Popover);
            bool dark = pack.Appearance == "dark";
            // A2.2 is Supabase's primary Button (Button.tsx@86c813ec:30-37): bg-brand-400, dark:bg-brand-500,
            // border-brand-500/75, dark:border-brand/30. Its words take brand-fill-foreground, not Supabase's
            // text-foreground (2.96:1 on Clay's brand-500): the owner's answer to question 15 (#306 -7796198447).
            Color mainFill = dark ? t.Brand500 : t.Brand400;
            Color mainBorder = dark ? Over(mainFill, Color.FromArgb(77, t.BrandDefault)) : Over(mainFill, Color.FromArgb(191, t.Brand500));
            // Under the pointer: Claude publishes no hover for its brand button, so Clay takes Fluent's accent button, the
            // owner's source rule (#306 -7800605080): AccentFillColorSecondary, the fill at Opacity 0.9
            // (microsoft-ui-xaml@32788e80db68 Button_themeresources.xaml:5-11, Common_themeresources_any.xaml:128-130,338-340).
            // Question 16 settled by source (#306 -7800817477).
            Color mainHover = Over(bg, Color.FromArgb(230, mainFill));
            return new WindowTheme(
                pack.Id,
                dark,
                false,
                bg,
                t.Foreground,
                t.MutedForeground,
                t.TertiaryForeground,
                Over(bg, t.Border),
                // The window's edge (DWMWA_BORDER_COLOR): the pack's border over its background (owner, #306 -7769626550).
                Over(bg, t.Border),
                Over(bg, t.Accent),
                // Pressed and on take accent too, as Supabase's toggle (toggle.tsx@86c813ec:10), the owner's answer to
                // question 13 (#306 -7796198447); an on toggle keeps its 1-px edge.
                Over(bg, t.Accent),
                popover,
                Over(popover, t.Accent),
                t.Destructive,
                t.DestructiveForeground,
                t.Warning,
                t.Destructive,
                t.Info,
                Over(bg, t.Ring),
                t.BorderControlHover,
                mainFill,
                t.BrandFillForeground,
                mainBorder,
                mainHover);
        }

        /// <summary>
        /// Windows' own colours, for a contrast theme: the window draws nothing of the pack's while one is on.
        /// </summary>
        public static WindowTheme Contrast()
        {
            return new WindowTheme(
                "contrast", false, true,
                SystemColors.Window,
                SystemColors.WindowText,
                SystemColors.WindowText,
                SystemColors.GrayText,
                SystemColors.WindowText,
                SystemColors.WindowFrame,
                SystemColors.Highlight,
                SystemColors.Highlight,
                SystemColors.Menu,
                SystemColors.Highlight,
                SystemColors.Highlight,
                SystemColors.HighlightText,
                SystemColors.WindowText,
                SystemColors.WindowText,
                SystemColors.WindowText,
                SystemColors.WindowText,
                SystemColors.Highlight,
                SystemColors.Control,
                SystemColors.ControlText,
                SystemColors.WindowText,
                SystemColors.Highlight);
        }

        /// <summary>
        /// A2.2 pressed: Fluent's AccentFillColorTertiary, the fill at Opacity 0.8 (light, 7.45:1). In dark that leaves the
        /// words at 4.40:1, so dark keeps the hover's 0.9 (5.11:1), the session's own until the owner answers at stage 6.
        /// </summary>
        public Color MainPressed => IsContrast ? MainHover : Over(Background, Color.FromArgb(IsDark ? 230 : 204, MainFill));

        /// <summary>
        /// The icons in A at rest: Supabase's text-foreground-lighter (CollapseButton.tsx@86c813ec:37-48), which its
        /// compat.css@86c813ec:17 maps to tertiary-foreground. In a contrast theme, WindowText.
        /// </summary>
        public Color IconForeground => IsContrast ? Foreground : InactiveForeground;

        /// <summary>
        /// The icons in A under the pointer or pressed: Supabase's hover:text-foreground-light, which compat.css@86c813ec:16
        /// maps to muted-foreground. A toggle that is on takes foreground (toggle.tsx@86c813ec:10, data-[state=on]:text-foreground).
        /// </summary>
        public Color IconHover => IsContrast ? SystemColors.HighlightText : MutedForeground;

        /// <summary>
        /// An inactive icon in A: the rest colour at half opacity, as Supabase's Button and toggle draw a disabled one
        /// (disabled:opacity-50, Button.tsx@86c813ec:108, toggle.tsx@86c813ec:10). In a contrast theme, GrayText.
        /// </summary>
        public Color IconDisabled => IsContrast ? InactiveForeground : Over(Background, Color.FromArgb(128, InactiveForeground));

        /// <summary>The pack's id ("clay.dark"), or "contrast".</summary>
        public string Name { get; }

        /// <summary>Whether the pack is a dark one.</summary>
        public bool IsDark { get; }

        /// <summary>Whether these are Windows' contrast colours: hover and press then also swap the text to HighlightText.</summary>
        public bool IsContrast { get; }

        /// <summary><c>background</c>: the top row's and the status line's fill.</summary>
        public Color Background { get; }

        /// <summary><c>foreground</c>: the page title, the icons and a button's words.</summary>
        public Color Foreground { get; }

        /// <summary><c>foreground-muted</c>: the status line's words.</summary>
        public Color MutedForeground { get; }

        /// <summary><c>foreground-lighter</c> (tertiary-foreground): an inactive button, and the words while the window is not active.</summary>
        public Color InactiveForeground { get; }

        /// <summary><c>border</c> over the background: the line under the top row and over the status line.</summary>
        public Color Border { get; }

        /// <summary>The window's 1-pixel edge that Windows 11 draws (<c>DWMWA_BORDER_COLOR</c>).</summary>
        public Color Edge { get; }

        /// <summary><c>accent</c> over the background: a button under the pointer.</summary>
        public Color Hover { get; }

        /// <summary><c>accent</c> over the background: a button while it is pressed, or a toggle that is on (question 13).</summary>
        public Color Pressed { get; }

        /// <summary><c>popover</c>: the ⋯ More menu's fill.</summary>
        public Color Popover { get; }

        /// <summary><c>accent</c> over the popover: the menu item under the pointer.</summary>
        public Color PopoverHover { get; }

        /// <summary><c>destructive</c>: Close's fill under the pointer (titlebar-design: Close turns red).</summary>
        public Color CloseHover { get; }

        /// <summary><c>destructive-foreground</c>: Close's glyph under the pointer.</summary>
        public Color CloseHoverForeground { get; }

        /// <summary><c>warning</c>: a status item's sign in the warning tone.</summary>
        public Color Warning { get; }

        /// <summary><c>destructive</c>: a status item's sign in the error tone.</summary>
        public Color Destructive { get; }

        /// <summary><c>info</c>: a status item's sign in the info tone.</summary>
        public Color Info { get; }

        /// <summary><c>ring</c> over the background: the keyboard focus ring round a button.</summary>
        public Color Focus { get; }

        /// <summary><c>border-control-hover</c>: the edge of a toggle that is on, such as Activity while D5 is open.</summary>
        public Color ToggleEdge { get; }

        /// <summary><c>brand-500</c> (dark) or <c>brand-400</c> (light): A2.2's fill, Supabase's primary Button (question 15).</summary>
        public Color MainFill { get; }

        /// <summary><c>brand-fill-foreground</c>: A2.2's words on its brand fill.</summary>
        public Color MainForeground { get; }

        /// <summary><c>brand</c>/30 (dark) or <c>brand-500</c>/75 (light) over the fill: A2.2's 1-px edge.</summary>
        public Color MainBorder { get; }

        /// <summary>A2.2's fill at 90 % over the background (Fluent's AccentFillColorSecondary): A2.2 under the pointer.</summary>
        public Color MainHover { get; }

        /// <summary>The colour an item's words take for its tone; the words themselves say what the tone means (WCAG 1.4.1).</summary>
        internal Color ToneColour(mbi.window.core.StatusTone tone)
        {
            switch (tone)
            {
                case mbi.window.core.StatusTone.Warning: return Warning;
                case mbi.window.core.StatusTone.Error: return Destructive;
                case mbi.window.core.StatusTone.Info: return Info;
                default: return MutedForeground;
            }
        }

        /// <summary>Lays a colour that may be translucent over an opaque one, as the screen would show it.</summary>
        public static Color Over(Color under, Color over)
        {
            double a = over.A / 255.0;
            return Color.FromArgb(
                (int)Math.Round(under.R + (over.R - under.R) * a),
                (int)Math.Round(under.G + (over.G - under.G) * a),
                (int)Math.Round(under.B + (over.B - under.B) * a));
        }
    }
}
