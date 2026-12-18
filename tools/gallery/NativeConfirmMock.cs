using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using mbiXaddin.Core;

namespace mbi.gallery
{
    /// <summary>
    /// SX-367 study mock (#778) round 2, never merged: open point B, the native levels a confirmation falls back to when
    /// ModernDialog fails. Level 2 is Windows' TaskDialog with the named button (comctl32 v6, which Excel's manifest
    /// loads; the gallery's app.manifest declares it for this mock). Level 3 is MessageBox OK/Cancel, Cancel the default,
    /// the action named in the message. Each runs on its own thread, as it blocks; the surface the harness places is an
    /// empty host the size of the native dialog, which the dialog is moved onto, and the host is then hidden.
    /// </summary>
    public static class NativeConfirmMock
    {
        private const string Surface = "NativeConfirm";
        private const int CustomButtonId = 100;
        private const int IdCancel = 2;

        public static IEnumerable<Scenario> All()
        {
            yield return Native("B level 2, TaskDialog", ShowTaskDialog);
            yield return Native("B level 3, MessageBox", ShowMessageBox);
        }

        private static Scenario Native(string state, Action call)
        {
            NativeRun run = null;
            return new Scenario(Surface, "Confirm r2, " + state, new[] { ScenarioSize.Content }, ShowMode.Modal,
                () => (run = NativeRun.Start(call)).Host,
                form => run.Settle(form),
                form => new[] { new Marker("The dialog (Windows draws it)", form) });
        }

        // ── Level 2: TaskDialogIndirect ─────────────────────────────────────

        private static void ShowTaskDialog()
        {
            IntPtr text = Marshal.StringToHGlobalUni("Apply settings");
            IntPtr buttons = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(TaskDialogButton)));
            try
            {
                Marshal.StructureToPtr(new TaskDialogButton { Id = CustomButtonId, Text = text }, buttons, false);
                var config = new TaskDialogConfig
                {
                    Size = (uint)Marshal.SizeOf(typeof(TaskDialogConfig)),
                    Flags = 0x0008,                 // TDF_ALLOW_DIALOG_CANCELLATION (with a Cancel button, Escape cancels anyway)
                    CommonButtons = 0x0008,         // TDCBF_CANCEL_BUTTON
                    WindowTitle = Identity.Product, // the title bar names the program; the question is the main instruction
                    MainInstruction = "Apply the new settings?",
                    Content = "The new settings apply to every open workbook.",
                    ButtonCount = 1,
                    Buttons = buttons,
                    DefaultButton = IdCancel,       // Enter on the safe choice, as in ModernDialog (row 9)
                };
                int pressed;
                int hr = TaskDialogIndirect(ref config, out pressed, IntPtr.Zero, IntPtr.Zero);
                if (hr != 0) throw new COMException("TaskDialogIndirect failed.", hr);
            }
            finally
            {
                Marshal.FreeHGlobal(buttons);
                Marshal.FreeHGlobal(text);
            }
        }

        // ── Level 3: MessageBox OK/Cancel ───────────────────────────────────

        private static void ShowMessageBox()
        {
            const string label = "Apply settings";
            string message = "The new settings apply to every open workbook.\n\nSelect OK to " +
                             char.ToLowerInvariant(label[0]) + label.Substring(1) + ".";
            MessageBoxW(IntPtr.Zero, message, "Apply the new settings?", 0x0001 | 0x0100); // MB_OKCANCEL | MB_DEFBUTTON2
        }

        // ── The host and the thread ─────────────────────────────────────────

        private sealed class NativeRun
        {
            private Thread _thread;
            private IntPtr _dialog;

            public Form Host { get; private set; }

            public static NativeRun Start(Action call)
            {
                var run = new NativeRun();
                Exception failed = null;
                run._thread = new Thread(() =>
                {
                    try { call(); }
                    catch (Exception ex) { failed = ex; }
                }) { IsBackground = true, Name = "native confirm" };
                run._thread.SetApartmentState(ApartmentState.STA);
                run._thread.Start();

                var watch = System.Diagnostics.Stopwatch.StartNew();
                while (run._dialog == IntPtr.Zero)
                {
                    if (failed != null) throw new InvalidOperationException("The native dialog failed.", failed);
                    if (watch.Elapsed > TimeSpan.FromSeconds(3)) throw new TimeoutException("The native dialog did not open.");
                    Thread.Sleep(20);
                    run._dialog = FindDialog();
                }

                RECT r;
                GetWindowRect(run._dialog, out r);
                run.Host = new Form
                {
                    FormBorderStyle = FormBorderStyle.None,
                    ShowInTaskbar = false,
                    StartPosition = FormStartPosition.Manual,
                    Size = new Size(r.Right - r.Left, r.Bottom - r.Top),
                    BackColor = CaptureRun.BackdropColour,
                };
                run.Host.FormClosed += (s, e) => run.Stop();
                return run;
            }

            /// <summary>Moves the dialog onto the placed host, hides the host, and is settled once both hold.</summary>
            public bool Settle(Form host)
            {
                if (!host.IsHandleCreated) return false;
                SetWindowPos(_dialog, IntPtr.Zero, host.Left, host.Top, 0, 0, 0x0001 | 0x0010); // SWP_NOSIZE | SWP_NOACTIVATE
                if (host.Visible) host.Hide();
                RECT r;
                GetWindowRect(_dialog, out r);
                return !host.Visible && r.Left == host.Left && r.Top == host.Top;
            }

            private void Stop()
            {
                PostMessage(_dialog, 0x0111, (IntPtr)IdCancel, IntPtr.Zero); // WM_COMMAND IDCANCEL
                _thread.Join(TimeSpan.FromSeconds(3));
            }

            /// <summary>The process's visible #32770 window: the gallery opens no other native dialog.</summary>
            private static IntPtr FindDialog()
            {
                IntPtr found = IntPtr.Zero;
                uint self = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
                EnumWindows((h, _) =>
                {
                    uint pid;
                    GetWindowThreadProcessId(h, out pid);
                    if (pid != self || !IsWindowVisible(h)) return true;
                    var name = new StringBuilder(64);
                    GetClassName(h, name, name.Capacity);
                    if (name.ToString() == "#32770") { found = h; return false; }
                    return true;
                }, IntPtr.Zero);
                return found;
            }
        }

        // ── Interop ─────────────────────────────────────────────────────────

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct TaskDialogButton
        {
            public int Id;
            public IntPtr Text;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 1)]
        private struct TaskDialogConfig
        {
            public uint Size;
            public IntPtr Parent;
            public IntPtr Instance;
            public int Flags;
            public int CommonButtons;
            public string WindowTitle;
            public IntPtr MainIcon;
            public string MainInstruction;
            public string Content;
            public uint ButtonCount;
            public IntPtr Buttons;
            public int DefaultButton;
            public uint RadioButtonCount;
            public IntPtr RadioButtons;
            public int DefaultRadioButton;
            public string VerificationText;
            public string ExpandedInformation;
            public string ExpandedControlText;
            public string CollapsedControlText;
            public IntPtr FooterIcon;
            public string Footer;
            public IntPtr Callback;
            public IntPtr CallbackData;
            public uint Width;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("comctl32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int TaskDialogIndirect(ref TaskDialogConfig config, out int button, IntPtr radio, IntPtr verified);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int MessageBoxW(IntPtr owner, string text, string caption, uint type);

        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hWnd, StringBuilder name, int max);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
    }
}
