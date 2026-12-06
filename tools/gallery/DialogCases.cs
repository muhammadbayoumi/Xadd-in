using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace mbi.gallery
{
    /// <summary>
    /// One case of <c>DialogHelper.RunVisualTest()</c>: the DialogHelper method it calls and the arguments it
    /// passes, word for word. Gallery.Tests holds this list to that method's source.
    /// </summary>
    public sealed class DialogCase
    {
        public DialogCase(string name, string method, string message, string title,
            MessageBoxIcon? icon = null, MessageBoxButtons? buttons = null)
        {
            Name = name;
            Method = method;
            Message = message;
            Title = title;
            Icon = icon;
            Buttons = buttons;
        }

        /// <summary>The case's name in its "Test N" comment.</summary>
        public string Name { get; }

        /// <summary>ShowInfo, ShowWarning, ShowError, ShowConfirm, ShowMessage or ShowSuccess.</summary>
        public string Method { get; }

        public string Message { get; }

        public string Title { get; }

        /// <summary>The icon argument, where the case passes one (ShowMessage only).</summary>
        public MessageBoxIcon? Icon { get; }

        /// <summary>The buttons argument, where the case passes one (ShowMessage only).</summary>
        public MessageBoxButtons? Buttons { get; }
    }

    /// <summary>The eight cases, in RunVisualTest's order.</summary>
    public static class DialogCases
    {
        public static readonly IReadOnlyList<DialogCase> All = new[]
        {
            new DialogCase("Info", "ShowInfo",
                "Data synchronization completed successfully.\n\n" +
                "All 42 tables have been updated.",
                "Sync Complete"),

            new DialogCase("Warning", "ShowWarning",
                "Internet connection is required to sync data.\n\n" +
                "Locally cached data will be used if available.",
                "Connection Offline"),

            new DialogCase("Error", "ShowError",
                "Data synchronization could not be completed.\n\n" +
                "Details: Connection timed out after 30 seconds.\n\n" +
                "Click the sync button to try again.",
                "Sync Failed"),

            new DialogCase("Confirm (Yes/No)", "ShowConfirm",
                "You have new unsaved workbooks that will be lost if you continue.\n\n" +
                "Would you like to save them before restarting?",
                "Unsaved Work Detected"),

            new DialogCase("Confirm (OK/Cancel)", "ShowMessage",
                "A new version (2.5.0) is available.\n\n" +
                "This update contains critical security fixes.\n\n" +
                "Click OK to install now.",
                "Critical Update Required",
                MessageBoxIcon.Warning,
                MessageBoxButtons.OKCancel),

            new DialogCase("Arabic RTL", "ShowInfo",
                "تمت مزامنة البيانات بنجاح.\n\n" +
                "تم تحديث 42 جدول.",
                "اكتملت المزامنة"),

            new DialogCase("Long message", "ShowWarning",
                "The following tables could not be synchronized:\n\n" +
                "• PRICE_LIST — Connection timeout\n" +
                "• INVENTORY — Access denied (license required)\n" +
                "• COST_MATRIX — Schema mismatch detected\n\n" +
                "All other tables were synced successfully.\n" +
                "Click the sync button to retry failed tables.",
                "Partial Sync"),

            new DialogCase("Success", "ShowSuccess",
                "Your subscription has been activated successfully.\n\n" +
                "Plan: Professional\n" +
                "Expires: 28 December 2026",
                "Subscription Active"),
        };
    }

    /// <summary>
    /// The arguments DialogHelper hands ModernDialog for one call. DialogHelper itself needs VSTO and compiles
    /// into no project but the add-in, so its choices are copied here; Gallery.Tests holds the copy to its
    /// source.
    /// </summary>
    public sealed class DialogRoute
    {
        // DialogHelper's own pattern: a message or title with any Arabic letter is shown right to left.
        private static readonly Regex Arabic = new Regex(@"\p{IsArabic}");

        public DialogRoute(MessageBoxIcon icon, MessageBoxButtons buttons, MessageBoxDefaultButton defaultButton, bool isRtl)
        {
            Icon = icon;
            Buttons = buttons;
            DefaultButton = defaultButton;
            IsRtl = isRtl;
        }

        public MessageBoxIcon Icon { get; }

        public MessageBoxButtons Buttons { get; }

        public MessageBoxDefaultButton DefaultButton { get; }

        public bool IsRtl { get; }

        public static DialogRoute For(DialogCase dialogCase)
        {
            if (dialogCase == null) throw new ArgumentNullException(nameof(dialogCase));

            MessageBoxIcon icon;
            MessageBoxButtons buttons = MessageBoxButtons.OK;
            MessageBoxDefaultButton defaultButton = MessageBoxDefaultButton.Button1;

            switch (dialogCase.Method)
            {
                case "ShowInfo":
                case "ShowSuccess":
                    icon = MessageBoxIcon.Information;
                    break;
                case "ShowWarning":
                    icon = MessageBoxIcon.Warning;
                    break;
                case "ShowError":
                    icon = MessageBoxIcon.Error;
                    break;
                case "ShowConfirm":
                    icon = MessageBoxIcon.Question;
                    buttons = MessageBoxButtons.YesNo;
                    defaultButton = MessageBoxDefaultButton.Button2;
                    break;
                case "ShowMessage":
                    icon = dialogCase.Icon ?? throw new ArgumentException($"The case '{dialogCase.Name}' calls ShowMessage without an icon.");
                    break;
                default:
                    throw new ArgumentException($"The case '{dialogCase.Name}' calls {dialogCase.Method}, which the gallery does not know.");
            }

            if (dialogCase.Buttons.HasValue) buttons = dialogCase.Buttons.Value;

            bool isRtl = IsArabic(dialogCase.Message) || IsArabic(dialogCase.Title);
            return new DialogRoute(icon, buttons, defaultButton, isRtl);
        }

        private static bool IsArabic(string text) => !string.IsNullOrWhiteSpace(text) && Arabic.IsMatch(text);
    }
}
