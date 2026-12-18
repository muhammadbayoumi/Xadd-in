using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using mbiXaddin.Infrastructure.UI;

namespace mbi.gallery
{
    /// <summary>
    /// SX-367 (study #778): the confirmation whose button names the action, as IDialogs.Confirm draws it, and the two
    /// native levels it falls back to. No module calls Confirm yet, so the words are the study's example: one meaning,
    /// with buttons that answer the title's question (Supabase copywriting.mdx@86c813ec:197-210).
    /// </summary>
    public static class ConfirmScenarios
    {
        public const string Surface = "ConfirmDialog";
        public const string NativeSurface = "NativeConfirm";

        internal const string Title = "Apply the new settings?";
        internal const string Message = "The new settings apply to every open workbook.";
        internal const string Label = "Apply settings";
        internal const string LongestLabel = "Apply settings to every workbook";   // 32 characters, the contract's most
        internal const string ArabicMessage =
            "ستُطبَّق الإعدادات " +
            "الجديدة على كل المصنفات " +
            "المفتوحة.";
        internal const string ArabicTitle =
            "تطبيق الإعدادات الجديدة؟";

        private enum Look { Rest, HoverAction, FocusAction }

        public static IEnumerable<Scenario> All()
        {
            yield return Confirm("Confirm, rest", Message, Title, Label, Look.Rest);
            yield return Confirm("Confirm, 32-character label", Message, Title, LongestLabel, Look.Rest);
            yield return Confirm("Confirm, hover on the action", Message, Title, Label, Look.HoverAction);
            yield return Confirm("Confirm, focus on the action", Message, Title, Label, Look.FocusAction);
            // The window stays left to right; only the Arabic block reads right to left (#802).
            yield return Confirm("Confirm, Arabic message", ArabicMessage, Title, Label, Look.Rest);
            yield return Confirm("Confirm, Arabic title", Message, ArabicTitle, Label, Look.Rest);
            yield return Native("Confirm, level 2, TaskDialog",
                () => NativeConfirm.ShowTaskDialog(IntPtr.Zero, Title, Message, Label));
            yield return Native("Confirm, level 3, MessageBox",
                () => NativeConfirm.ShowMessageBox(IntPtr.Zero, Title, Message, Label));
        }

        // ── Level 1: ModernDialog ───────────────────────────────────────────

        private static Scenario Confirm(string state, string message, string title, string label, Look look) =>
            new Scenario(Surface, state, new[] { ScenarioSize.Content }, ShowMode.Modal,
                () => DialogScenarios.Buzzless(new ModernDialog(message, title, label)),
                form =>
                {
                    // FluentDialog fades in from Opacity 0 after Shown; the picture is the one at full opacity.
                    if (form.Opacity < 1.0) return false;
                    FluentButton action = DialogScenarios.Buttons(form).Single(b => b.Text == label);
                    if (look == Look.FocusAction && !action.Focused) action.Focus();
                    if (look == Look.HoverAction) SetHover(action);
                    return look != Look.FocusAction || action.Focused;
                },
                DialogScenarios.Markers);

        /// <summary>The hover the pointer would give: FluentButton's own flag, set as OnMouseEnter sets it.</summary>
        private static void SetHover(FluentButton button)
        {
            FieldInfo hovered = typeof(FluentButton).GetField("_isHovered", BindingFlags.Instance | BindingFlags.NonPublic)
                ?? throw new MissingMemberException(nameof(FluentButton), "_isHovered");
            if (!(bool)hovered.GetValue(button)) { hovered.SetValue(button, true); button.Invalidate(); }
        }

        // ── Levels 2 and 3: the native dialogs ──────────────────────────────

        /// <summary>
        /// A native dialog blocks its thread and is no WinForms window, so it runs on a thread of its own and the surface
        /// the harness places is a host the dialog's size. Once placed, the dialog is moved onto it, the host takes a copy
        /// of the dialog as its background (what the host's own checks read), and the host is hidden, so the picture
        /// shows only the dialog Windows draws. Closing the host cancels the dialog.
        /// </summary>
        private static Scenario Native(string state, Action call)
        {
            NativeRun run = null;
            return new Scenario(NativeSurface, state, new[] { ScenarioSize.Content }, ShowMode.Modal,
                () => (run = NativeRun.Start(call)).Host,
                form => run.Settle(form),
                form => new[] { new Marker("The dialog (Windows draws it)", form) });
        }

        private sealed class NativeRun
        {
            private const int IdCancel = 2;
            private static readonly TimeSpan OpenBound = TimeSpan.FromSeconds(5);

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
                    if (watch.Elapsed > OpenBound) throw new TimeoutException("The native dialog did not open.");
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
                    BackgroundImageLayout = ImageLayout.None,
                };
                run.Host.FormClosed += (s, e) => run.Stop();
                return run;
            }

            /// <summary>Moves the dialog onto the placed host, copies it into the host, hides the host; settled once all hold.</summary>
            public bool Settle(Form host)
            {
                if (!host.IsHandleCreated) return false;
                SetWindowPos(_dialog, IntPtr.Zero, host.Left, host.Top, 0, 0, SwpNoSize | SwpNoActivate);
                RECT r;
                GetWindowRect(_dialog, out r);
                if (r.Left != host.Left || r.Top != host.Top) return false;
                if (host.BackgroundImage == null) host.BackgroundImage = Print(_dialog, r);
                if (host.Visible) host.Hide();
                return !host.Visible;
            }

            private void Stop()
            {
                PostMessage(_dialog, WmCommand, (IntPtr)IdCancel, IntPtr.Zero);
                _thread.Join(OpenBound);
            }

            private static Bitmap Print(IntPtr window, RECT r)
            {
                var bitmap = new Bitmap(r.Right - r.Left, r.Bottom - r.Top, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                using (Graphics g = Graphics.FromImage(bitmap))
                {
                    IntPtr dc = g.GetHdc();
                    try { PrintWindow(window, dc, PwRenderFullContent); }
                    finally { g.ReleaseHdc(dc); }
                }
                return bitmap;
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

        private const uint SwpNoSize = 0x0001, SwpNoActivate = 0x0010;
        private const uint WmCommand = 0x0111;
        private const uint PwRenderFullContent = 2;

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hWnd, StringBuilder name, int max);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool PrintWindow(IntPtr window, IntPtr dc, uint flags);
    }
}
