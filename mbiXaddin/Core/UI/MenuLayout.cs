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
    /// <summary>
    /// The shapes a dynamic menu can be drawn in. Values are the strings authors type in the sheet.
    ///
    /// TWO INDEPENDENT AXES, spelled as one word. STRUCTURE answers how deep the menu is — click into
    /// folders (Nested), read the path off separators (Grouped), or drop the grouping (Flat). SIZE
    /// answers how big each row is drawn. They do not constrain each other, so every structure exists
    /// at both sizes and the suffix says which.
    ///
    /// The first version folded them together: `Tiles` meant "Grouped, but large", and there was no way
    /// to ask for a large nested menu or a large flat one at all. That is the same mistake ACTION_CLASS
    /// made with three spellings of one action — a value that answers two questions cannot answer either
    /// of them cleanly, and the missing combinations are invisible until someone wants one.
    ///
    /// Kept as ONE column rather than two: an author types one word per menu, `Enum.TryParse` validates
    /// it, and a misspelling is caught in one place. A second SIZE column would double the cells to
    /// fill and make "large" legal on rows that draw no menu at all.
    /// </summary>
    public enum MenuLayout
    {
        /// <summary>
        /// The default and the behaviour that predates this column: each group level becomes a sub-menu
        /// you click into, with a folder icon, and a count footer at the end. The only shape that
        /// survives an arbitrarily deep tree without the labels growing.
        /// </summary>
        Nested = 0,

        /// <summary>
        /// One flat list. Group levels become titled separators carrying the full path, so depth is read
        /// rather than clicked. Count footer kept.
        /// </summary>
        Grouped = 1,

        /// <summary>
        /// <see cref="Grouped"/> at 32px — Excel's Data Types look. Needs the menu to carry
        /// ItemSize=Large; see the platform note above.
        /// </summary>
        GroupedLarge = 2,

        /// <summary>
        /// The spelling this value shipped under, when large meant grouped and nothing else. A live
        /// sheet still holds it, and a cell that worked yesterday must not become an unrecognised value
        /// today. Same underlying value, so it parses; <see cref="GroupedLarge"/> is declared first so
        /// logs report the canonical name.
        /// </summary>
        Tiles = GroupedLarge,

        /// <summary>
        /// One flat list with the grouping dropped entirely. For a short set where the group names say
        /// nothing the leaf labels do not already say.
        /// </summary>
        Flat = 3,

        /// <summary><see cref="Flat"/> at 32px.</summary>
        FlatLarge = 4,

        /// <summary>
        /// <see cref="Nested"/> at 32px. Folders and leaves alike are drawn as tiles, and the size
        /// carries down into every sub-menu — a tree that changed size halfway down would read as a
        /// rendering fault rather than a choice.
        /// </summary>
        NestedLarge = 5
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
        public static bool IsFlattened(MenuLayout layout)
            => layout != MenuLayout.Nested && layout != MenuLayout.NestedLarge;

        /// <summary>
        /// Does this layout title its group levels? Only the Grouped pair. Nested does not need titles
        /// (the sub-menu label IS the title) and Flat is defined by not having them.
        /// </summary>
        public static bool ShowsGroupHeaders(MenuLayout layout)
            => layout == MenuLayout.Grouped || layout == MenuLayout.GroupedLarge;

        /// <summary>
        /// Does this layout use 32px item icons? The SIZE axis, and the only question the renderers
        /// should ask about size — listing the Large values anywhere else would mean a new one has to
        /// be remembered in two places.
        /// </summary>
        public static bool UsesLargeIcons(MenuLayout layout)
            => layout == MenuLayout.GroupedLarge
            || layout == MenuLayout.FlatLarge
            || layout == MenuLayout.NestedLarge;

        /// <summary>
        /// Does this layout keep the "N documents" footer? Dropped at large size, where it renders as
        /// one more tile and reads as another document rather than a status line. That was the rule for
        /// Tiles and it follows the SIZE axis, not the structure — so it holds for all three Large
        /// shapes without anyone having to decide it again.
        /// </summary>
        public static bool ShowsFooter(MenuLayout layout) => !UsesLargeIcons(layout);

        /// <summary>
        /// The same structure at regular size. Used when a menu asks for tiles and the platform refuses
        /// — the structure the author chose is still honoured, only the size is given up.
        ///
        /// Before this existed every refusal fell back to Grouped, which silently reshaped a NestedLarge
        /// or FlatLarge menu into something the author never asked for: a size problem answered by
        /// changing the structure.
        /// </summary>
        public static MenuLayout WithoutLargeIcons(MenuLayout layout)
        {
            switch (layout)
            {
                case MenuLayout.GroupedLarge: return MenuLayout.Grouped;
                case MenuLayout.FlatLarge: return MenuLayout.Flat;
                case MenuLayout.NestedLarge: return MenuLayout.Nested;
                default: return layout;
            }
        }

        /// <summary>
        /// The same structure at large size. Used when a sub-menu inherits its parent's size: the row
        /// keeps its own say over the structure, and only the size comes down from above.
        /// </summary>
        public static MenuLayout WithLargeIcons(MenuLayout layout)
        {
            switch (layout)
            {
                case MenuLayout.Grouped: return MenuLayout.GroupedLarge;
                case MenuLayout.Flat: return MenuLayout.FlatLarge;
                case MenuLayout.Nested: return MenuLayout.NestedLarge;
                default: return layout;
            }
        }
    }
}
