using System;
using mbiXaddin.Core.Modules;

namespace mbiXaddin.Core.UI
{
    /// <summary>
    /// The words of the module failure dialogs, as the owner approved them in the Module tab study (#180 rows 41 and 42, approved 2026-12-09, kept at stage 6 on 2026-12-13). The product's name comes from Identity.Product.
    /// </summary>
    public static class ModuleFailureCopy
    {
        /// <summary>
        /// A failure's title: "Couldn't start" or "Couldn't open", then the module's name. A null name throws
        /// <see cref="ArgumentNullException"/>. <see cref="ModuleFailureDialogKind.None"/> and a kind outside the enum
        /// throw <see cref="ArgumentOutOfRangeException"/>.
        /// </summary>
        public static string Title(ModuleFailureDialogKind kind, string displayName)
        {
            if (displayName == null) throw new ArgumentNullException(nameof(displayName));
            switch (kind)
            {
                case ModuleFailureDialogKind.StartFailed: return "Couldn't start " + displayName;
                case ModuleFailureDialogKind.OpenFailed: return "Couldn't open " + displayName;
                default: throw new ArgumentOutOfRangeException(nameof(kind), kind, "A module failure has no title for this kind.");
            }
        }

        /// <summary>
        /// A failure's body, as the owner approved it (#180 rows 41 and 42). The arguments are checked in this order:
        /// the name, then the kind, then the cause. Only the failure for the session reads the cause, so a failed open
        /// has its words whatever the cause is.
        /// </summary>
        public static string Body(ModuleFailureDialogKind kind, ModuleStartFailureCause cause, string displayName)
        {
            if (displayName == null) throw new ArgumentNullException(nameof(displayName));
            switch (kind)
            {
                case ModuleFailureDialogKind.StartFailed:
                    return CauseSentence(cause) + "Restart Excel. If this keeps happening, reinstall " + Identity.Product + ".";
                case ModuleFailureDialogKind.OpenFailed:
                    return "Select " + displayName + " to try again. If this keeps happening, restart Excel.";
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind), kind, "A module failure has no body for this kind.");
            }
        }

        /// <summary>
        /// The cause's sentence for the failure for the session, ending in one space; empty for
        /// <see cref="ModuleStartFailureCause.Other"/>. A cause outside the enum throws
        /// <see cref="ArgumentOutOfRangeException"/>.
        /// </summary>
        private static string CauseSentence(ModuleStartFailureCause cause)
        {
            switch (cause)
            {
                case ModuleStartFailureCause.FilesMissingOrDamaged: return "Some of its files are missing or damaged. ";
                case ModuleStartFailureCause.FilesOfAnotherVersion: return "Its files don't match this version of " + Identity.Product + ". ";
                case ModuleStartFailureCause.Other: return string.Empty;
                default: throw new ArgumentOutOfRangeException(nameof(cause), cause, "A module failure names no such cause.");
            }
        }
    }
}
