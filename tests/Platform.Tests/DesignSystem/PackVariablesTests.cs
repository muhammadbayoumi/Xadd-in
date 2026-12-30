using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using mbi.platform.designsystem;
using mbi.platform.drawing;
using mbi.window.core;
using Oxygen.Tokens;
using Xunit;
using mbi.platform.window;

namespace Platform.Tests.DesignSystem
{
    /// <summary>
    /// The variables a page is given its colours as (#1993): each role of a pack once, the drawing's roles beside them, the
    /// same names for a contrast theme, and the drawing's alone, with the label of a block, for a printed sheet. The expected
    /// colours of a pack and of a palette are made here from the bits, so none of them comes from the class under test.
    /// </summary>
    public class PackVariablesTests
    {

        public static IEnumerable<object[]> Packs() => PackRegistry.All.Select(pack => new object[] { pack.Id });

        // The eleven the issue names, each as a pack's id, a variable and its text.
        public static readonly TheoryData<string, string, string> Known = new TheoryData<string, string, string>
        {
            { "clay.light", "--color-background", "#faf9f5" },
            { "clay.light", "--color-muted-foreground", "#3d3d3a" },
            { "clay.light", "--color-input", "#1f1e1d80" },
            { "clay.light", "--color-border-control-hover", "#73726c" },
            { "clay.light", "--color-brand-600", "#141413" },
            { "clay.dark", "--color-tertiary", "#faf9f51c" },
            { "clay.light", "--drawing-bar-1", "#3d3d3a" },
            { "clay.light", "--drawing-section-cut", "#111820" },
            { "clay.light", "--drawing-concrete-area", "#938e81" },
            { "clay.light", "--drawing-ring", "#73726c" },
            { "clay.light", "--drawing-focus", "#595856" },
        };

        // Each row of the issue's contrast table: a Windows colour as CSS names it, and the roles that take it.
        public static readonly TheoryData<string, string> WindowsColours = new TheoryData<string, string>
        {
            { "Canvas", "background card popover secondary field control-raised muted brand-300 brand-200 warning-400 warning-300 warning-200 destructive-400 destructive-300 destructive-200 foreground-contrast warning-foreground destructive-foreground info-foreground" },
            { "CanvasText", "foreground muted-foreground tertiary-foreground warning warning-600 warning-500 destructive destructive-default destructive-600 destructive-500 info success border border-brand border-destructive border-info border-warning input ring" },
            { "Highlight", "accent tertiary border-control-hover" },
            { "ButtonFace", "primary brand-500 brand-400" },
            { "ButtonText", "primary-foreground brand-fill-foreground brand-fill-icon" },
            { "LinkText", "brand-link brand-default brand-600" },
        };

        private static Pack PackOf(string id) => PackRegistry.All.Single(pack => pack.Id == id);

        // Rule 4's dictionary, made from any palette: each role by its name, and the palette's own four.
        private static Dictionary<string, string> Drawing(DrawingPalette palette)
        {
            var made = DrawingPalettes.Roles.ToDictionary(role => "--" + role.Replace('.', '-'), role => Css(palette.Of(role)));
            made["--drawing-paper"] = Css(palette.Background);
            made["--drawing-ink"] = Css(palette.Ink);
            made["--drawing-selection"] = Css(palette.Selection);
            made["--drawing-focus"] = Css(palette.Ring);
            return made;
        }

        // A colour's text from its bits: #rrggbb when the alpha is 255, and #rrggbbaa when it is not.
        private static string Css(uint argb)
        {
            string text = "#" + Hex(argb >> 16) + Hex(argb >> 8) + Hex(argb);
            return (argb >> 24) == 255 ? text : text + Hex(argb >> 24);
        }

        private static string Css(Color colour) => Css(unchecked((uint)colour.ToArgb()));

        private static string Hex(uint value) => (value & 0xFF).ToString("x2", CultureInfo.InvariantCulture);

        private static IEnumerable<KeyValuePair<string, string>> Sorted(IReadOnlyDictionary<string, string> variables)
            => variables.OrderBy(pair => pair.Key, StringComparer.Ordinal);

        [Theory]
        [MemberData(nameof(Packs))]
        public void Every_role_of_a_pack_is_given_once_with_its_value(string id)
        {
            var properties = typeof(ThemeColors).GetProperties();
            KeyValuePair<string, string>[] roles = Sorted(PackVariables.Of(PackOf(id)))
                .Where(pair => pair.Key.StartsWith("--color-", StringComparison.Ordinal)).ToArray();

            Assert.Equal(properties.Length, roles.Length);
            foreach (var property in properties)
            {
                // Its name without the hyphens is color and the role's name, whatever the letter case.
                KeyValuePair<string, string> role = Assert.Single(roles, pair => string.Equals("color" + property.Name, pair.Key.Replace("-", ""), StringComparison.OrdinalIgnoreCase));
                Assert.Equal(Css((uint)property.GetValue(PackOf(id).Colors)), role.Value);
            }
        }

        [Theory]
        [MemberData(nameof(Known))]
        public void A_name_is_the_role_s_id_and_a_value_is_CSS_s(string id, string name, string value)
        {
            Assert.Equal(value, PackVariables.Of(PackOf(id))[name]);
        }

        [Theory]
        [InlineData(WindowThemeChoice.Light, "#ffffff", "#f3f3f3", "#1b1b1b", "#ebebeb")]
        [InlineData(WindowThemeChoice.Dark, "#202020", "#333333", "#ffffff", "#3d3d3d")]
        public void Mbi_surfaces_and_controls_have_their_own_colours_and_all_page_roles(
            WindowThemeChoice mode, string paper, string field, string ring, string border)
        {
            var theme = WindowTheme.ForSettings(WindowLook.Mbi, mode, false, null, true);
            var variables = PackVariables.Of(theme.Pack);
            Assert.Equal(paper, variables["--color-background"]);
            Assert.Equal(paper, variables["--drawing-paper"]);
            Assert.Equal(field, variables["--color-field"]);
            Assert.Equal(ring, variables["--color-ring"]);
            Assert.Equal(border, variables["--color-border"]);
            Assert.Equal(Sorted(PackVariables.Contrast()).Select(pair => pair.Key), Sorted(variables).Select(pair => pair.Key));
        }

        [Theory]
        [InlineData("background", "#1f1f1f", "--color-background")]
        [InlineData("words", "#efefef", "--color-foreground")]
        [InlineData("side", "#191919", "--color-background")]
        [InlineData("current", "#3b3b3b", "--color-tertiary")]
        [InlineData("choice", "#555555", "--color-tertiary")]
        [InlineData("edge", "#2a2a2a", "--color-border")]
        [InlineData("header", "#3a3a3a", "--color-border")]
        [InlineData("divider", "#303030", "--color-border")]
        [InlineData("dim", "#00000080", "--window-dim")]
        public void Only_dark_mbi_uses_the_measured_settings_surfaces(string part, string measured, string normal)
        {
            string name = "--window-settings-" + part;
            foreach (Pack pack in PackRegistry.All)
            {
                var variables = PackVariables.Of(pack);
                Assert.Equal(pack.Id == "mbi.dark" ? measured : variables[normal], variables[name]);
            }
            var contrast = PackVariables.Contrast();
            Assert.Equal(contrast[normal], contrast[name]);
        }

        // The owner's words, 2026-12-29 (#2932): mbi's colours are white and black, with blue nowhere.
        [Theory]
        [InlineData("mbi.light")]
        [InlineData("mbi.dark")]
        public void Mbi_has_a_hue_only_for_an_error_a_warning_and_a_success(string id)
        {
            string[] mayHaveOne = { "destructive", "warning", "success", "--window-stop-hover", "--choice-" };
            foreach (var pair in PackVariables.Of(PackOf(id)).Where(pair => pair.Value != "transparent" && !mayHaveOne.Any(pair.Key.Contains)))
                Assert.True(pair.Value.Substring(1, 2) == pair.Value.Substring(3, 2) && pair.Value.Substring(3, 2) == pair.Value.Substring(5, 2), pair.ToString());
        }

        [Fact]
        public void A_Turkish_Windows_gives_the_same_names()
        {
            CultureInfo was = CultureInfo.CurrentCulture;
            try
            {
                // There ToLower turns the I of BorderInfo into a dotless i.
                CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
                Assert.Equal("#4682d5", PackVariables.Of(PackRegistry.ClayLight)["--color-border-info"]);
            }
            finally
            {
                CultureInfo.CurrentCulture = was;
            }
        }

        [Theory]
        [MemberData(nameof(Packs))]
        public void The_drawing_s_colours_are_the_pack_s_palette(string id)
        {
            var given = PackVariables.Of(PackOf(id))
                .Where(pair => pair.Key.StartsWith("--drawing-", StringComparison.Ordinal))
                .ToDictionary(pair => pair.Key, pair => pair.Value);

            Assert.Equal(Drawing(DrawingPalettes.From(PackOf(id))).OrderBy(pair => pair.Key, StringComparer.Ordinal), given.OrderBy(pair => pair.Key, StringComparer.Ordinal));
        }

        [Theory]
        [InlineData("clay")]
        [InlineData("supabase")]
        [InlineData("mbi")]
        public void Drawing_page_has_light_steel_and_concrete_even_in_dark(string look)
        {
            var dark = PackVariables.Of(PackOf(look + ".dark"));
            var light = PackVariables.Of(PackOf(look + ".light"));
            foreach (string role in DrawingPalettes.Roles)
                Assert.Equal(light["--" + role.Replace('.', '-')], dark["--" + role.Replace("drawing.", "sheet.").Replace('.', '-')]);
        }

        // The settled colours of #2920, light and dark. A white sheet takes the light ones in every look.
        private static readonly Dictionary<DrawingColour, (string Light, string Dark)> Settled = new()
        {
            [DrawingColour.Ochre] = ("#80600a", "#e0b040"),
            [DrawingColour.Teal] = ("#0b6e78", "#4cc3cf"),
            [DrawingColour.Magenta] = ("#b0207f", "#f07ac8"),
        };

        [Theory]
        [MemberData(nameof(Packs))]
        public void A_colour_the_user_chose_changes_its_part_alone_on_both_papers(string id)
        {
            Pack pack = PackOf(id);
            bool dark = id.EndsWith(".dark", StringComparison.Ordinal);
            var before = PackVariables.Of(pack);
            foreach (var (colour, value) in Settled.Select(pair => (pair.Key, pair.Value)))
            {
                Assert.Equal(dark ? value.Dark : value.Light, before["--choice-" + colour.ToString().ToLowerInvariant()]);
                foreach (var (chosen, roles) in new[]
                {
                    (DrawingColours.Standard.WithBars(colour), new[] { "bar", "bar-1", "bar-2", "bar-3", "bar-4" }),
                    (DrawingColours.Standard.WithSpiral(colour), new[] { "spiral" }),
                    (DrawingColours.Standard.WithRings(colour), new[] { "ring" }),
                })
                {
                    var expected = before.ToDictionary(pair => pair.Key, pair => pair.Value);
                    foreach (string role in roles)
                    {
                        expected["--drawing-" + role] = dark ? value.Dark : value.Light;
                        expected["--sheet-" + role] = value.Light;
                        // The sketch and Standard's patch keep the pack's own.
                        Assert.Equal(before["--drawing-" + role], before["--standard-" + role]);
                    }
                    Assert.Equal(Sorted(expected), Sorted(PackVariables.Of(pack, chosen)));
                }
            }
            Assert.Throws<ArgumentNullException>(() => PackVariables.Of(pack, null));
        }

        [Fact]
        public void A_contrast_theme_gives_every_name_a_pack_gives()
        {
            Assert.Equal(Sorted(PackVariables.Of(PackRegistry.ClayLight)).Select(pair => pair.Key).ToArray(),
                         Sorted(PackVariables.Contrast()).Select(pair => pair.Key).ToArray());
        }

        [Theory]
        [MemberData(nameof(WindowsColours))]
        public void A_contrast_theme_s_roles_take_Windows_colours(string value, string roles)
        {
            string[] taken = Sorted(PackVariables.Contrast())
                .Where(pair => pair.Key.StartsWith("--color-", StringComparison.Ordinal) && pair.Value == value)
                .Select(pair => pair.Key.Substring("--color-".Length)).ToArray();

            Assert.Equal(roles.Split(' ').OrderBy(role => role, StringComparer.Ordinal).ToArray(), taken);
        }

        [Fact]
        public void A_contrast_theme_s_drawing_is_the_native_one()
        {
            var native = new Dictionary<string, string>
            {
                ["Canvas"] = Css(SystemColors.Window),
                ["CanvasText"] = Css(SystemColors.WindowText),
                ["Highlight"] = Css(SystemColors.Highlight),
                ["LinkText"] = Css(SystemColors.HotTrack),
            };
            var given = PackVariables.Contrast()
                .Where(pair => pair.Key.StartsWith("--drawing-", StringComparison.Ordinal))
                .ToDictionary(pair => pair.Key, pair => native[pair.Value]);

            Assert.Equal(Drawing(DrawingPalettes.Contrast()).OrderBy(pair => pair.Key, StringComparer.Ordinal),
                         given.OrderBy(pair => pair.Key, StringComparer.Ordinal));
        }

        [Fact]
        public void A_printed_sheet_gives_the_print_palette_and_its_label_and_no_role_of_a_pack()
        {
            Dictionary<string, string> made = Drawing(PrintPalette.Colours());
            made["--drawing-sheet-label"] = "#777777";

            Assert.Equal(made.OrderBy(pair => pair.Key, StringComparer.Ordinal), Sorted(PackVariables.Print()));
            Assert.DoesNotContain(PackVariables.Print(), pair => pair.Key.StartsWith("--color-", StringComparison.Ordinal));
        }

        [Fact]
        public void A_null_pack_is_refused()
        {
            Assert.Equal("pack", Assert.Throws<ArgumentNullException>(() => PackVariables.Of(null)).ParamName);
        }

        // The colours of the web window's frame that no pack has (#2107): each name, its text in a light and in a dark pack,
        // and in a contrast theme.
        public static readonly TheoryData<string, string, string, string> OfTheWindow = new TheoryData<string, string, string, string>
        {
            { "shadow", "#00000029", "#00000029", "transparent" },
            { "tab-shadow", "#00000014", "#00000014", "transparent" },
            { "dim", "#00000066", "#00000066", "transparent" },
            { "tip", "#0b0b0b", "#0b0b0b", "Canvas" },
            { "tip-words", "#ffffff", "#ffffff", "CanvasText" },
            { "tip-quiet", "#b4b4b4", "#b4b4b4", "CanvasText" },
            { "tip-edge", "transparent", "#ffffff29", "CanvasText" },
        };

        [Theory]
        [MemberData(nameof(OfTheWindow))]
        public void The_frame_has_its_own_colours(string name, string light, string dark, string contrast)
        {
            foreach (Pack pack in PackRegistry.All)
                Assert.Equal(pack.Id.EndsWith(".dark", StringComparison.Ordinal) ? dark : light, PackVariables.Of(pack)["--window-" + name]);
            Assert.Equal(contrast, PackVariables.Contrast()["--window-" + name]);
        }

        [Theory]
        [InlineData("clay.light", "#1f1e1d05", "#1f1e1d09", null)]
        [InlineData("clay.dark", "#faf9f506", "#faf9f50a", "#ef8c88")]
        [InlineData("supabase.light", "#03030303", "#03030307", null)]
        [InlineData("supabase.dark", "#edefee03", "#edefee09", null)]
        public void The_sidebar_and_a_row_that_destroys_have_their_colours(string id, string side, string pressed, string stop)
        {
            IReadOnlyDictionary<string, string> variables = PackVariables.Of(PackOf(id));
            Assert.Equal(side, variables["--window-side"]);
            Assert.Equal(pressed, variables["--window-pressed"]);
            Assert.Equal(stop ?? variables["--color-destructive-600"], variables["--window-stop-hover"]);
            Assert.Equal(new[] { "Canvas", "HighlightText", "Highlight" }, new[] { PackVariables.Contrast()["--window-side"], PackVariables.Contrast()["--window-stop-hover"], PackVariables.Contrast()["--window-pressed"] });
        }
    }
}
