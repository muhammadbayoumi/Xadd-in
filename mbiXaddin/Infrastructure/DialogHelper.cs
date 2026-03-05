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
        // ميثود لإظهار رسائل المعلومات (Information)
        public static void ShowInfo(string message, string title = "Information")
        {
            ShowMessage(message, title, MessageBoxIcon.Information);
        }

        // ميثود لإظهار رسائل الأخطاء (Error)
        public static void ShowError(string message, string title = "Error")
        {
            ShowMessage(message, title, MessageBoxIcon.Error);
        }

        // ميثود لإظهار رسائل التحذير (Warning)
        public static void ShowWarning(string message, string title = "Warning")
        {
            ShowMessage(message, title, MessageBoxIcon.Warning);
        }

        // ميثود مركزية تستخدمها الدوال السابقة
        public static void ShowMessage(string message, string title, MessageBoxIcon icon)
        {
            try
            {
                int hwnd = Globals.ThisAddIn.Application.Hwnd;
                var owner = new ExcelWindow(hwnd);
                MessageBox.Show(owner, message, title, MessageBoxButtons.OK, icon);
            }
            catch
            {
                MessageBox.Show(message, title, MessageBoxButtons.OK, icon);
            }
        }

        // ميثود التأكيد (Confirm) التي تطلبها ملفات التحديثات
        public static DialogResult Confirm(string message, string title, MessageBoxButtons buttons = MessageBoxButtons.YesNo, MessageBoxIcon icon = MessageBoxIcon.Question)
        {
            try
            {
                int hwnd = Globals.ThisAddIn.Application.Hwnd;
                var owner = new ExcelWindow(hwnd);
                return MessageBox.Show(owner, message, title, buttons, icon);
            }
            catch
            {
                return MessageBox.Show(message, title, buttons, icon);
            }
        }

        // للحفاظ على التوافق إذا تم استدعاء ShowConfirm في مكان آخر
        public static DialogResult ShowConfirm(string message, string title, MessageBoxButtons buttons = MessageBoxButtons.YesNo)
        {
            return Confirm(message, title, buttons, MessageBoxIcon.Warning);
        }
    }
}