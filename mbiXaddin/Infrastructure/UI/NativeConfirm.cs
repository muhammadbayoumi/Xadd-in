/* ========================================================================================================
 * FILE: NativeConfirm.cs
 * NAMESPACE: mbiXaddin.Infrastructure.UI
 * --------------------------------------------------------------------------------------------------------
 * The native levels of a confirmation whose button names the action (SX-367, study #778), used when
 * ModernDialog cannot be shown, and in Classic mode:
 *
 *   level 2  Windows' TaskDialog: the title bar names the program, the question is the main instruction, the
 *            action is a button of its own, Cancel is the default. Windows places the action before Cancel; that
 *            order is native and kept.
 *   level 3  MessageBox OK/Cancel, if TaskDialog itself fails: Cancel is the default, and the message names the
 *            action ("Select OK to apply settings.").
 *
 * .NET Framework 4.8 has no managed TaskDialog, so it is called through P/Invoke. TaskDialogIndirect exists only in
 * Common Controls 6, which EXCEL.EXE's manifest declares (facts-ui-build 3.1); a host without it (a test runner)
 * would get comctl32 5.82, where the entry point is missing. So the call runs inside a Common Controls 6 activation
 * context of its own, made from the manifest System.Windows.Forms.dll carries for Application.EnableVisualStyles
 * (resource 101). Inside Excel that context is the one already in force.
 *
 * Both levels read and write nothing but their arguments, and are owned by the window they are given.
 * ======================================================================================================== */

using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using mbiXaddin.Core;

namespace mbiXaddin.Infrastructure.UI
{
    public static class NativeConfirm
    {
        /// <summary>The TaskDialog button id of the action. Any other answer cancels.</summary>
        public const int ActionButtonId = 100;

        internal const int IdOk = 1;
        internal const int IdCancel = 2;
        internal const int TdfAllowDialogCancellation = 0x0008;
        internal const int TdfPositionRelativeToWindow = 0x1000;
        internal const int TdcbfCancelButton = 0x0008;
        internal const uint MbOkCancel = 0x0001;
        internal const uint MbDefButton2 = 0x0100;

        /// <summary>Level 2: Windows' TaskDialog with the action's own button. True when the action was chosen.</summary>
        public static bool ShowTaskDialog(IntPtr owner, string title, string message, string confirmLabel)
        {
            IntPtr label = Marshal.StringToHGlobalUni(confirmLabel);
            IntPtr buttons = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(TaskDialogButton)));
            try
            {
                Marshal.StructureToPtr(new TaskDialogButton { Id = ActionButtonId, Text = label }, buttons, false);
                TaskDialogConfig config = TaskDialogConfigFor(owner, title, message, buttons);
                int pressed = 0;
                int result = 0;
                InCommonControls6(() => result = TaskDialogIndirect(ref config, out pressed, IntPtr.Zero, IntPtr.Zero));
                if (result != 0) Marshal.ThrowExceptionForHR(result);
                return Confirmed(pressed);
            }
            finally
            {
                Marshal.FreeHGlobal(buttons);
                Marshal.FreeHGlobal(label);
            }
        }

        /// <summary>Level 3: MessageBox OK/Cancel, Cancel the default, the action named in the message.</summary>
        public static bool ShowMessageBox(IntPtr owner, string title, string message, string confirmLabel)
        {
            int answer = MessageBoxW(owner, MessageBoxText(title, message, confirmLabel), MessageBoxCaption, MessageBoxStyle);
            if (answer == 0) throw new Win32Exception(Marshal.GetLastWin32Error());
            return ConfirmedByMessageBox(answer);
        }

        /// <summary>What TaskDialog is given: everything but the button array, which the caller owns.</summary>
        internal static TaskDialogConfig TaskDialogConfigFor(IntPtr owner, string title, string message, IntPtr buttons) =>
            new TaskDialogConfig
            {
                Size = (uint)Marshal.SizeOf(typeof(TaskDialogConfig)),
                Parent = owner,
                // Cancellation by Escape and the close button comes with the Cancel button; the flag keeps it if that
                // button ever goes. Centred on the owner, as ModernDialog is.
                Flags = TdfAllowDialogCancellation | (owner != IntPtr.Zero ? TdfPositionRelativeToWindow : 0),
                CommonButtons = TdcbfCancelButton,
                WindowTitle = Identity.Product,
                MainInstruction = title,
                Content = message,
                ButtonCount = 1,
                Buttons = buttons,
                DefaultButton = IdCancel,
            };

        /// <summary>TaskDialog's answer: only the action's own button confirms.</summary>
        internal static bool Confirmed(int pressed) => pressed == ActionButtonId;

        /// <summary>Level 3's buttons: OK and Cancel, Cancel the default.</summary>
        internal const uint MessageBoxStyle = MbOkCancel | MbDefButton2;

        /// <summary>Level 3's answer: only OK confirms; Cancel, Escape and the close button do not.</summary>
        internal static bool ConfirmedByMessageBox(int answer) => answer == IdOk;

        /// <summary>Level 3's caption names the program, as level 2's title bar does (#778, round 3's list for the build).</summary>
        internal static string MessageBoxCaption => Identity.Product;

        /// <summary>Level 3's text: the question, the message, then the action named after OK ("Select OK to apply settings.").</summary>
        internal static string MessageBoxText(string title, string message, string confirmLabel) =>
            title + "\n\n" + message + "\n\nSelect OK to " + InSentence(confirmLabel) + ".";

        /// <summary>
        /// The label inside a sentence: its first letter in lower case ("Apply settings" → "apply settings"), unless the
        /// label opens with an acronym, whose second letter is a capital too ("OK", "PDF export").
        /// </summary>
        internal static string InSentence(string confirmLabel) =>
            confirmLabel.Length > 1 && char.IsUpper(confirmLabel[1])
                ? confirmLabel
                : char.ToLowerInvariant(confirmLabel[0]) + confirmLabel.Substring(1);

        // ── Common Controls 6 ───────────────────────────────────────────────

        private static void InCommonControls6(Action call)
        {
            var context = new ActCtx
            {
                Size = Marshal.SizeOf(typeof(ActCtx)),
                Flags = ActCtxFlagResourceNameValid,
                Source = typeof(Form).Assembly.Location,
                ResourceName = (IntPtr)101,
            };
            IntPtr handle = CreateActCtx(ref context);
            if (handle == InvalidHandle) throw new Win32Exception(Marshal.GetLastWin32Error());
            try
            {
                IntPtr cookie;
                if (!ActivateActCtx(handle, out cookie)) throw new Win32Exception(Marshal.GetLastWin32Error());
                try { call(); }
                finally { DeactivateActCtx(0, cookie); }
            }
            finally
            {
                ReleaseActCtx(handle);
            }
        }

        private const int ActCtxFlagResourceNameValid = 0x008;
        private static readonly IntPtr InvalidHandle = new IntPtr(-1);

        // ── Interop ─────────────────────────────────────────────────────────

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        internal struct TaskDialogButton
        {
            public int Id;
            public IntPtr Text;
        }

        // commctrl.h declares TASKDIALOGCONFIG inside pshpack1.h: packed to 1 byte.
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 1)]
        internal struct TaskDialogConfig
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

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct ActCtx
        {
            public int Size;
            public int Flags;
            public string Source;
            public ushort ProcessorArchitecture;
            public ushort LangId;
            public string AssemblyDirectory;
            public IntPtr ResourceName;
            public string ApplicationName;
            public IntPtr Module;
        }

        [DllImport("comctl32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int TaskDialogIndirect(ref TaskDialogConfig config, out int button, IntPtr radio, IntPtr verified);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        private static extern int MessageBoxW(IntPtr owner, string text, string caption, uint type);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "CreateActCtxW", SetLastError = true)]
        private static extern IntPtr CreateActCtx(ref ActCtx context);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool ActivateActCtx(IntPtr context, out IntPtr cookie);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool DeactivateActCtx(int flags, IntPtr cookie);

        [DllImport("kernel32.dll")]
        private static extern void ReleaseActCtx(IntPtr context);
    }
}
