/* ========================================================================================================
 * FILE: BootPresentation.cs
 * NAMESPACE: mbiXaddin.Core.UI
 * --------------------------------------------------------------------------------------------------------
 * What the ribbon shows on a FIRST run, before any icon has arrived.
 *
 * THE PROBLEM. A fresh install ships no icons: the manifest and all 63 files are downloaded on first
 * launch. Until they land, every control is drawn with Office's blank placeholder — 5-15 s on a healthy
 * machine, 15-40 s on a slow one. It does not look like an add-in that is loading. It looks like an
 * add-in that is broken, which is exactly what one user reported.
 *
 * THE DECISION. Show ONE control that says what is happening, and hide the rest until there is something
 * worth showing. A deliberate "starting up" reads as working; a full ribbon of blank squares does not.
 *
 * THE PART THAT MATTERS. Hiding is trivial; coming BACK is what makes it safe. A corporate proxy that
 * blocks the icon repository, a 404, a pipeline that dies before setting any state — each could leave a
 * user with an empty ribbon and no explanation, which is worse than the blank icons this replaces. So
 * there are two independent exits and neither depends on the icon lane succeeding:
 *
 *   1. Any TERMINAL state reveals — including Error. Failure is an outcome, not a reason to stay hidden.
 *   2. A time backstop reveals anyway, for when no state is ever reported at all.
 *
 * Pure and total, so both exits are provable without a ribbon: see BootPresentationTests.
 * ======================================================================================================== */

using System;

namespace mbiXaddin.Core.UI
{
    public static class BootPresentation
    {
        /// <summary>
        /// The longest the ribbon may stay reduced with no word from the icon lane. Deliberately short:
        /// the reduced ribbon is a promise that something is happening, and a promise nobody keeps is
        /// worse than the mess it replaced. Long enough to cover a normal first sync on a slow machine.
        /// </summary>
        public static readonly TimeSpan RevealBackstop = TimeSpan.FromSeconds(30);

        // NOTE: there is deliberately no label API here. The icon button's label has exactly one author,
        // IconButtonView.From, and a second one living in this class would be the same two-definitions
        // defect that Issue 7 was about — an identity with two owners that drift apart. What this class
        // needed from that authority was only that it stop saying "Offline" before anyone had looked;
        // that is fixed at the source, in IconButtonView, and asserted there.

        /// <summary>
        /// True when the ribbon should start reduced — i.e. this machine has NO icon set at all yet.
        /// </summary>
        /// <param name="hasLocalIconSet">
        /// Whether a local icon manifest with entries exists. NOT "are the icons rendered yet".
        ///
        /// <para>
        /// That distinction is the whole correctness of this feature, and the first version got it
        /// wrong. Rendering finishes in the background AFTER the ribbon loads — the log says
        /// "Icons not pre-rendered yet" on every single session, warm or cold — so keying on readiness
        /// hid the entire ribbon on EVERY launch instead of only the first. An add-in whose ribbon
        /// vanishes on every start is indistinguishable from one that failed to install.
        /// </para>
        /// <para>
        /// Having a manifest is the honest test for "there is nothing to show yet": on a fresh install
        /// there is no manifest and no files, and on every later launch both are on disk before the
        /// ribbon's Load handler runs. If the race is ever lost, the cost is bounded — the first icon
        /// state event or the backstop reveals within seconds.
        /// </para>
        /// </summary>
        public static bool ShouldHideUntilReady(bool hasLocalIconSet) => !hasLocalIconSet;

        /// <summary>
        /// True when the full ribbon must come back. Either exit is sufficient.
        /// </summary>
        /// <param name="sinceHidden">
        /// Time since the ribbon was reduced. The backstop is checked FIRST so that a lane which never
        /// reports — the case that would otherwise brick the session — cannot keep the ribbon hidden by
        /// simply staying silent.
        /// </param>
        public static bool ShouldReveal(IconSyncStatus state, TimeSpan sinceHidden)
        {
            if (sinceHidden >= RevealBackstop) return true;

            switch (state)
            {
                // Every terminal outcome, success or not. Error reveals precisely because a user whose
                // icons cannot download still needs the rest of the add-in.
                case IconSyncStatus.Succeeded:
                case IconSyncStatus.UpToDate:
                case IconSyncStatus.Cached:
                case IconSyncStatus.Error:
                    return true;

                // Still working — Idle included, which at this point means "the lane has not started".
                default:
                    return false;
            }
        }

    }
}
