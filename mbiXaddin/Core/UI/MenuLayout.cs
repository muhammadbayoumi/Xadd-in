/* ========================================================================================================
 * FILE: MenuLayout.cs
 * NAMESPACE: mbiXaddin.Core.UI
 * --------------------------------------------------------------------------------------------------------
 * How a data-driven ribbon menu is DRAWN, as opposed to what its items DO.
 *
 * WHY THIS IS A SEPARATE AXIS FROM ACTION_CLASS. ACTION_CLASS answers "what happens when this is
 * clicked" — Export, Download, Stream, Library, ExportTree. Shape is an independent question: a library
 * and an export tree may want the same shape for different actions, and one action may want different
 * shapes in different menus. Folding shape into ACTION_CLASS would multiply its values by the number of
 * shapes, in the column that was just unified because three spellings of one action made every query
 * over it a trap.
 *
 * WHY IT IS PARSED, NOT A [JsonConverter] ENUM PROPERTY. A sheet value reaches the renderer in two hops:
 * sheet -> entity (TsvParser, which does honour StringEnumConverter) and then SQLite -> entity
 * (RibbonControlService.ParseRow, which is hand-written and reads every column as a string). A converter
 * would be silently bypassed on the second hop — the one that actually feeds the ribbon. So the column
 * is a string end to end and is parsed at the point of use, here, once.
 *
 * PLATFORM NOTE, established by reflection over the shipped VSTO assemblies and confirmed live:
 * `RibbonMenu.ItemSize` routes to SetStaticValue and throws once the ribbon has registered the designer
 * tree, and `itemSize` is emitted as a literal XML attribute with no `getItemSize` callback in existence
 * — so Invalidate() can never make Office re-read it. A DESIGNER-declared menu therefore cannot become
 * Tiles at runtime; a menu this code creates itself can, because its Dynamic parent leaves it unfrozen.
 * Structure (nesting, headers, footer) is free on every menu; only the tile size carries that caveat.
 * ======================================================================================================== */

using System;

namespace mbiXaddin.Core.UI
{
    /// <summary>The shapes a dynamic menu can be drawn in. Values are the strings authors type in the sheet.</summary>
    public enum MenuLayout
    {
        /// <summary>
        /// Today's behaviour and the default: each group level becomes a sub-menu you click into, with a
        /// folder icon, and a count footer at the end. The only shape that survives an arbitrarily deep
        /// tree without the labels growing.
        /// </summary>
        Nested = 0,

        /// <summary>
        /// One flat list. Group levels become titled separators carrying the full path, so depth is read
        /// rather than clicked. Regular icons, count footer kept.
        /// </summary>
        Grouped = 1,

        /// <summary>
        /// <see cref="Grouped"/> with 32px icons and no footer — Excel's Data Types look. Needs the menu
        /// to carry ItemSize=Large; see the platform note above.
        /// </summary>
        Tiles = 2,

        /// <summary>
        /// One flat list with the grouping dropped entirely. For a short set where the group names say
        /// nothing the leaf labels do not already say.
        /// </summary>
        Flat = 3
    }

    /// <summary>
    /// Turns a sheet cell into a <see cref="MenuLayout"/>. Pure, so the whole truth table is testable.
    /// </summary>
    public static class MenuLayoutParser
    {
        /// <summary>What an unset cell means: exactly what the add-in did before this column existed.</summary>
        public const MenuLayout Default = MenuLayout.Nested;

        /// <summary>
        /// Parses a cell, never throwing.
        /// </summary>
        /// <param name="unrecognised">
        /// True only when the cell had CONTENT that did not resolve. A BLANK cell is not a defect — it
        /// means "no opinion, use the default" — and flagging it would fire a warning on every row in
        /// the sheet. Same distinction LicenseProfileMapper draws for a missing plan.
        /// </param>
        public static MenuLayout Parse(string raw, out bool unrecognised)
        {
            unrecognised = false;

            if (string.IsNullOrWhiteSpace(raw)) return Default;

            string text = raw.Trim();

            // Enum.TryParse accepts NUMERIC strings, and IsDefined does not save us from them: "2" is a
            // defined value, so it would resolve to Tiles. That is not a spelling anybody means to type
            // in a sheet — it is far likelier a stray number or a misplaced column — and honouring it
            // would silently reshape a menu on a typo. Names only; a number is always a mistake here.
            // (IsDefined is still needed for "7", which TryParse accepts as an UNDEFINED value.)
            bool numeric = true;
            foreach (char c in text) if (!char.IsDigit(c) && c != '-' && c != '+') { numeric = false; break; }

            MenuLayout parsed = Default;
            bool resolved = !numeric
                            && Enum.TryParse(text, ignoreCase: true, result: out parsed)
                            && Enum.IsDefined(typeof(MenuLayout), parsed);

            if (resolved) return parsed;

            unrecognised = true;
            return Default;
        }

        /// <summary>Every valid spelling, for the warning a misconfigured author is shown.</summary>
        public static string ValidValues => string.Join(", ", Enum.GetNames(typeof(MenuLayout)));

        /// <summary>Does this layout draw one flat list instead of nested sub-menus?</summary>
        public static bool IsFlattened(MenuLayout layout) => layout != MenuLayout.Nested;

        /// <summary>Does this layout title its group levels? False for <see cref="MenuLayout.Flat"/>.</summary>
        public static bool ShowsGroupHeaders(MenuLayout layout)
            => layout == MenuLayout.Grouped || layout == MenuLayout.Tiles;

        /// <summary>Does this layout use 32px item icons?</summary>
        public static bool UsesLargeIcons(MenuLayout layout) => layout == MenuLayout.Tiles;

        /// <summary>
        /// Does this layout keep the "N documents" footer? Dropped for tiles, where it would render as
        /// one more tile and read as another document rather than a status line.
        /// </summary>
        public static bool ShowsFooter(MenuLayout layout) => layout != MenuLayout.Tiles;
    }
}
