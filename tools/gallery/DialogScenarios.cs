using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Drawing;
using System.Windows.Forms;
using mbiXaddin.Infrastructure.UI;

namespace mbi.gallery
{
    /// <summary>
    /// One scenario per case of DialogHelper.RunVisualTest(): the shipped ModernDialog, built with the
    /// arguments DialogHelper would give it.
    /// </summary>
    public static class DialogScenarios
    {
        public const string Surface = "ModernDialog";

        public static IEnumerable<Scenario> All() => DialogCases.All.Select(Create).Concat(ConfirmMock()).Concat(NativeConfirmMock.All());

        // SX-367 study mock (#778) round 2, never merged. Every sentence and label below is ILLUSTRATIVE: no module calls
        // Confirm yet. One set per meaning, so the buttons answer the title's question (copywriting.mdx@86c813ec:197-210):
        // a non-destructive action, and a destructive one for open point C.
        private const string ApplyTitle = "Apply the new settings?";
        private const string ApplyMessage = "The new settings apply to every open workbook.";
        private const string ApplyLabel = "Apply settings";
        private const string ApplyLongestLabel = "Apply settings to every workbook";            // 32 characters, the contract's most
        private const string WidestLabel = "WWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWW";                  // 32 of the widest glyph: the bound's proof
        private const string ApplyArabicMessage =
            "\u0633\u062a\u064f\u0637\u0628\u0651\u064e\u0642 \u0627\u0644\u0625\u0639\u062f\u0627\u062f\u0627\u062a " +
            "\u0627\u0644\u062c\u062f\u064a\u062f\u0629 \u0639\u0644\u0649 \u0643\u0644 \u0627\u0644\u0645\u0635\u0646\u0641\u0627\u062a " +
            "\u0627\u0644\u0645\u0641\u062a\u0648\u062d\u0629.";
        internal const string DeleteTitle = "Delete this table?";
        internal const string DeleteMessage = "The table and its rows are removed from the workbook. This cannot be undone.";
        internal const string DeleteLabel = "Delete table";

        private enum Look { Rest, HoverAction, FocusAction }

        private static IEnumerable<Scenario> ConfirmMock()
        {
            // Today: DialogHelper.ShowConfirm draws ModernDialog with Question, Yes/No and No as the default (DialogHelper.cs:139-144).
            yield return new Scenario(Surface, "Confirm r2, today Yes-No", new[] { ScenarioSize.Content }, ShowMode.Modal,
                () => Buzzless(new ModernDialog(ApplyMessage, ApplyTitle, MessageBoxIcon.Question, MessageBoxButtons.YesNo,
                    MessageBoxDefaultButton.Button2, false)),
                form => form.Opacity >= 1.0, Markers);

            yield return Confirm("A1 no icon", ApplyMessage, ApplyTitle, ApplyLabel, false, false, false, Look.Rest);
            yield return Confirm("A2 family icon", ApplyMessage, ApplyTitle, ApplyLabel, false, true, false, Look.Rest);
            yield return Confirm("A1 32-character label", ApplyMessage, ApplyTitle, ApplyLongestLabel, false, false, false, Look.Rest);
            yield return Confirm("bound, 32 widest glyphs", ApplyMessage, ApplyTitle, WidestLabel, false, false, false, Look.Rest);
            yield return Confirm("A1 hover on action", ApplyMessage, ApplyTitle, ApplyLabel, false, false, false, Look.HoverAction);
            yield return Confirm("A1 focus on action", ApplyMessage, ApplyTitle, ApplyLabel, false, false, false, Look.FocusAction);
            // DialogHelper turns right to left on when the message or the title is Arabic (DialogHelper.cs:197).
            yield return Confirm("A1 Arabic message, today's mirror", ApplyArabicMessage, ApplyTitle, ApplyLabel, true, false, false, Look.Rest);
            yield return Confirm("A1 Arabic message, proposed", ApplyArabicMessage, ApplyTitle, ApplyLabel, false, false, false, Look.Rest, rtlMessageOnly: true);
            yield return Confirm("C1 destructive primary", DeleteMessage, DeleteTitle, DeleteLabel, false, false, false, Look.Rest);
            yield return Confirm("C2 destructive danger", DeleteMessage, DeleteTitle, DeleteLabel, false, false, true, Look.Rest);
            yield return Confirm("C2 danger hover", DeleteMessage, DeleteTitle, DeleteLabel, false, false, true, Look.HoverAction);
        }

        private static Scenario Confirm(string state, string message, string title, string label, bool rtl, bool icon, bool danger, Look look,
            bool rtlMessageOnly = false) =>
            new Scenario(Surface, "Confirm r2, " + state, new[] { ScenarioSize.Content }, ShowMode.Modal,
                () => Buzzless(new ModernDialog(message, title, label, rtl, icon, danger, rtlMessageOnly)),
                form =>
                {
                    if (form.Opacity < 1.0) return false;
                    FluentButton action = Descendants(form).OfType<FluentButton>().Single(b => b.Text == label);
                    if (look == Look.FocusAction && !action.Focused) action.Focus();
                    if (look == Look.HoverAction) SetHover(action);
                    return look != Look.FocusAction || action.Focused;
                },
                Markers);

        /// <summary>The hover the pointer would give: FluentButton's own flag, set as OnMouseEnter sets it.</summary>
        private static void SetHover(FluentButton button)
        {
            FieldInfo hovered = typeof(FluentButton).GetField("_isHovered", BindingFlags.Instance | BindingFlags.NonPublic)
                ?? throw new MissingMemberException(nameof(FluentButton), "_isHovered");
            if (!(bool)hovered.GetValue(button)) { hovered.SetValue(button, true); button.Invalidate(); }
        }

        private static Form Buzzless(ModernDialog dialog)
        {
            TurnOffBuzz(dialog);
            return dialog;
        }

        private static Scenario Create(DialogCase dialogCase)
        {
            return new Scenario(
                Surface,
                dialogCase.Name,
                new[] { ScenarioSize.Content },
                ShowMode.Modal,
                () => Open(dialogCase),
                // FluentDialog fades in from Opacity 0 after Shown; the picture is the one at full opacity.
                form => form.Opacity >= 1.0,
                Markers);
        }

        private static Form Open(DialogCase dialogCase)
        {
            DialogRoute route = DialogRoute.For(dialogCase);
            var dialog = new ModernDialog(dialogCase.Message, dialogCase.Title, route.Icon, route.Buttons,
                route.DefaultButton, route.IsRtl);
            try
            {
                TurnOffBuzz(dialog);
                return dialog;
            }
            catch
            {
                dialog.Dispose();
                throw;
            }
        }

        /// <summary>The dialog, then each of its buttons in their order.</summary>
        private static IEnumerable<Marker> Markers(Form form)
        {
            yield return new Marker("The dialog", form);
            foreach (FluentButton button in Descendants(form).OfType<FluentButton>())
            {
                string role = button == form.AcceptButton ? " (default)" : "";
                yield return new Marker($"Button {button.Text}{role}", button);
            }
        }

        private static IEnumerable<Control> Descendants(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                yield return child;
                foreach (Control grandchild in Descendants(child)) yield return grandchild;
            }
        }

        /// <summary>
        /// Sets FluentDialog's own switch for "a click outside is not a click outside the dialog". The buzz
        /// answers clicks anywhere on the desktop, and in the gallery none of them is Excel: left on, a click
        /// during a capture would shake the picture. ModernDialog is sealed, so the protected switch is set
        /// through reflection, and a rename throws here instead of leaving the buzz silently on.
        /// </summary>
        private static void TurnOffBuzz(FluentDialog dialog)
        {
            PropertyInfo suppress = typeof(FluentDialog).GetProperty("SuppressBuzz", BindingFlags.Instance | BindingFlags.NonPublic);
            if (suppress == null) throw new MissingMemberException(nameof(FluentDialog), "SuppressBuzz");
            suppress.SetValue(dialog, true);
        }
    }
}
