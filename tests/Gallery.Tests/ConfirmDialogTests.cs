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

        /// <summary>
        /// A label edged by a space would reach the native sentence as "Select OK to  apply." (quality review of #822,
        /// round 2): the contract refuses it rather than trimming a module's words behind its back.
        /// </summary>
        [Theory]
        [InlineData(" Apply")]
        [InlineData("Apply ")]
        [InlineData("Apply\t")]
        public void A_label_edged_by_white_space_is_refused(string label)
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

        /// <summary>A label of wide glyphs within the length rule fits beside Cancel (round 4 of #778 measured 25 × «中»).</summary>
        [Fact]
        public void A_label_of_25_wide_ideographs_is_accepted()
        {
            Sta.Run(() => ModernDialog.CheckConfirmLabel(new string('\u4E2D', 25)));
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

        /// <summary>
        /// The label check and the drawn row are one row: CheckConfirmLabel measures what the dialog draws (code quality
        /// review of #822, SHOULD-3).
        /// </summary>
        [Fact]
        public void The_label_check_measures_the_row_the_dialog_draws()
        {
            string label = "Apply settings to every workbook";
            Shown(() => new ModernDialog("Apply these settings?", "Apply settings", label), dialog =>
            {
                FluentButton[] row = Buttons(dialog);
                Assert.Equal(ModernDialog.ConfirmRowWidth(label), row[row.Length - 1].Right - row[0].Left);
            });
        }

        /// <summary>
        /// FluentDialog draws the window's 1-px border in the form's own paint; the button row is a child control docked
        /// to the bottom, which painted over that border on the left, right and bottom (the coordinator saw it on the
        /// build's pictures). Each side of the border must show in the button row's rows too.
        /// </summary>
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void The_border_runs_round_the_button_row(bool confirm)
        {
            Shown(() => confirm
                    ? new ModernDialog("Apply these settings?", "Apply settings", "Apply settings")
                    : new ModernDialog("Saved.", "Done", MessageBoxIcon.Information, MessageBoxButtons.OK, MessageBoxDefaultButton.Button1, false),
                dialog =>
                {
                    Panel row = (Panel)Buttons(dialog)[0].Parent;
                    using (var picture = new Bitmap(dialog.Width, dialog.Height))
                    {
                        dialog.DrawToBitmap(picture, new Rectangle(Point.Empty, dialog.Size));
                        int y = row.Top + row.Height / 2;
                        string read = string.Join(" ",
                            $"left {Edge(picture, 0, y, row.BackColor)}",
                            $"right {Edge(picture, dialog.ClientSize.Width - 1, y, row.BackColor)}",
                            $"bottom {Edge(picture, dialog.ClientSize.Width / 2, dialog.ClientSize.Height - 1, row.BackColor)}");
                        Assert.Equal("left border right border bottom border", read);
                    }
                });
        }

        /// <summary>
        /// The buzz recolours the border by invalidating its strips; the button row now draws the border's lower part,
        /// so the strips' invalidation must reach the row too, or the flash stops at the row (architecture and quality
        /// reviews of #822, round 2). Read as the row's own pending update region, right after the strips are invalidated.
        /// </summary>
        [Fact]
        public void The_buzz_repaints_the_border_the_button_row_draws()
        {
            Shown(() => new ModernDialog("Apply these settings?", "Apply settings", "Apply settings"), dialog =>
            {
                Panel row = (Panel)Buttons(dialog)[0].Parent;
                dialog.Update();
                Assert.False(GetUpdateRect(row.Handle, IntPtr.Zero, false), "the row had a paint pending before the buzz");
                dialog.InvalidateBorderStrips();
                int y = row.Height / 2;
                string read = string.Join(" ",
                    $"left {Pending(row, 0, y)}",
                    $"right {Pending(row, row.ClientSize.Width - 1, y)}",
                    $"bottom {Pending(row, row.ClientSize.Width / 2, row.ClientSize.Height - 1)}");
                Assert.Equal("left repaints right repaints bottom repaints", read);
            });
        }

        /// <summary>Whether a point of a control is inside its pending update region.</summary>
        private static string Pending(Control control, int x, int y)
        {
            IntPtr region = CreateRectRgn(0, 0, 0, 0);
            try
            {
                GetUpdateRgn(control.Handle, region, false);
                return PtInRegion(region, x, y) ? "repaints" : "stays";
            }
            finally { DeleteObject(region); }
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool GetUpdateRect(IntPtr hWnd, IntPtr lpRect, bool bErase);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern int GetUpdateRgn(IntPtr hWnd, IntPtr hRgn, bool bErase);

        [System.Runtime.InteropServices.DllImport("gdi32.dll")]
        private static extern IntPtr CreateRectRgn(int left, int top, int right, int bottom);

        [System.Runtime.InteropServices.DllImport("gdi32.dll")]
        private static extern bool PtInRegion(IntPtr hRgn, int x, int y);

        [System.Runtime.InteropServices.DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        /// <summary>
        /// An Arabic block is set right AND reads right to left: without the RightToLeft flag the text still sits right,
        /// so the ink test cannot see it, but «؟» lands at the wrong end (tests review of #822, round 2, SHOULD-1).
        /// </summary>
        [Theory]
        [InlineData(false, false, TextFormatFlags.Left)]
        [InlineData(false, true, TextFormatFlags.Right | TextFormatFlags.RightToLeft)]
        [InlineData(true, false, TextFormatFlags.Right)]
        [InlineData(true, true, TextFormatFlags.Right)]
        public void Each_block_is_drawn_in_its_own_direction(bool mirrored, bool arabicBlock, TextFormatFlags expected)
        {
            Assert.Equal(expected, ModernDialog.Direction(mirrored, arabicBlock));
        }

        /// <summary>Whether a pixel of the picture is the border's, not the button row's fill.</summary>
        private static string Edge(Bitmap picture, int x, int y, Color fill)
        {
            Color c = picture.GetPixel(x, y);
            int distance = Math.Abs(c.R - fill.R) + Math.Abs(c.G - fill.G) + Math.Abs(c.B - fill.B);
            return distance > 40 ? "border" : $"fill {c.R},{c.G},{c.B}";
        }

        /// <summary>Confirmed is the answer DialogHelper returns: only the action confirms (tests review of #822, SHOULD-4).</summary>
        [Fact]
        public void Clicking_the_action_answers_yes_and_cancel_answers_no()
        {
            Shown(() => new ModernDialog("Apply?", "Apply settings", "Apply settings"), dialog =>
            {
                Buttons(dialog)[1].PerformClick();
                Assert.Equal($"{DialogResult.Yes} True", $"{dialog.Result} {dialog.Confirmed}");
            });
            Shown(() => new ModernDialog("Apply?", "Apply settings", "Apply settings"), dialog =>
            {
                Buttons(dialog)[0].PerformClick();
                Assert.Equal($"{DialogResult.No} False", $"{dialog.Result} {dialog.Confirmed}");
            });
        }

        /// <summary>A long label widens the dialog: the row starts inside the content (tests review of #822, SHOULD-2).</summary>
        [Fact]
        public void A_long_label_widens_the_dialog_so_the_row_starts_inside_the_content()
        {
            Shown(() => new ModernDialog("Go?", "Go", "Apply settings to every workbook"), dialog =>
            {
                FluentButton[] row = Buttons(dialog);
                Assert.True(row[0].Left >= ContentPad, $"Cancel starts at {row[0].Left}; the content starts at {ContentPad}.");
            });
        }

        /// <summary>
        /// The Arabic message is drawn right-aligned in the content, an English one left-aligned (tests review of #822,
        /// SHOULD-1: drawn with Left, the Arabic block stayed at the left and no test failed). Read from the drawn ink.
        /// </summary>
        [Theory]
        [InlineData("هل تريد تطبيق الإعدادات؟", "right")]
        [InlineData("Apply the settings?", "left")]
        public void The_message_is_set_against_the_edge_its_language_reads_from(string message, string edge)
        {
            Shown(() => new ModernDialog(message, "Apply settings", "Apply settings to every workbook"), dialog =>
            {
                using (var picture = new Bitmap(dialog.Width, dialog.Height))
                {
                    dialog.DrawToBitmap(picture, new Rectangle(Point.Empty, dialog.Size));
                    int top = Field<int>(dialog, "_layoutTopY");
                    int left = int.MaxValue, right = -1;
                    for (int y = top; y < top + DialogTheme.Scale(20); y++)
                        for (int x = 0; x < dialog.ClientSize.Width; x++)
                        {
                            Color c = picture.GetPixel(x, y);
                            if (Math.Max(c.R, Math.Max(c.G, c.B)) < 120) { left = Math.Min(left, x); right = Math.Max(right, x); }
                        }
                    int slack = DialogTheme.Scale(8), width = dialog.ClientSize.Width;
                    string seen = right < 0 ? "no ink"
                        : right >= width - ContentPad - slack && left > ContentPad + slack ? "right"
                        : left <= ContentPad + slack && right < width - ContentPad - slack ? "left"
                        : $"both ({left}..{right} of {width})";
                    Assert.Equal(edge, seen);
                }
            });
        }

        [Fact]
        public void Closing_without_a_button_never_confirms()
        {
            Shown(() => new ModernDialog("Apply?", "Apply settings", "Apply settings"), dialog =>
            {
                // Escape and the close button take FluentDialog's OnCloseRequested, the path a user's close takes.
                typeof(ModernDialog).GetMethod("OnCloseRequested", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(dialog, null);
                Assert.Equal($"{DialogResult.Cancel} False", $"{dialog.Result} {dialog.Confirmed}");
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

        /// <summary>
        /// A title wider than the rest sizes the dialog, with room for the close button beside it; a right-set Arabic
        /// title must still start inside the content (code quality review of #822, SHOULD-1: it started at x = -4).
        /// </summary>
        [Fact]
        public void A_wide_arabic_title_stays_inside_the_dialog_and_clear_of_the_close_button()
        {
            string title = "تطبيق الإعدادات الجديدة على كل المصنفات المفتوحة؟";
            Shown(() => new ModernDialog("Apply?", title, "Apply settings"), dialog =>
            {
                var close = (Rectangle)typeof(FluentDialog)
                    .GetProperty("CloseButtonRect", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(dialog);
                int x = Field<int>(dialog, "_layoutTitleX");
                int right = x + Field<int>(dialog, "_layoutTitleWidth");
                Assert.True(x >= ContentPad && right <= close.Left, $"The title spans {x}..{right}; the content starts at {ContentPad}, the close button at {close.Left}.");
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

        /// <summary>Level 3: OK/Cancel with Cancel the default; only OK confirms (tests review of #822, SHOULD-3).</summary>
        [Fact]
        public void The_message_box_offers_ok_and_cancel_with_cancel_the_default()
        {
            Assert.Equal(0x0001u | 0x0100u, NativeConfirm.MessageBoxStyle);   // MB_OKCANCEL | MB_DEFBUTTON2
            Assert.Equal("True False False", $"{NativeConfirm.ConfirmedByMessageBox(1)} {NativeConfirm.ConfirmedByMessageBox(2)} {NativeConfirm.ConfirmedByMessageBox(0)}");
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

        /// <summary>
        /// Level 3's caption names the program, as level 2's title bar does (#778, round 3's list for the build); the
        /// question then leads the text (requirements review of #822, SHOULD-1).
        /// </summary>
        [Fact]
        public void The_message_box_is_captioned_by_the_program_and_names_the_action_after_ok()
        {
            Assert.Equal(Identity.Product, NativeConfirm.MessageBoxCaption);
            Assert.Equal("Apply the new settings?\n\nThe new settings apply to every open workbook.\n\nSelect OK to apply settings.",
                NativeConfirm.MessageBoxText("Apply the new settings?", "The new settings apply to every open workbook.", "Apply settings"));
        }

        /// <summary>The label joins the sentence in lower case, unless it opens with an acronym (code quality review of #822, SHOULD-2).</summary>
        [Theory]
        [InlineData("Apply settings", "apply settings")]
        [InlineData("OK", "OK")]
        [InlineData("PDF export", "PDF export")]
        [InlineData("A", "a")]
        public void The_label_joins_the_sentence_in_lower_case_unless_it_opens_with_an_acronym(string label, string inSentence)
        {
            Assert.Equal(inSentence, NativeConfirm.InSentence(label));
        }

        // ── The order of the levels ─────────────────────────────────────────

        [Fact]
        public void The_modern_dialog_answers_and_no_other_level_is_asked()
        {
            var asked = new System.Collections.Generic.List<string>();
            bool answer = ConfirmChain.Run(() => { asked.Add("modern"); return true; },
                () => { asked.Add("task"); return false; }, () => { asked.Add("box"); return false; }, w => asked.Add("warn"));
            Assert.Equal("True: modern", $"{answer}: {string.Join(", ", asked)}");
        }

        [Fact]
        public void A_failed_modern_dialog_falls_to_taskdialog_and_says_so()
        {
            var asked = new System.Collections.Generic.List<string>();
            bool answer = ConfirmChain.Run(() => throw new InvalidOperationException("no handle"),
                () => { asked.Add("task"); return true; }, () => { asked.Add("box"); return false; },
                w => asked.Add(w.StartsWith("Modern confirm failed (InvalidOperationException: no handle)") ? "warn modern" : "warn ?"));
            Assert.Equal("True: warn modern, task", $"{answer}: {string.Join(", ", asked)}");
        }

        [Fact]
        public void A_failed_taskdialog_falls_to_the_message_box_and_says_so()
        {
            var asked = new System.Collections.Generic.List<string>();
            bool answer = ConfirmChain.Run(null,
                () => throw new System.ComponentModel.Win32Exception(5), () => { asked.Add("box"); return true; },
                w => asked.Add(w.StartsWith("TaskDialog confirm failed (Win32Exception") ? "warn task" : "warn ?"));
            Assert.Equal("True: warn task, box", $"{answer}: {string.Join(", ", asked)}");
        }

        [Fact]
        public void Outside_modern_mode_taskdialog_is_asked_first()
        {
            var asked = new System.Collections.Generic.List<string>();
            bool answer = ConfirmChain.Run(null, () => { asked.Add("task"); return false; }, () => { asked.Add("box"); return true; }, w => asked.Add("warn"));
            Assert.Equal("False: task", $"{answer}: {string.Join(", ", asked)}");
        }

        [Fact]
        public void A_failed_message_box_reaches_the_caller()
        {
            Assert.Throws<System.ComponentModel.Win32Exception>(() => ConfirmChain.Run(null,
                () => throw new InvalidOperationException(), () => throw new System.ComponentModel.Win32Exception(5), w => { }));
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
