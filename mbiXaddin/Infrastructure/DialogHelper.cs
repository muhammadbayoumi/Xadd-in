/* ========================================================================================================
 * FILE: DialogHelper.cs
 * NAMESPACE: mbiXaddin.Infrastructure.UI
 * --------------------------------------------------------------------------------------------------------
 * Central helper for showing MessageBox dialogs parented to the active Excel window.
 * Automatically detects Arabic text and applies RTL layout.
 *
 * USAGE:
 *   DialogHelper.ShowInfo("Operation completed.");
 *   DialogHelper.ShowError("Something went wrong.");
 *   DialogHelper.ShowWarning("Check your input.");
 *   var result = DialogHelper.ShowConfirm("Delete this item?");
 * ======================================================================================================== */

using System;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace mbiXaddin.Infrastructure.UI
{
    // ============================================================
    // WIN32 WINDOW WRAPPER
    // ============================================================

    /// <summary>
    /// Wraps an Excel window handle so MessageBox appears on top of Excel.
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
        // Pre-compiled Regex for Arabic detection (avoids re-creation on every call)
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
            // Auto-detect Arabic text and apply RTL layout
            MessageBoxOptions options = 0;
            if (IsArabic(message) || IsArabic(title))
            {
                options = MessageBoxOptions.RightAlign | MessageBoxOptions.RtlReading;
            }

            var owner = GetExcelOwner();

            if (owner != null)
                return MessageBox.Show(owner, message, title, buttons, icon, defaultButton, options);
            else
                return MessageBox.Show(message, title, buttons, icon, defaultButton, options);
        }

        // ----------------------------------------------------------------
        // PRIVATE HELPERS
        // ----------------------------------------------------------------

        /// <summary>
        /// Checks if the text contains any Arabic characters.
        /// </summary>
        private static bool IsArabic(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return false;
            return ArabicPattern.IsMatch(text);
        }

        /// <summary>
        /// Safely retrieves the active Excel window handle as IWin32Window.
        /// Returns null if Excel is closing or running in hidden automation mode.
        /// </summary>
        private static IWin32Window GetExcelOwner()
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