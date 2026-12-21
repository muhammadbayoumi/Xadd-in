using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>
    /// Takes the keys typed into one modeless window past its thread's message loop (#1332), behind
    /// <see cref="mbi.platform.hosting.IShellWindowApi.RouteKeys"/>.
    /// <para>
    /// The shell window lives on Excel's thread, and Excel's loop pumps it. That loop takes every keystroke it pumps for
    /// itself: "the main window (the Office window) still owns the message pump, so, all the keystroke messages are taken
    /// by the host application and not dispatched to the modeless dialog box" (Andrew Whitechapel, "Message Hooks in
    /// Add-ins", Microsoft). So a digit typed into a focused cell of the window went to the active worksheet cell.
    /// </para>
    /// <para>
    /// A <c>WH_GETMESSAGE</c> hook on the thread sees each message as the loop removes it from the queue. A keyboard
    /// message whose window is inside this one is handled here as WinForms' own loop handles it (its message filters,
    /// then <c>PreProcessControlMessage</c>, which runs <c>ProcessCmdKey</c> and <c>ProcessDialogKey</c>, then
    /// <c>TranslateMessage</c> and <c>DispatchMessage</c>), and the loop is handed <c>WM_NULL</c> in its place. Every other
    /// message, and every key aimed at another window (Excel's own included), goes on to the loop untouched. A message
    /// only peeked at (<c>PM_NOREMOVE</c>) stays in the queue, so it is left alone.
    /// </para>
    /// Platform.Tests and the gallery link this file (C# 7.3).
    /// </summary>
    public sealed class NativeKeyRoute : IDisposable
    {
        private const int WH_GETMESSAGE = 3;
        private const int PM_REMOVE = 1;
        private const int WM_NULL = 0x0000;
        private const int WM_KEYFIRST = 0x0100;
        private const int WM_KEYLAST = 0x0109;
        private const uint GA_ROOT = 2;

        private readonly Control _window;
        // Held for the hook's life: Windows calls it through a pointer the garbage collector cannot see.
        private readonly HookProc _proc;
        private IntPtr _hook;

        /// <summary>Starts routing the keys typed into <paramref name="window"/>, on the calling thread's loop.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="window"/> is null.</exception>
        public NativeKeyRoute(Control window)
        {
            if (window == null) throw new ArgumentNullException(nameof(window));
            _window = window;
            _proc = OnMessage;
            _hook = SetWindowsHookEx(WH_GETMESSAGE, _proc, IntPtr.Zero, GetCurrentThreadId());
        }

        /// <summary>Whether the hook is in place: false once disposed, or when Windows refused it.</summary>
        public bool IsRouting => _hook != IntPtr.Zero;

        /// <summary>Stops routing; the loop takes the window's keys again. A second call does nothing.</summary>
        public void Dispose()
        {
            IntPtr hook = _hook;
            _hook = IntPtr.Zero;
            if (hook != IntPtr.Zero) UnhookWindowsHookEx(hook);
        }

        private IntPtr OnMessage(int code, IntPtr wParam, IntPtr lParam)
        {
            if (code >= 0 && (long)wParam == PM_REMOVE && _hook != IntPtr.Zero)
            {
                try
                {
                    Route(lParam);
                }
                catch (Exception)
                {
                    // Nothing may cross back into Windows from a hook; a key that failed here is lost, as a key to a
                    // window that throws is in WinForms' own loop.
                }
            }

            return CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
        }

        private void Route(IntPtr lParam)
        {
            var msg = (RoutedMsg)Marshal.PtrToStructure(lParam, typeof(RoutedMsg));
            if (msg.message < WM_KEYFIRST || msg.message > WM_KEYLAST || !Owns(msg.hwnd)) return;

            // The loop gets WM_NULL in its place, written before anything runs: a dispatch below may pump messages.
            var taken = msg;
            taken.message = WM_NULL;
            Marshal.StructureToPtr(taken, lParam, false);

            // WinForms' own loop, in its order (ThreadContext.PreTranslateMessage, then TranslateMessage and DispatchMessage).
            Message m = Message.Create(msg.hwnd, msg.message, msg.wParam, msg.lParam);
            if (Application.FilterMessage(ref m)) return;
            Control target = Control.FromChildHandle(msg.hwnd);
            if (target != null && target.PreProcessControlMessage(ref m) == PreProcessControlState.MessageProcessed) return;

            msg.wParam = m.WParam;
            msg.lParam = m.LParam;
            TranslateMessage(ref msg);
            DispatchMessage(ref msg);
        }

        private bool Owns(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero || _window.IsDisposed || !_window.IsHandleCreated) return false;
            return GetAncestor(hwnd, GA_ROOT) == _window.Handle;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RoutedMsg
        {
            public IntPtr hwnd;
            public int message;
            public IntPtr wParam;
            public IntPtr lParam;
            public int time;
            public int ptX;
            public int ptY;
        }

        private delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int hookType, HookProc proc, IntPtr module, uint threadId);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnhookWindowsHookEx(IntPtr hook);

        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool TranslateMessage(ref RoutedMsg msg);

        [DllImport("user32.dll")]
        private static extern IntPtr DispatchMessage(ref RoutedMsg msg);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();
    }
}
