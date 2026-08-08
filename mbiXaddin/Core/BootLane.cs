/* ========================================================================================================
 * FILE: BootLane.cs
 * NAMESPACE: mbiXaddin.Core
 * --------------------------------------------------------------------------------------------------------
 * The independent lanes the add-in boots in, and the unit of ownership everywhere else: one button, one
 * service, one lane.
 *
 * WHY THIS IS ITS OWN FILE. It used to live in AddinState.cs, which pulls Infrastructure/Licensing usings
 * and therefore cannot be file-linked into the net8 test projects — so nothing that took a BootLane could
 * be unit-tested either. UpdateStatus was moved out of AddinState.cs for exactly this reason (see the note
 * still in that file), and IconSyncStatus lives in IconDomain.cs for the same one. This file references
 * nothing at all, so any pure decision keyed on a lane can now be linked and tested.
 * ======================================================================================================== */

namespace mbiXaddin.Core
{
    /// <summary>
    /// A background lane that boots independently of the others and owns exactly one ribbon control.
    ///
    /// The ordering matters only in that each member's position is used as a bit index by
    /// <see cref="mbiXaddin.Core.UI.UserActionTracker"/>; append new lanes at the END.
    /// </summary>
    public enum BootLane
    {
        License,
        Data,
        Update,
        Icon,
        Asset
    }
}
