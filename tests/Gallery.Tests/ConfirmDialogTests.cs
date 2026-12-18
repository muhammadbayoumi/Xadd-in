using System;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using mbi.gallery;
using mbiXaddin.Core;
using mbiXaddin.Infrastructure.UI;
using Xunit;

namespace Gallery.Tests
{
    /// <summary>
    /// SX-367 (study #778): a confirmation whose button names the action. Cancel comes first and is the default, the
    /// action is the primary and as wide as its label, no icon is drawn (the owner's A1), an Arabic title or message
    /// reads right to left while the row stays left to right (#802), and a label that cannot fit is refused before any
    /// dialog is built. The native levels (TaskDialog, then MessageBox) keep Cancel the default.
    /// </summary>
    public class ConfirmDialogTests
    {
        private static readonly Point OffScreen = new Point(-20000, -20000);

        // ── The label's check ───────────────────────────────────────────────

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void A_missing_label_is_refused(string label)
        {
            Assert.Throws<ArgumentException>(() => ModernDialog.CheckConfirmLabel(label));
        }

        [Fact]
        public void A_label_longer_than_32_characters_is_refused()
        {
            Assert.Equal(32, ModernDialog.MaxConfirmLabelLength);
            Assert.Throws<ArgumentException>(() => ModernDialog.CheckConfirmLabel(new string('W', 33)));
        }

        /// <summary>
        /// The length rule alone would let 32 wide glyphs through; the measured row refuses them. «﷽» (U+FDFD, one
        /// character drawn as a whole phrase) is several times wider than «W», so 32 of them overflow the row at any
        /// scale. «—» is not used: it overflows at 100 % but fits, narrowly, at 150 % (the guard measures at the
        /// process's DPI, round 4 of #778).
        /// </summary>
        [Fact]
        public void A_label_too_wide_for_the_row_is_refused_though_its_length_is_allowed()
        {
            Sta.Run(() => Assert.Throws<ArgumentException>(() => ModernDialog.CheckConfirmLabel(new string('\uFDFD', 32))));
        }

        [Theory]
        [InlineData("Apply settings")]
        [InlineData("Apply settings to every workbook")]
        [InlineData("WWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWW")]
        public void A_label_that_fits_is_accepted(string label)
        {
            ModernDialog.CheckConfirmLabel(label);
        }

        /// <summary>
        /// DialogHelper needs VSTO and compiles into no test project, so its source is read as text (as
        /// DialogCaseGuardTests does): ShowConfirmAction checks the label before its first other statement, so a bad
        /// label throws to the module and never reaches the fallback levels, which would swallow it.
        /// </summary>
        [Fact]
        public void DialogHelper_checks_the_label_before_anything_else()
        {
            string source = VisualTestScanner.ReadDialogHelper();
            int start = source.IndexOf("public static bool ShowConfirmAction(", StringComparison.Ordinal);
            Assert.True(start >= 0, "DialogHelper has no ShowConfirmAction.");
            int body = source.IndexOf('{', start);
            string firstStatement = source.Substring(body + 1).TrimStart().Split(';')[0];
            Assert.Equal("ModernDialog.CheckConfirmLabel(confirmLabel)", firstStatement);
        }

        // ── The built dialog ────────────────────────────────────────────────

        [Fact]
        public void Cancel_comes_first_and_is_the_default_the_action_is_the_primary()
        {
            Shown(() => new ModernDialog("Apply these settings to the workbook?", "Apply settings", "Apply settings"), dialog =>
            {
                FluentButton[] row = Buttons(dialog);
                Assert.Equal(new[] { "Cancel", "Apply settings" }, row.Select(b => b.Text).ToArray());
                Assert.True(row[0].Left < row[1].Left, "Cancel stands left of the action.");
                Assert.False(row[0].IsPrimary);
                Assert.True(row[1].IsPrimary);
                Assert.Same(row[0], dialog.AcceptButton);
                Assert.Same(row[0], dialog.ActiveControl);
            });
        }

        [Fact]
        public void The_row_ends_at_the_dialogs_content_edge()
        {
            Shown(() => new ModernDialog("Apply these settings?", "Apply settings", "Apply settings"), dialog =>
            {
                FluentButton[] row = Buttons(dialog);
                Panel panel = (Panel)row[0].Parent;
                Assert.Equal(panel.Width - ContentPad, row[1].Right);
                Assert.Equal(DialogTheme.ButtonSpacing, row[1].Left - row[0].Right);
            });
        }

        [Fact]
        public void Each_button_is_its_label_plus_ten_pixels_a_side_and_never_below_the_family_width()
        {
            string longLabel = "Apply settings to every workbook";
            Shown(() => new ModernDialog("Apply these settings?", "Apply settings", longLabel), dialog =>
            {
                FluentButton[] row = Buttons(dialog);
                Assert.Equal(DialogTheme.ButtonWidth, row[0].Width);   // "Cancel" is narrower than the floor
                Assert.Equal(Measured(longLabel) + DialogTheme.Scale(20), row[1].Width);
                Assert.True(row[1].Width > DialogTheme.ButtonWidth);
            });
        }

        [Fact]
        public void Clicking_the_action_answers_yes_and_cancel_answers_no()
        {
            Shown(() => new ModernDialog("Apply?", "Apply settings", "Apply settings"), dialog =>
            {
                Buttons(dialog)[1].PerformClick();
                Assert.Equal(DialogResult.Yes, dialog.Result);
            });
            Shown(() => new ModernDialog("Apply?", "Apply settings", "Apply settings"), dialog =>
            {
                Buttons(dialog)[0].PerformClick();
                Assert.Equal(DialogResult.No, dialog.Result);
            });
        }

        [Fact]
        public void Closing_without_a_button_never_confirms()
        {
            Shown(() => new ModernDialog("Apply?", "Apply settings", "Apply settings"), dialog =>
            {
                dialog.Close();
                Assert.NotEqual(DialogResult.Yes, dialog.Result);
            });
        }

        [Fact]
        public void A_confirmation_draws_no_icon_and_its_text_starts_at_the_content_edge()
        {
            Shown(() => new ModernDialog("Apply these settings?", "Apply settings", "Apply settings"), dialog =>
            {
                Assert.False(Field<bool>(dialog, "_showIcon"));
                Assert.Null(Field<Bitmap>(dialog, "_iconBitmap"));
                Assert.Equal(ContentPad, Field<int>(dialog, "_layoutTitleX"));
            });
        }

        [Fact]
        public void An_arabic_message_reads_right_to_left_while_the_window_and_row_stay_left_to_right()
        {
            Shown(() => new ModernDialog("هل تريد تطبيق الإعدادات على المصنف؟", "Apply settings", "Apply settings"), dialog =>
            {
                Assert.Equal(RightToLeft.No, dialog.RightToLeft);
                Assert.True(Field<bool>(dialog, "_rtlMessage"));
                Assert.False(Field<bool>(dialog, "_rtlTitle"));
                FluentButton[] row = Buttons(dialog);
                Assert.Equal("Cancel", row[0].Text);
                Assert.True(row[0].Left < row[1].Left);
            });
        }

        [Fact]
        public void An_arabic_title_is_set_against_the_right_edge()
        {
            Shown(() => new ModernDialog("Apply these settings?", "تطبيق الإعدادات", "Apply settings"), dialog =>
            {
                Assert.True(Field<bool>(dialog, "_rtlTitle"));
                Assert.True(Field<int>(dialog, "_layoutTitleX") > ContentPad);
            });
        }

        /// <summary>
        /// The close button stays on the right of a left-to-right dialog, so a title set against the right edge must
        /// end before it: the gallery's first capture of the build drew «؟» 5 px from the ×.
        /// </summary>
        [Fact]
        public void An_arabic_title_ends_before_the_close_button()
        {
            Shown(() => new ModernDialog("Apply these settings?", "تطبيق الإعدادات الجديدة؟", "Apply settings"), dialog =>
            {
                var close = (Rectangle)typeof(FluentDialog)
                    .GetProperty("CloseButtonRect", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(dialog);
                int titleRight = Field<int>(dialog, "_layoutTitleX") + Field<int>(dialog, "_layoutTitleWidth");
                Assert.True(titleRight <= close.Left, $"The title ends at {titleRight}; the close button starts at {close.Left}.");
            });
        }

        [Fact]
        public void The_family_dialog_is_unchanged_it_keeps_its_icon_and_fixed_buttons()
        {
            Shown(() => new ModernDialog("Saved.", "Done", MessageBoxIcon.Information, MessageBoxButtons.OKCancel,
                MessageBoxDefaultButton.Button1, false), dialog =>
            {
                Assert.True(Field<bool>(dialog, "_showIcon"));
                FluentButton[] row = Buttons(dialog);
                Assert.Equal(new[] { "OK", "Cancel" }, row.Select(b => b.Text).ToArray());
                Assert.All(row, b => Assert.Equal(DialogTheme.ButtonWidth, b.Width));
                Assert.True(row[0].IsPrimary);
            });
        }

        // ── The native levels ───────────────────────────────────────────────

        [Fact]
        public void TaskDialog_names_the_program_and_keeps_cancel_the_default()
        {
            var config = NativeConfirm.TaskDialogConfigFor(new IntPtr(42), "Apply settings", "Apply these settings?", new IntPtr(7));
            Assert.Equal(Identity.Product, config.WindowTitle);
            Assert.Equal("Apply settings", config.MainInstruction);
            Assert.Equal("Apply these settings?", config.Content);
            Assert.Equal(2, config.DefaultButton);       // IDCANCEL
            Assert.Equal(0x8, config.CommonButtons);    // TDCBF_CANCEL_BUTTON
            Assert.Equal(0x8 | 0x1000, config.Flags);  // TDF_ALLOW_DIALOG_CANCELLATION | TDF_POSITION_RELATIVE_TO_WINDOW
            Assert.Equal(1u, config.ButtonCount);
            Assert.Equal(new IntPtr(7), config.Buttons);
            Assert.Equal(new IntPtr(42), config.Parent);
        }

        [Fact]
        public void TaskDialog_without_an_owner_is_not_placed_against_one()
        {
            var config = NativeConfirm.TaskDialogConfigFor(IntPtr.Zero, "T", "M", IntPtr.Zero);
            Assert.Equal(0x8, config.Flags);
        }

        [Theory]
        [InlineData(100, true)]
        [InlineData(2, false)]   // IDCANCEL: the Cancel button, Escape, the close button
        [InlineData(0, false)]
        [InlineData(1, false)]
        public void Only_the_action_button_confirms(int pressed, bool confirmed)
        {
            Assert.Equal(100, NativeConfirm.ActionButtonId);
            Assert.Equal(confirmed, NativeConfirm.Confirmed(pressed));
        }

        [Fact]
        public void The_message_box_names_the_action_after_ok()
        {
            Assert.Equal("Apply these settings?\n\nSelect OK to apply settings.",
                NativeConfirm.MessageBoxText("Apply these settings?", "Apply settings"));
        }

        // ── Helpers ─────────────────────────────────────────────────────────

        /// <summary>Builds the dialog on its own STA thread, shows it off screen so Load lays the row out, and checks it.</summary>
        private static void Shown(Func<ModernDialog> build, Action<ModernDialog> check)
        {
            Sta.Run(() =>
            {
                ModernDialog dialog = build();
                try
                {
                    ScenarioHost.ShowAt(dialog, OffScreen, null);
                    Application.DoEvents();
                    check(dialog);
                }
                finally
                {
                    if (!dialog.IsDisposed) ScenarioHost.Close(dialog);
                }
            });
        }

        private static FluentButton[] Buttons(ModernDialog dialog) =>
            Descendants(dialog).OfType<FluentButton>().OrderBy(b => b.Left).ToArray();

        private static System.Collections.Generic.IEnumerable<Control> Descendants(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                yield return child;
                foreach (Control grandchild in Descendants(child)) yield return grandchild;
            }
        }

        private static int Measured(string text)
        {
            using (Font font = DialogTheme.FontBody())
            using (Graphics screen = Graphics.FromHwnd(IntPtr.Zero))
                return TextRenderer.MeasureText(screen, text, font, Size.Empty, TextFormatFlags.NoPadding).Width;
        }

        private static T Field<T>(object instance, string name)
        {
            FieldInfo field = instance.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            if (field == null) throw new MissingFieldException(instance.GetType().Name, name);
            return (T)field.GetValue(instance);
        }

        /// <summary>ModernDialog's content padding at the process's DPI (a private property).</summary>
        private static int ContentPad =>
            (int)typeof(ModernDialog).GetProperty("ContentPad", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
    }
}
