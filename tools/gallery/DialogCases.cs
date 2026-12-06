using System;
using System.Collections.Generic;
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
        public static readonly IReadOnlyList<DialogCase> All = new DialogCase[0];
    }

    /// <summary>The arguments DialogHelper hands ModernDialog for one call.</summary>
    public sealed class DialogRoute
    {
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
            throw new NotImplementedException();
        }
    }
}
