using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using mbi.platform.drawing;
using mbi.platform.window;
using mbi.window.core;
using Oxygen.Tokens;

namespace mbi.platform.designsystem
{
    /// <summary>
    /// The variables a page is given its colours as, so that it types no colour of its own (#1993): for each of Oxygen's
    /// packs (<see cref="Of(Pack)"/>), for a Windows contrast theme (<see cref="Contrast"/>) and for a printed sheet
    /// (<see cref="Print"/>). In each dictionary the key is the variable's name and the value is its colour as CSS text.
    /// A pack's role is <c>--color-</c> and the role's name, so <c>MutedForeground</c> is <c>--color-muted-foreground</c>; a
    /// drawing's role is <c>--</c> and its name, so <c>drawing.bar.1</c> is <c>--drawing-bar-1</c>.
    /// <see cref="DrawingPalette.Ring"/>, the keyboard's focus ring, is <c>--drawing-focus</c>. The role
    /// <c>drawing.ring</c> is a steel ring of the cage, and it is the one that gives <c>--drawing-ring</c>.
    /// The names that begin with <c>--window-</c> are the few colours of the web window's frame that no pack has: the
    /// sidebar's shade, the shadows, the dark layer behind a card, the tooltip, and the words of a row that destroys while
    /// the pointer is on it. They follow the drawn frame (#1969) and the Settings study (#961). Once Oxygen has a role for one, the role takes
    /// its place.
    /// </summary>
    public static class PackVariables
    {
        /// <summary>
        /// The variables of <paramref name="pack"/>: one for each public role of <see cref="ThemeColors"/>, then the
        /// drawing's roles as <c>DrawingPalettes.From</c> colours them, and the paper, the ink, the selection and the focus
        /// ring as <c>--drawing-paper</c>, <c>--drawing-ink</c>, <c>--drawing-selection</c> and <c>--drawing-focus</c>. The
        /// light drawing roles for white paper use <c>--sheet-</c> in place of <c>--drawing-</c>. The
        /// sheet's own roles are left out: no palette of the screen names them, and the drawing falls back to the ink.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="pack"/> is null.</exception>
        public static IReadOnlyDictionary<string, string> Of(Pack pack) => Of(pack, DrawingColours.Standard);

        /// <summary>
        /// The same with the user's colours for the steel (#2920), on the pack's own paper and on the white one.
        /// <c>--standard-</c> is each steel role as the pack has it whatever the user chose, and <c>--choice-</c> is each
        /// colour that can be chosen: the patches beside their names, and what a sketch that explains is drawn in.
        /// </summary>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static IReadOnlyDictionary<string, string> Of(Pack pack, DrawingColours colours)
        {
            if (pack == null) throw new ArgumentNullException(nameof(pack));
            var variables = new Dictionary<string, string>();
            // Found and not listed, so a role that a later release of the pack library adds appears by itself.
            foreach (PropertyInfo property in typeof(ThemeColors).GetProperties())
                variables[RoleName(property.Name)] = Css(Color.FromArgb(unchecked((int)(uint)property.GetValue(pack.Colors))));
            DrawingPalette palette = DrawingPalettes.From(pack, colours);
            Drawing(variables, palette);
            // The Drawing page shows white paper even when the surrounding window is dark.
            Pack light = pack.Id == PackRegistry.SupabaseDark.Id ? PackRegistry.SupabaseLight
                : pack.Id == PackRegistry.MbiDark.Id ? PackRegistry.MbiLight : PackRegistry.ClayLight;
            DrawingPalette sheet = PackColours.IsDark(pack) ? DrawingPalettes.From(light, colours) : palette;
            foreach (string role in DrawingPalettes.Roles)
                variables[SheetVariable(role)] = Css(sheet.Of(role));
            DrawingPalette standard = DrawingPalettes.From(pack);
            foreach (string role in DrawingPalettes.SteelRoles)
                variables[StandardVariable(role)] = Css(standard.Of(role));
            foreach (DrawingColour colour in ChoiceColours)
                variables[ChoiceVariable(colour)] = Css(DrawingPalettes.Chosen(colour, PackColours.IsDark(pack)).Value);
            PageColours page = PageColours.From(pack);
            Color muted = Color.FromArgb(unchecked((int)(uint)pack.Colors.Muted));
            variables["--window-side"] = Css(Color.FromArgb((int)Math.Round(muted.A * .4), muted));
            // Fluent's subtle button while pressed has two thirds of the pointer's fill.
            Color accent = Color.FromArgb(unchecked((int)(uint)pack.Colors.Accent));
            variables["--window-pressed"] = Css(Color.FromArgb((int)Math.Round(accent.A * .67), accent));
            variables["--window-shadow"] = "#00000029";
            variables["--window-tab-shadow"] = "#00000014";
            variables["--window-dim"] = "#00000066";
            variables["--window-tip"] = "#0b0b0b";
            variables["--window-tip-words"] = "#ffffff";
            variables["--window-tip-quiet"] = "#b4b4b4";
            variables["--window-tip-edge"] = page.IsDark ? "#ffffff29" : "transparent";
            variables["--window-stop-hover"] = Css(page.StopTextHover);
            Settings(variables, pack.Id == PackRegistry.MbiDark.Id);
            return variables;
        }

        // The owner's dark Settings reference (#961, 2026-12-30). Only the dialog takes these shades.
        // Keep the divider neutral (the measured channels differ by one) and the other looks on their own roles.
        private static void Settings(Dictionary<string, string> variables, bool darkMbi)
        {
            variables["--window-settings-background"] = darkMbi ? "#1f1f1f" : variables["--color-background"];
            variables["--window-settings-words"] = darkMbi ? "#efefef" : variables["--color-foreground"];
            variables["--window-settings-side"] = darkMbi ? "#191919" : variables["--color-background"];
            variables["--window-settings-current"] = darkMbi ? "#3b3b3b" : variables["--color-tertiary"];
            variables["--window-settings-choice"] = darkMbi ? "#555555" : variables["--color-tertiary"];
            variables["--window-settings-edge"] = darkMbi ? "#2a2a2a" : variables["--color-border"];
            variables["--window-settings-header"] = darkMbi ? "#3a3a3a" : variables["--color-border"];
            variables["--window-settings-divider"] = darkMbi ? "#303030" : variables["--color-border"];
            variables["--window-settings-dim"] = darkMbi ? "#00000080" : variables["--window-dim"];
        }

        /// <summary>
        /// The variables of a Windows contrast theme: the names <see cref="Of(Pack)"/> gives, each with the name CSS gives one of
        /// Windows' own colours, so the browser follows the user's theme by itself. The page keeps one rule on them: whatever it
        /// draws on <c>--color-accent</c> or on <c>--color-tertiary</c>, words, icons, signs and a ring alike, must be
        /// <c>HighlightText</c>, because Windows promises that only that pair can be seen. <c>CanvasText</c> there is under 2:1
        /// in all four of Windows 11's contrast themes.
        /// </summary>
        public static IReadOnlyDictionary<string, string> Contrast()
        {
            var variables = ContrastRoles.ToDictionary(role => RoleName(role.Key), role => role.Value);
            // As DrawingPalettes.Contrast() draws them: signs and edges in WindowText, the paper and a concrete area in
            // Window, the selection in Highlight and a link in HotTrack.
            foreach (string role in DrawingPalettes.Roles)
                variables["--" + role.Replace('.', '-')] = role == DrawingPalettes.ConcreteArea ? "Canvas"
                    : role == DrawingPalettes.Link ? "LinkText" : "CanvasText";
            foreach (string role in DrawingPalettes.Roles)
                variables[SheetVariable(role)] = variables["--" + role.Replace('.', '-')];
            // The drawing keeps Windows' colours whatever the user chose.
            foreach (string role in DrawingPalettes.SteelRoles) variables[StandardVariable(role)] = "CanvasText";
            foreach (DrawingColour colour in ChoiceColours) variables[ChoiceVariable(colour)] = "CanvasText";
            variables["--drawing-paper"] = "Canvas";
            variables["--drawing-ink"] = "CanvasText";
            variables["--drawing-selection"] = "Highlight";
            variables["--drawing-focus"] = "CanvasText";
            // No shadow and no dark layer there: an edge is what parts one thing from another.
            foreach (string name in new[] { "shadow", "tab-shadow", "dim" })
                variables["--window-" + name] = "transparent";
            foreach (string name in new[] { "side", "tip" })
                variables["--window-" + name] = "Canvas";
            foreach (string name in new[] { "tip-words", "tip-quiet", "tip-edge" })
                variables["--window-" + name] = "CanvasText";
            variables["--window-stop-hover"] = "HighlightText";
            variables["--window-pressed"] = "Highlight";
            Settings(variables, false);
            return variables;
        }

        /// <summary>
        /// The variables of a printed sheet, for a page that shows the sheet as paper: the drawing's roles as
        /// <c>PrintPalette.Colours</c> prints them, by the names <see cref="Of(Pack)"/> gives them, and one more,
        /// <c>--drawing-sheet-label</c>, the role of a block's label. No <c>--color-</c> name is among them, so a page can
        /// lay them over a pack's variables.
        /// </summary>
        public static IReadOnlyDictionary<string, string> Print()
        {
            DrawingPalette palette = PrintPalette.Colours();
            var variables = new Dictionary<string, string>();
            Drawing(variables, palette);
            variables["--" + SheetRoles.BlockLabel.Replace('.', '-')] = Css(palette.Of(SheetRoles.BlockLabel));
            return variables;
        }

        private static readonly DrawingColour[] ChoiceColours =
            Enum.GetValues(typeof(DrawingColour)).Cast<DrawingColour>().Where(colour => colour != DrawingColour.Standard).ToArray();

        private static string ChoiceVariable(DrawingColour colour) => "--choice-" + colour.ToString().ToLowerInvariant();

        private static string StandardVariable(string role) => "--standard-" + role.Substring("drawing.".Length).Replace('.', '-');

        private static string SheetVariable(string role) => "--sheet-" + role.Substring("drawing.".Length).Replace('.', '-');

        // The drawing's roles from a palette: each by its name, then the palette's own four.
        private static void Drawing(Dictionary<string, string> variables, DrawingPalette palette)
        {
            foreach (string role in DrawingPalettes.Roles)
                variables["--" + role.Replace('.', '-')] = Css(palette.Of(role));
            variables["--drawing-paper"] = Css(palette.Background);
            variables["--drawing-ink"] = Css(palette.Ink);
            variables["--drawing-selection"] = Css(palette.Selection);
            // The keyboard's focus ring. The steel ring of the cage is the role drawing.ring above.
            variables["--drawing-focus"] = Css(palette.Ring);
        }

        // --color-, then the role's name with a hyphen before each capital letter but the first and one before a number:
        // MutedForeground is muted-foreground, BorderControlHover is border-control-hover and Brand600 is brand-600.
        private static string RoleName(string role)
        {
            var name = new StringBuilder("--color-");
            for (int i = 0; i < role.Length; i++)
            {
                if (i > 0 && (char.IsUpper(role[i]) || (char.IsDigit(role[i]) && !char.IsDigit(role[i - 1]))))
                    name.Append('-');
                name.Append(role[i]);
            }
            // Not ToLower: on a Turkish Windows it turns the I of BorderInfo into a dotless i.
            return name.ToString().ToLowerInvariant();
        }

        // #rrggbb when the colour is opaque and #rrggbbaa when it is not, in lower case. A translucent colour is not blended
        // over anything: the browser does that. ThemeColors keeps the alpha first, and CSS wants it last.
        private static string Css(Color colour)
        {
            string text = Hex(colour.R) + Hex(colour.G) + Hex(colour.B);
            return "#" + text + (colour.A == 255 ? "" : Hex(colour.A));
        }

        private static string Hex(int part) => part.ToString("x2", CultureInfo.InvariantCulture);

        // Each role of the pack, as ThemeColors names it, and the Windows colour it takes in a contrast theme, as CSS names
        // that colour. nameof sees to it that a role the pack library drops breaks the build. A role the library adds has
        // no row here: A_contrast_theme_gives_every_name_a_pack_gives then fails, until someone gives it one.
        private static readonly IReadOnlyDictionary<string, string> ContrastRoles = new Dictionary<string, string>
        {
            // Plates, as the Contrast() methods of WindowTheme, PageColours and ChoiceRowColours draw them. Muted is one as the
            // track of a choice row. Two things are drawn there in another colour, and a page has to say so itself: the loading
            // bars, muted in a pack, are GrayText, and the chosen choice, card in a pack, is Highlight with HighlightText.
            [nameof(ThemeColors.Background)] = "Canvas",
            [nameof(ThemeColors.Card)] = "Canvas",
            [nameof(ThemeColors.Popover)] = "Canvas",
            [nameof(ThemeColors.Secondary)] = "Canvas",
            [nameof(ThemeColors.Field)] = "Canvas",
            [nameof(ThemeColors.ControlRaised)] = "Canvas",
            [nameof(ThemeColors.Muted)] = "Canvas",
            // The 200, 300 and 400 steps are fills that carry words in foreground or in the 600 step.
            [nameof(ThemeColors.Brand300)] = "Canvas",
            [nameof(ThemeColors.Brand200)] = "Canvas",
            [nameof(ThemeColors.Warning400)] = "Canvas",
            [nameof(ThemeColors.Warning300)] = "Canvas",
            [nameof(ThemeColors.Warning200)] = "Canvas",
            [nameof(ThemeColors.Destructive400)] = "Canvas",
            [nameof(ThemeColors.Destructive300)] = "Canvas",
            [nameof(ThemeColors.Destructive200)] = "Canvas",
            // The ink on a solid fill of warning, destructive or info, which are CanvasText: both uses can be read.
            [nameof(ThemeColors.ForegroundContrast)] = "Canvas",
            [nameof(ThemeColors.WarningForeground)] = "Canvas",
            [nameof(ThemeColors.DestructiveForeground)] = "Canvas",
            [nameof(ThemeColors.InfoForeground)] = "Canvas",
            // Words and signs.
            [nameof(ThemeColors.Foreground)] = "CanvasText",
            [nameof(ThemeColors.MutedForeground)] = "CanvasText",
            // Not GrayText: Windows keeps that colour for what is disabled (FindingsList.LinesInk).
            [nameof(ThemeColors.TertiaryForeground)] = "CanvasText",
            // Used as words and as solid fills, down to Info.
            [nameof(ThemeColors.Warning)] = "CanvasText",
            [nameof(ThemeColors.Warning600)] = "CanvasText",
            [nameof(ThemeColors.Warning500)] = "CanvasText",
            [nameof(ThemeColors.Destructive)] = "CanvasText",
            [nameof(ThemeColors.DestructiveDefault)] = "CanvasText",
            [nameof(ThemeColors.Destructive600)] = "CanvasText",
            [nameof(ThemeColors.Destructive500)] = "CanvasText",
            [nameof(ThemeColors.Info)] = "CanvasText",
            // Words and signs again, then the edges and the focus ring.
            [nameof(ThemeColors.Success)] = "CanvasText",
            [nameof(ThemeColors.Border)] = "CanvasText",
            [nameof(ThemeColors.BorderBrand)] = "CanvasText",
            [nameof(ThemeColors.BorderDestructive)] = "CanvasText",
            [nameof(ThemeColors.BorderInfo)] = "CanvasText",
            [nameof(ThemeColors.BorderWarning)] = "CanvasText",
            [nameof(ThemeColors.Input)] = "CanvasText",
            [nameof(ThemeColors.Ring)] = "CanvasText",
            // accent is the ground under the pointer, as WindowTheme.Contrast().Hover, and tertiary the current row. Today's table
            // fills only its selected cells in a contrast theme, and not the current row. border-control-hover is a button's edge
            // under the pointer, as PageButton.Colours draws it.
            [nameof(ThemeColors.Accent)] = "Highlight",
            [nameof(ThemeColors.Tertiary)] = "Highlight",
            [nameof(ThemeColors.BorderControlHover)] = "Highlight",
            // The page's main button is Windows' plain button, as PageButton.Colours has it.
            [nameof(ThemeColors.Primary)] = "ButtonFace",
            [nameof(ThemeColors.Brand500)] = "ButtonFace",
            [nameof(ThemeColors.Brand400)] = "ButtonFace",
            // The words on that button.
            [nameof(ThemeColors.PrimaryForeground)] = "ButtonText",
            [nameof(ThemeColors.BrandFillForeground)] = "ButtonText",
            [nameof(ThemeColors.BrandFillIcon)] = "ButtonText",
            // Links are Windows' link colour, as DrawingPalettes.Contrast() has them.
            [nameof(ThemeColors.BrandLink)] = "LinkText",
            [nameof(ThemeColors.BrandDefault)] = "LinkText",
            [nameof(ThemeColors.Brand600)] = "LinkText",
        };
    }
}
