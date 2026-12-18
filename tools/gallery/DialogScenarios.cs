using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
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

        public static IEnumerable<Scenario> All() => DialogCases.All.Select(Create).Concat(ConfirmMock());

        // SX-367 study mock (#778), never merged. Real title and message from UpdateCommand.cs:368-370 and the Arabic
        // case of RunVisualTest; each confirm label is ILLUSTRATIVE (no module produces one yet).
        private const string UnsavedTitle = "Unsaved Work Detected";
        private const string UnsavedMessage = "You have new unsaved workbooks that will be lost if you continue.\n\n" +
                                              "Would you like to save them before restarting?";

        private static IEnumerable<Scenario> ConfirmMock()
        {
            var cases = new[]
            {
                ("short label", UnsavedMessage, UnsavedTitle, "Restart", false),
                ("long label", UnsavedMessage, UnsavedTitle, "Restart without saving", false),
                ("Arabic RTL", "\u062a\u0645\u062a \u0645\u0632\u0627\u0645\u0646\u0629 \u0627\u0644\u0628\u064a\u0627\u0646\u0627\u062a \u0628\u0646\u062c\u0627\u062d.\n\n\u062a\u0645 \u062a\u062d\u062f\u064a\u062b 42 \u062c\u062f\u0648\u0644.",
                    "\u0627\u0643\u062a\u0645\u0644\u062a \u0627\u0644\u0645\u0632\u0627\u0645\u0646\u0629", "\u0645\u062a\u0627\u0628\u0639\u0629", true),
            };
            foreach (bool icon in new[] { false, true })
            {
                foreach (var c in cases)
                {
                    var (state, message, title, label, rtl) = c;
                    string name = "Confirm mock, " + (icon ? "family icon" : "no icon") + ", " + state;
                    yield return new Scenario(Surface, name, new[] { ScenarioSize.Content }, ShowMode.Modal,
                        () => { var d = new ModernDialog(message, title, label, rtl, icon); TurnOffBuzz(d); return d; },
                        form => form.Opacity >= 1.0, Markers);
                }
            }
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
