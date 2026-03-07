using System;
using System.Windows.Forms;

namespace mbiXaddin.Infrastructure.UI
{
    // 1. مغلف للمقبض لضمان ظهور الرسالة فوق إكسل
    public class ExcelWindow : IWin32Window
    {
        public IntPtr Handle { get; }
        public ExcelWindow(int hwnd) => Handle = new IntPtr(hwnd);
        public ExcelWindow(IntPtr hwnd) => Handle = hwnd;
    }

    public static class DialogHelper
    {
        // ----------------------------------------------------------------
        // دوال الاستدعاء السريع (مكتوبة بشكل مختصر وأنيق)
        // ----------------------------------------------------------------
        public static void ShowInfo(string message, string title = "Information")
            => ShowMessage(message, title, MessageBoxIcon.Information);

        public static void ShowError(string message, string title = "Error")
            => ShowMessage(message, title, MessageBoxIcon.Error);

        public static void ShowWarning(string message, string title = "Warning")
            => ShowMessage(message, title, MessageBoxIcon.Warning);

        public static DialogResult ShowConfirm(string message, string title, MessageBoxButtons buttons = MessageBoxButtons.YesNo)
            => Confirm(message, title, buttons, MessageBoxIcon.Warning);

        // ----------------------------------------------------------------
        // الدوال المركزية
        // ----------------------------------------------------------------
        public static void ShowMessage(string message, string title, MessageBoxIcon icon)
        {
            var owner = GetExcelOwner();
            if (owner != null)
                MessageBox.Show(owner, message, title, MessageBoxButtons.OK, icon);
            else
                MessageBox.Show(message, title, MessageBoxButtons.OK, icon);
        }

        public static DialogResult Confirm(string message, string title, MessageBoxButtons buttons = MessageBoxButtons.YesNo, MessageBoxIcon icon = MessageBoxIcon.Question)
        {
            var owner = GetExcelOwner();
            if (owner != null)
                return MessageBox.Show(owner, message, title, buttons, icon);
            else
                return MessageBox.Show(message, title, buttons, icon);
        }

        // ----------------------------------------------------------------
        // دالة مساعدة خلفية لتقليل تكرار كود الـ try-catch
        // ----------------------------------------------------------------
        private static IWin32Window GetExcelOwner()
        {
            try
            {
                // محاولة جلب نافذة إكسل بأمان
                int hwnd = Globals.ThisAddIn.Application.Hwnd;
                return new ExcelWindow(hwnd);
            }
            catch
            {
                // إذا فشل (مثلاً إكسل يغلق أو يعمل في وضع الأتمتة المخفي)، نرجع null
                return null;
            }
        }
    }
}