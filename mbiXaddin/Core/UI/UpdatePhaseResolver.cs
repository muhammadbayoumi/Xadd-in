// UpdatePhaseResolver.cs — pure snapshot→phase ladder for the Update ribbon button (review 13A).
// UpdateCommand.RefreshUi previously inlined this priority ladder behind a live RibbonButton, so it
// was untestable. Extracted here (System-only + the two linkable enums) so the ORDER of the ladder is
// unit-tested. Returns an UpdateButtonPhase; UpdateButtonView.From then maps that to label/tooltip.

using mbiXaddin.Core; // UpdateStatus (linkable — lives in Core/Updates/UpdateStatus.cs)

namespace mbiXaddin.Core.UI
{
    /// <summary>Resolves the coarse Update-button phase from the relevant snapshot fields.</summary>
    public static class UpdatePhaseResolver
    {
        /// <summary>
        /// Priority ladder: Installing &gt; Synchronizing (not-ready or checking) &gt; RestartRequired &gt;
        /// Offline &gt; Error &gt; UpdateAvailable/Critical &gt; UpToDate &gt; NotChecked. Order matters —
        /// e.g. an in-progress install must win over an offline connection.
        /// </summary>
        public static UpdateButtonPhase Resolve(UpdateStatus updateState, bool isUpdateReady, bool isOnline, bool isUpdateRequired)
        {
            if (updateState == UpdateStatus.Installing)
                return UpdateButtonPhase.Installing;
            if (!isUpdateReady || updateState == UpdateStatus.Checking)
                return UpdateButtonPhase.Synchronizing;
            if (updateState == UpdateStatus.RestartRequired)
                return UpdateButtonPhase.RestartRequired;
            if (!isOnline)
                return UpdateButtonPhase.Offline;
            if (updateState == UpdateStatus.Error)
                return UpdateButtonPhase.Error;
            if (updateState == UpdateStatus.UpdateAvailable)
                return isUpdateRequired ? UpdateButtonPhase.CriticalUpdate : UpdateButtonPhase.UpdateAvailable;
            if (updateState == UpdateStatus.UpToDate)
                return UpdateButtonPhase.UpToDate;
            return UpdateButtonPhase.NotChecked;
        }
    }
}
