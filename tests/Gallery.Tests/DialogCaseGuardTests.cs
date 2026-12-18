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
        public void Each_case_is_routed_to_the_icon_buttons_and_default_DialogHelper_gives_it()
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
        /// What is Arabic is decided once, by ModernDialog.IsArabic, which the gallery compiles; DialogHelper cannot
        /// be linked, so this holds its code to that one source and to the way Render combines it. It catches the
        /// rule changing there, never the rule ceasing to apply.
        /// </summary>
        [Fact]
        public void DialogHelper_still_decides_direction_as_the_gallery_copies_it()
        {
            string source = VisualTestScanner.ReadDialogHelper();

            Assert.True(PatternIsArabic(source), "DialogHelper's IsArabic no longer asks ModernDialog.IsArabic.");
            Assert.True(RenderTakesDirectionFromMessageAndTitle(source),
                "DialogHelper's Render no longer sets isRtl = IsArabic(message) || IsArabic(title).");
        }

        /// <summary>
        /// A line changed in DialogHelper with its old self kept in a comment beside it, as a change often leaves
        /// it, and the old rule kept in a method nothing calls: each guard in this class reads the code that runs,
        /// so each sees the change.
        /// </summary>
        [Fact]
        public void The_guards_read_the_code_and_not_a_comment_that_keeps_the_old_line()
        {
            string read = string.Join(" | ",
                VisualTestScanner.Cases(ChangedWithTheOldLineKept).Single().Arguments[0],
                Declared(ChangedWithTheOldLineKept, "ShowInfo").Icon,
                PatternIsArabic(ChangedWithTheOldLineKept),
                RenderTakesDirectionFromMessageAndTitle(ChangedWithTheOldLineKept));

            // Warning and Exclamation are one value, so the expected icon is written the way the read one prints.
            Assert.Equal($"The new words. | {MessageBoxIcon.Warning} | False | False", read);
        }

        private const string ChangedWithTheOldLineKept = @"
            private static bool IsArabic(string text)
            {
                // was: return ModernDialog.IsArabic(text);
                return HebrewPattern.IsMatch(text);
            }

            public static void ShowInfo(string message, string title = ""Information"")
                /* was: => ShowMessage(message, title, MessageBoxIcon.Information); */
                => ShowMessage(message, title, MessageBoxIcon.Warning);

            private static bool NotCalled(string message, string title)
            {
                bool isRtl = IsArabic(message) || IsArabic(title);
                return isRtl;
            }

            private static DialogResult Render(string message, string title)
            {
                // was: bool isRtl = IsArabic(message) || IsArabic(title);
                bool isRtl = IsArabic(message);
                return ShowModern(message, title, isRtl);
            }

            public static void RunVisualTest()
            {
                // ── Test 1: Info ──
                // was: ShowInfo(""The old words."", ""Info"");
                ShowInfo(""The new words."", ""Info"");
            }";

        /// <summary>DialogHelper's IsArabic is ModernDialog's, in its own code: the call counts, a comment does not.</summary>
        private static bool PatternIsArabic(string source) =>
            Dense(VisualTestScanner.CodeOnly(VisualTestScanner.MethodBody(source, "private static bool IsArabic(")))
                .Contains("ModernDialog.IsArabic(text)");

        /// <summary>DialogHelper's Render, in its own code, takes the direction from the message and the title.</summary>
        private static bool RenderTakesDirectionFromMessageAndTitle(string source) =>
            Dense(VisualTestScanner.CodeOnly(VisualTestScanner.MethodBody(source, "private static DialogResult Render(")))
                .Contains("boolisRtl=IsArabic(message)||IsArabic(title);");

        private static string Dense(string text) => Regex.Replace(text, @"\s+", "");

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
        /// The enum members a DialogHelper method's declaration names in its code, from its signature to the end of
        /// its expression body or the start of its block body: a shortcut's icon, and any default it sets.
        /// </summary>
        private static DeclaredRoute Declared(string source, string method)
        {
            string code = VisualTestScanner.CodeOnly(source);
            Match signature = Regex.Match(code, @"public\s+static\s+\w+\s+" + method + @"\s*\(");
            Assert.True(signature.Success, $"DialogHelper declares no {method}.");

            int end = code.IndexOfAny(new[] { ';', '{' }, signature.Index);
            string span = code.Substring(signature.Index, end - signature.Index);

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
