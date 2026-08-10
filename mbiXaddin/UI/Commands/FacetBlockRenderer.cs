/* ========================================================================================================
 * FILE: FacetBlockRenderer.cs
 * NAMESPACE: mbiXaddin.UI.Commands
 * --------------------------------------------------------------------------------------------------------
 * Draws the tick block that a MENU_FACET column produces, for BOTH menu builders.
 *
 * Shared rather than duplicated because the half that matters is not the checkboxes — it is the line
 * above them. A filtered menu that does not announce itself reads as the whole set, which is the one
 * thing it is not; the export tree already applies that rule to its own row cap and says so in its own
 * words. Two copies of that line is two places for one of them to be dropped.
 *
 * The VSTO half lives here and the decision half lives in Core/UI/MenuFacets.cs, so everything that can
 * make a document disappear is unit-tested and only the drawing is not.
 * ======================================================================================================== */

using mbiXaddin.Core.Logging;
using mbiXaddin.Core.UI;
using Microsoft.Office.Tools.Ribbon;
using System;

namespace mbiXaddin.UI.Commands
{
    internal static class FacetBlockRenderer
    {
        /// <summary>
        /// Writes the status line, one checkbox per switchable value, and a separator.
        ///
        /// ORDER IS NOT COSMETIC. "Showing 50 of 63" goes FIRST — above the switches and above
        /// everything it qualifies. A menu scrolls, and a notice under 63 buttons is a notice nobody
        /// reads. It is the whole mitigation for the one bug this feature makes possible: a document
        /// that exists, is licensed, downloads fine, and is simply absent from the menu.
        /// </summary>
        /// <param name="onToggle">
        /// Receives the facet KEY, not the label: two facet columns may carry the same value, and a
        /// label is a display string that a rename would quietly repoint at the wrong switch.
        /// Null disables the boxes rather than drawing switches that cannot switch.
        /// </param>
        public static void Draw(
            RibbonMenu menu,
            RibbonFactory factory,
            FacetView facets,
            Action<string> onToggle,
            ILoggerService logger,
            string entityKey,
            string source)
        {
            if (menu == null || factory == null || facets == null || facets.Options.Count == 0) return;

            if (facets.IsFiltered)
                AddNotice(menu, factory,
                    $"Showing {facets.ShownRows} of {facets.TotalRows} — tick everything to see them all");

            foreach (var option in facets.Options)
            {
                var box = factory.CreateRibbonCheckBox();
                box.Label = $"{option.Value} ({option.Count})";
                box.Checked = !option.Hidden;

                // "reopen the menu" is stated, not hidden: clicking any item closes an Office menu, and
                // the content is rebuilt on the next open. Leaving that unsaid would make a working
                // switch look like one that did nothing.
                box.ScreenTip = RibbonText.Clamp(option.Hidden
                    ? $"Hidden. Tick to bring back {option.Count} row(s) — reopen the menu to see them."
                    : $"Showing {option.Count} row(s). Untick to hide them — reopen the menu to apply.");

                string key = option.Key;

                if (onToggle != null) box.Click += (s, e) => onToggle(key);
                else box.Enabled = false;

                menu.Items.Add(box);
            }

            menu.Items.Add(factory.CreateRibbonSeparator());

            logger?.LogDebug(
                $"'{entityKey}': {facets.Options.Count} facet switch(es), " +
                $"{facets.TotalRows - facets.ShownRows} of {facets.TotalRows} row(s) hidden.", source);
        }

        /// <summary>
        /// A disabled button, matching how both builders already render a non-actionable line. Not a
        /// separator title: a separator is decoration Office may lay out quietly, and this line has to
        /// read as a statement about the menu's contents.
        /// </summary>
        private static void AddNotice(RibbonMenu menu, RibbonFactory factory, string text)
        {
            var item = factory.CreateRibbonButton();
            item.Label = text;
            item.Enabled = false;
            menu.Items.Add(item);
        }
    }
}
