// ModuleSession.cs: the host's sole caller into PlatformBridge/ModuleBridge (design 2.4.2 rules L5/L7, 2.6.2), and the
// dialog family's way onto the mbi window's card (#995 part 2a: DialogHelper may not name a bridge type, guard G1c).
// Static class under UI/Modules, never registered in AddinServices. Holds the session's ModuleActivations, so
// StartupAudit (G1a) knows which assemblies are expected and ShutdownIfActivated (L7) never loads mbi.platform
// when no module was ever pressed.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Forms;
using mbiXaddin.Core.Modules;
using mbiXaddin.PlatformBridge;

namespace mbiXaddin.UI.Modules
{
    /// <summary>
    /// Tracks module activations for the current Excel session and dispatches open/shutdown calls to
    /// <see cref="ModuleBridge"/> without loading <c>mbi.platform</c> before a module is pressed.
    /// </summary>
    public static class ModuleSession
    {
        private static readonly ModuleActivations Activations = new ModuleActivations();

        /// <summary>Whether any module has been activated in this session.</summary>
        public static bool HasActivations
        {
            get
            {
                return Activations.HasActivations;
            }
        }

        /// <summary>Snapshot of the module ids activated so far this session, read by the start-up audit (G1a).</summary>
        public static IReadOnlyCollection<string> ActivatedIds
        {
            get
            {
                return Activations.ActivatedIds;
            }
        }

        /// <summary>Records the activation and opens the module through <see cref="ModuleBridge"/>.</summary>
        public static Task<bool> OpenAsync(string moduleId, string commandId, IntPtr ownerWindow)
        {
            if (string.IsNullOrEmpty(moduleId)) throw new ArgumentException("A module id is required.", nameof(moduleId));
            if (string.IsNullOrEmpty(commandId)) throw new ArgumentException("A command id is required.", nameof(commandId));

            Activations.Record(moduleId);

            return ModuleBridge.OpenAsync(moduleId, commandId, ownerWindow);
        }

        /// <summary>
        /// Whether a dialog has reached the mbi window's card this session, which loads mbi.platform and the window core
        /// with no module pressed; the start-up audit (G1a) then expects them (#1588 gate, performance SHOULD-1).
        /// </summary>
        public static bool PlatformLoadedForDialogs { get; private set; }

        /// <summary>
        /// A message from the ribbon on the mbi window's card, owned by <paramref name="owner"/> (#995 part 2a); None when
        /// the card does not map <paramref name="buttons"/> and Windows' own box is shown instead. Loads mbi.platform.
        /// </summary>
        public static DialogResult ShowCard(IWin32Window owner, string title, string message, MessageBoxButtons buttons)
        {
            PlatformLoadedForDialogs = true;
            return ModuleBridge.ShowCard(owner, title, message, buttons);
        }

        /// <summary>A confirm on the card, owned by <paramref name="owner"/>: true when the action was chosen.</summary>
        public static bool ConfirmOnCard(IWin32Window owner, string title, string message, string confirmLabel, bool destructive)
        {
            PlatformLoadedForDialogs = true;
            return ModuleBridge.ConfirmOnCard(owner, title, message, confirmLabel, destructive);
        }

        /// <summary>The DPI-free part of the card's label check; throws ArgumentException when it refuses the label.</summary>
        public static void CheckCardLabelWords(string confirmLabel)
        {
            PlatformLoadedForDialogs = true;
            ModuleBridge.CheckCardLabelWords(confirmLabel);
        }

        /// <summary>The card's whole label check at the real DPI of <paramref name="owner"/> (the one decider).</summary>
        public static void CheckCardLabelAt(string confirmLabel, IWin32Window owner)
        {
            PlatformLoadedForDialogs = true;
            ModuleBridge.CheckCardLabelAt(confirmLabel, owner);
        }

        /// <summary>
        /// Opens the web window on the workbook in front, in a Developer build (#2029): null when it is open, and else why it is
        /// not, in words for the user. It shows RebarX's sheets, so the press counts as RebarX's: the start-up audit expects its
        /// assemblies, and Excel's exit closes the window.
        /// </summary>
        public static string OpenWebWindow(IntPtr excelWindow)
        {
            Activations.Record(ModuleCatalog.RebarX.Id);
            return ModuleBridge.OpenWebWindow(excelWindow);
        }

        /// <summary>
        /// Stops every activated module during shutdown, with the reason given, or
        /// <see cref="ModuleActivations.ExcelShutdown"/> when it is null or empty. Does nothing (and never touches
        /// <see cref="ModuleBridge"/>) when no module was activated this session (rule L7).
        /// </summary>
        public static void ShutdownIfActivated(string reasonCode = null)
        {
            if (!Activations.HasActivations) return;
            ModuleBridge.ShutdownAll(ModuleActivations.ShutdownReason(reasonCode));
        }
    }
}
