using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using mbi.gallery;
using Xunit;

namespace Gallery.Tests
{
    /// <summary>
    /// The gallery's dialog scenarios are the cases of DialogHelper.RunVisualTest(), in the product's own words
    /// (#142). DialogHelper needs VSTO and compiles into no test project, so its source is read as text: a case
    /// added there without a scenario here, or a word changed in one place only, turns this red.
    /// </summary>
    public class DialogCaseGuardTests
    {
        [Fact]
        public void The_gallery_holds_every_case_of_RunVisualTest_word_for_word()
        {
            IReadOnlyList<ScannedCase> product = VisualTestScanner.Cases(VisualTestScanner.ReadDialogHelper());

            Assert.Equal(product.Select(Describe), DialogCases.All.Select(Describe));
        }

        [Fact]
        public void Each_case_has_one_dialog_scenario_in_the_same_order()
        {
            Assert.NotEmpty(DialogCases.All); // two empty lists are equal, and would prove nothing

            IEnumerable<string> states = ScenarioCatalog.All
                .Where(s => s.Surface == DialogScenarios.Surface)
                .Select(s => s.State);

            Assert.Equal(DialogCases.All.Select(c => c.Name), states);
        }

        [Fact]
        public void The_scanner_still_recognises_a_case()
        {
            const string source = @"
                public static void RunVisualTest()
                {
                    // ── Test 1: Two parts ──
                    var r = ShowMessage(
                        ""First line.\n\n"" + // a comment, with a comma
                        ""Second (with brackets), and a comma."",
                        ""A title"",
                        MessageBoxIcon.Warning,
                        MessageBoxButtons.OKCancel);
                    ShowInfo($""You clicked: {r}"", ""Echo"");

                    // ── Test 2: Escapes ──
                    ShowInfo(""A \""quoted\"" word \u0041."", ""T"");
                }
                private static void After() { ShowError(""not a case"", ""x""); }";

            IReadOnlyList<ScannedCase> cases = VisualTestScanner.Cases(source);

            Assert.Equal(new[]
            {
                "Two parts | ShowMessage(First line.\n\nSecond (with brackets), and a comma. ¦ A title ¦ MessageBoxIcon.Warning ¦ MessageBoxButtons.OKCancel)",
                "Escapes | ShowInfo(A \"quoted\" word A. ¦ T)"
            }, cases.Select(Describe));
        }

        [Fact]
        public void Each_case_reaches_ModernDialog_with_the_icon_buttons_and_default_DialogHelper_gives_it()
        {
            string source = VisualTestScanner.ReadDialogHelper();
            DeclaredRoute showMessage = Declared(source, "ShowMessage");
            Assert.NotEmpty(DialogCases.All); // the loop below checks nothing on an empty list

            foreach (DialogCase dialogCase in DialogCases.All)
            {
                DeclaredRoute shortcut = Declared(source, dialogCase.Method);
                MessageBoxIcon icon = dialogCase.Icon ?? shortcut.Icon
                    ?? throw new InvalidOperationException($"{dialogCase.Method} names no icon.");
                MessageBoxButtons buttons = dialogCase.Buttons ?? shortcut.Buttons ?? showMessage.Buttons.Value;
                MessageBoxDefaultButton defaultButton = shortcut.DefaultButton ?? showMessage.DefaultButton.Value;

                DialogRoute route = DialogRoute.For(dialogCase);

                Assert.Equal($"{dialogCase.Name}: {icon}, {buttons}, {defaultButton}",
                    $"{dialogCase.Name}: {route.Icon}, {route.Buttons}, {route.DefaultButton}");
            }
        }

        [Fact]
        public void The_Arabic_case_and_only_it_is_right_to_left()
        {
            IEnumerable<string> rightToLeft = DialogCases.All.Where(c => DialogRoute.For(c).IsRtl).Select(c => c.Name);

            Assert.Equal(new[] { "Arabic RTL" }, rightToLeft);
        }

        /// <summary>
        /// The gallery copies DialogHelper's direction rule because DialogHelper cannot be linked. This holds the
        /// two copies to the same words; it catches the rule changing there, never the rule ceasing to apply.
        /// </summary>
        [Fact]
        public void DialogHelper_still_decides_direction_as_the_gallery_copies_it()
        {
            string dense = Regex.Replace(VisualTestScanner.ReadDialogHelper(), @"\s+", "");

            Assert.Contains("newRegex(@\"\\p{IsArabic}\"", dense);
            Assert.Contains("boolisRtl=IsArabic(message)||IsArabic(title);", dense);
        }

        private static string Describe(ScannedCase c) =>
            $"{c.Name} | {c.Method}({string.Join(" ¦ ", c.Arguments)})";

        private static string Describe(DialogCase c)
        {
            var arguments = new List<string> { c.Message, c.Title };
            if (c.Icon.HasValue) arguments.Add("MessageBoxIcon." + c.Icon.Value);
            if (c.Buttons.HasValue) arguments.Add("MessageBoxButtons." + c.Buttons.Value);
            return $"{c.Name} | {c.Method}({string.Join(" ¦ ", arguments)})";
        }

        private sealed class DeclaredRoute
        {
            public MessageBoxIcon? Icon;
            public MessageBoxButtons? Buttons;
            public MessageBoxDefaultButton? DefaultButton;
        }

        /// <summary>
        /// The enum members a DialogHelper method's declaration names, from its signature to the end of its
        /// expression body or the start of its block body: a shortcut's icon, and any default it sets.
        /// </summary>
        private static DeclaredRoute Declared(string source, string method)
        {
            Match signature = Regex.Match(source, @"public\s+static\s+\w+\s+" + method + @"\s*\(");
            Assert.True(signature.Success, $"DialogHelper declares no {method}.");

            int end = source.IndexOfAny(new[] { ';', '{' }, signature.Index);
            string span = source.Substring(signature.Index, end - signature.Index);

            return new DeclaredRoute
            {
                Icon = Single<MessageBoxIcon>(span, method),
                Buttons = Single<MessageBoxButtons>(span, method),
                DefaultButton = Single<MessageBoxDefaultButton>(span, method)
            };
        }

        private static T? Single<T>(string span, string method) where T : struct
        {
            List<string> members = Regex.Matches(span, typeof(T).Name + @"\.(?<member>\w+)").Cast<Match>()
                .Select(m => m.Groups["member"].Value).Distinct().ToList();
            Assert.True(members.Count <= 1, $"{method} names more than one {typeof(T).Name}: {string.Join(", ", members)}.");
            return members.Count == 0 ? (T?)null : (T)Enum.Parse(typeof(T), members[0]);
        }
    }
}
