/* ========================================================================================================
 * FILE: DialogHelper.cs
 * NAMESPACE: mbiXaddin.Infrastructure.UI
 * --------------------------------------------------------------------------------------------------------
 * Central helper for showing dialogs parented to the active Excel window.
 * Supports two rendering modes:
 *   - Classic: Standard Windows MessageBox (maximum compatibility)
 *   - Modern:  Custom ModernDialog with flat design (better UX)
 *
 * Developer switch:
 *   DialogHelper.Mode = DialogMode.Modern;   // use custom dialog
 *   DialogHelper.Mode = DialogMode.Classic;   // use standard MessageBox
 *
 * Safety: If Modern mode fails for any reason, it automatically falls back to Classic.
 *
 * USAGE:
 *   DialogHelper.ShowInfo("Operation completed.");
 *   DialogHelper.ShowError("Something went wrong.");
 *   DialogHelper.ShowWarning("Check your input.");
 *   var result = DialogHelper.ShowConfirm("Delete this item?");
 * ======================================================================================================== */

using mbiXaddin.Core.UI;   // DialogCopy / DialogTone — the words Say() presents
using System;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace mbiXaddin.Infrastructure.UI
{
    // ============================================================
    // DIALOG MODE ENUM
    // ============================================================

    /// <summary>
    /// Controls which rendering engine DialogHelper uses.
    /// </summary>
    public enum DialogMode
    {
        /// <summary>Standard Windows MessageBox. Maximum compatibility.</summary>
        Classic,

        /// <summary>Custom flat-design dialog. Better UX. Falls back to Classic on failure.</summary>
        Modern
    }

    // ============================================================
    // WIN32 WINDOW WRAPPER
    // ============================================================

    /// <summary>
    /// Wraps an Excel window handle so dialogs appear on top of Excel.
    /// </summary>
    public class ExcelWindow : IWin32Window
    {
        public IntPtr Handle { get; }
        public ExcelWindow(int hwnd) => Handle = new IntPtr(hwnd);
        public ExcelWindow(IntPtr hwnd) => Handle = hwnd;
    }

    // ============================================================
    // DIALOG HELPER
    // ============================================================

    public static class DialogHelper
    {
        // ── Developer Switch ──
        // Change this to toggle between Classic and Modern rendering.
        // Default: Modern (falls back to Classic automatically on failure).
        public static DialogMode Mode { get; set; } = DialogMode.Modern;

        // Pre-compiled Regex for Arabic detection
        private static readonly Regex ArabicPattern =
            new Regex(@"\p{IsArabic}", RegexOptions.Compiled);

        // ----------------------------------------------------------------
        // SHORTCUT METHODS
        // ----------------------------------------------------------------

        public static void ShowInfo(string message, string title = "Information")
            => ShowMessage(message, title, MessageBoxIcon.Information);

        public static void ShowError(string message, string title = "Error")
            => ShowMessage(message, title, MessageBoxIcon.Error);

        public static void ShowWarning(string message, string title = "Warning")
            => ShowMessage(message, title, MessageBoxIcon.Warning);

        public static void ShowSuccess(string message, string title = "Success")
            => ShowMessage(message, title, MessageBoxIcon.Information);

        /// <summary>
        /// Shows one piece of shared copy, letting the TONE choose the icon — so a warning can never be
        /// raised through an Info box, and an Info result can never arrive wearing a red cross.
        /// <para>
        /// This lived as a private, byte-for-byte identical copy inside all five ribbon commands. It
        /// belongs here: it is the step that turns a <see cref="DialogCopy"/> into a box, and the Show*
        /// methods it dispatches to are right above it. Core.UI authors the words; this presents them.
        /// </para>
        /// </summary>
        public static void Say(DialogCopy copy)
        {
            // No null guard: DialogCopy is a STRUCT, so there is nothing to guard against.
            switch (copy.Tone)
            {
                case DialogTone.Error: ShowError(copy.Body, copy.Title); break;
                case DialogTone.Warning: ShowWarning(copy.Body, copy.Title); break;
                default: ShowInfo(copy.Body, copy.Title); break;
            }
        }

        /// <summary>
        /// Shows a confirmation dialog. Default button is Button2 (e.g. "No")
        /// to prevent accidental confirmation via Enter key.
        /// </summary>
        public static DialogResult ShowConfirm(
            string message,
            string title = "Confirm",
            MessageBoxButtons buttons = MessageBoxButtons.YesNo,
            MessageBoxDefaultButton defaultButton = MessageBoxDefaultButton.Button2)
            => ShowMessage(message, title, MessageBoxIcon.Question, buttons, defaultButton);

        // ----------------------------------------------------------------
        // CENTRAL METHOD
        // ----------------------------------------------------------------

        public static DialogResult ShowMessage(
            string message,
            string title,
            MessageBoxIcon icon,
            MessageBoxButtons buttons = MessageBoxButtons.OK,
            MessageBoxDefaultButton defaultButton = MessageBoxDefaultButton.Button1)
        {
            bool isRtl = IsArabic(message) || IsArabic(title);
            var owner = GetExcelOwner();

            // ── Route to the active rendering mode ──
            if (Mode == DialogMode.Modern)
            {
                try
                {
                    return ShowModern(message, title, icon, buttons, defaultButton, isRtl, owner);
                }
                catch
                {
                    // Modern dialog failed — fall back to Classic silently.
                    // This ensures the user ALWAYS sees the message regardless of any rendering issues.
                    return ShowClassic(message, title, icon, buttons, defaultButton, isRtl, owner);
                }
            }

            return ShowClassic(message, title, icon, buttons, defaultButton, isRtl, owner);
        }

        // ----------------------------------------------------------------
        // MODERN RENDERER
        // ----------------------------------------------------------------

        private static DialogResult ShowModern(
            string message,
            string title,
            MessageBoxIcon icon,
            MessageBoxButtons buttons,
            MessageBoxDefaultButton defaultButton,
            bool isRtl,
            IWin32Window owner)
        {
            using (var dialog = new ModernDialog(message, title, icon, buttons, defaultButton, isRtl))
            {
                if (owner != null)
                    dialog.ShowDialog(owner);
                else
                    dialog.ShowDialog();

                return dialog.Result;
            }
        }

        // ----------------------------------------------------------------
        // CLASSIC RENDERER (standard MessageBox)
        // ----------------------------------------------------------------

        private static DialogResult ShowClassic(
            string message,
            string title,
            MessageBoxIcon icon,
            MessageBoxButtons buttons,
            MessageBoxDefaultButton defaultButton,
            bool isRtl,
            IWin32Window owner)
        {
            MessageBoxOptions options = 0;
            if (isRtl)
                options = MessageBoxOptions.RightAlign | MessageBoxOptions.RtlReading;

            if (owner != null)
                return MessageBox.Show(owner, message, title, buttons, icon, defaultButton, options);
            else
                return MessageBox.Show(message, title, buttons, icon, defaultButton, options);
        }


        // ----------------------------------------------------------------
        // VISUAL TEST (for development — call from any Ribbon button)
        // ----------------------------------------------------------------

        /// <summary>
        /// Shows all dialog types sequentially for visual testing.
        /// Call from any Ribbon button during development:
        ///   DialogHelper.RunVisualTest();
        /// </summary>
        public static void RunVisualTest()
        {
            // ── Test 1: Info ──
            ShowInfo(
                "Data synchronization completed successfully.\n\n" +
                "All 42 tables have been updated.",
                "Sync Complete");

            // ── Test 2: Warning ──
            ShowWarning(
                "Internet connection is required to sync data.\n\n" +
                "Locally cached data will be used if available.",
                "Connection Offline");

            // ── Test 3: Error ──
            ShowError(
                "Data synchronization could not be completed.\n\n" +
                "Details: Connection timed out after 30 seconds.\n\n" +
                "Click the sync button to try again.",
                "Sync Failed");

            // ── Test 4: Confirm (Yes/No) ──
            var r1 = ShowConfirm(
                "You have new unsaved workbooks that will be lost if you continue.\n\n" +
                "Would you like to save them before restarting?",
                "Unsaved Work Detected");
            ShowInfo($"You clicked: {r1}", "Confirm Result");

            // ── Test 5: Confirm (OK/Cancel) ──
            var r2 = ShowMessage(
                "A new version (2.5.0) is available.\n\n" +
                "This update contains critical security fixes.\n\n" +
                "Click OK to install now.",
                "Critical Update Required",
                MessageBoxIcon.Warning,
                MessageBoxButtons.OKCancel);
            ShowInfo($"You clicked: {r2}", "Update Result");

            // ── Test 6: Arabic RTL ──
            ShowInfo(
                "تمت مزامنة البيانات بنجاح.\n\n" +
                "تم تحديث 42 جدول.",
                "اكتملت المزامنة");

            // ── Test 7: Long message ──
            ShowWarning(
                "The following tables could not be synchronized:\n\n" +
                "• PRICE_LIST — Connection timeout\n" +
                "• INVENTORY — Access denied (license required)\n" +
                "• COST_MATRIX — Schema mismatch detected\n\n" +
                "All other tables were synced successfully.\n" +
                "Click the sync button to retry failed tables.",
                "Partial Sync");

            // ── Test 8: Success ──
            ShowSuccess(
                "Your subscription has been activated successfully.\n\n" +
                "Plan: Professional\n" +
                "Expires: 28 December 2026",
                "Subscription Active");
        }

        // ----------------------------------------------------------------
        // PRIVATE HELPERS
        // ----------------------------------------------------------------

        private static bool IsArabic(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return false;
            return ArabicPattern.IsMatch(text);
        }

        /// <summary>
        /// The active Excel window wrapped as an <see cref="IWin32Window"/> so dialogs appear on top of
        /// Excel. Public so custom dialogs (e.g. <c>LicenseActivationDialog</c>) can parent to Excel the
        /// same way the built-in message dialogs do. Returns null if Excel's handle can't be resolved.
        /// </summary>
        public static IWin32Window GetExcelOwner()
        {
            try
            {
                int hwnd = Globals.ThisAddIn.Application.Hwnd;
                return new ExcelWindow(hwnd);
            }
            catch
            {
                return null;
            }
        }
    }
}