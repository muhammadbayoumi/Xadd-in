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
    /// arguments DialogHelper would give it; then the confirmation's (ConfirmScenarios).
    /// </summary>
    public static class DialogScenarios
    {
        public const string Surface = "ModernDialog";

        public static IEnumerable<Scenario> All() => DialogCases.All.Select(Create).Concat(ConfirmScenarios.All());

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
            return Buzzless(new ModernDialog(dialogCase.Message, dialogCase.Title, route.Icon, route.Buttons,
                route.DefaultButton, route.IsRtl));
        }

        /// <summary>A built dialog with its buzz turned off (<see cref="TurnOffBuzz"/>).</summary>
        internal static Form Buzzless(ModernDialog dialog)
        {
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
        internal static IEnumerable<Marker> Markers(Form form)
        {
            yield return new Marker("The dialog", form);
            foreach (FluentButton button in Buttons(form))
            {
                string role = button == form.AcceptButton ? " (default)" : "";
                yield return new Marker($"Button {button.Text}{role}", button);
            }
        }

        /// <summary>The dialog's buttons, in the order they were added.</summary>
        internal static IEnumerable<FluentButton> Buttons(Form form) => Descendants(form).OfType<FluentButton>();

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
