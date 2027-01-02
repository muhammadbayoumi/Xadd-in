using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.window;
using mbi.rebarx.ui;
using mbi.window.pages;

namespace mbi.rebarx.pages
{
    internal static class RebarXHelp
    {
        // The words of every column are Help's alone (#2959): Properties shows the values of a row, nothing more.
        private static FactSection EveryColumn(TablePart part, string header, out string selected, GuideSketch[] sketches = null)
        {
            selected = null;
            var columns = new List<(string Header, string Words)>();
            if (part != null)
            {
                foreach (var column in part.Schema.Columns)
                {
                    string words = Words(part.Schema, column.Header);
                    if (words != null) columns.Add((column.Header, words));
                    foreach (var derived in part.Derived.Where(d => StringComparer.OrdinalIgnoreCase.Equals(d.After, column.Header)))
                        if (!string.IsNullOrWhiteSpace(derived.Description)) columns.Add((derived.Header, derived.Description));
                }
            }

            if (columns.Count == 0) return null;
            int current = columns.FindIndex(c => StringComparer.OrdinalIgnoreCase.Equals(c.Header, header));
            if (current < 0) current = 0;
            selected = columns[current].Header;
            var cells = new TableCells(part, NumberFormatInfo.InvariantInfo);
            var all = columns.Select((c, i) => new Fact(cells.HeaderText(c.Header), c.Words, i == current));
            return new FactSection("Every column", all, look: FactsLook.Words, sketches: sketches);
        }

        internal static FactsBody Of(TablePart part, string header, TableSnapshot table = null, RowSnapshot row = null)
        {
            var all = EveryColumn(part, header, out var selected, Guides(part?.Schema, table, row));
            if (all == null)
                return new FactsBody("Help", new FactSection[0],
                    "Open Pile types, Cage, Piles, Pile caps or Title block to read about its columns.", FactsLook.Words);

            var current = all.Facts.Single(f => f.Current);
            var card = new Fact(current.Name, current.Value);
            return new FactsBody("About · " + selected, new[]
            {
                new FactSection(null, new[] { card }, card: true), all
            }, look: FactsLook.Words);
        }

        private static GuideSketch[] Guides(TableSchema schema, TableSnapshot table, RowSnapshot row)
        {
            if (schema == null) return null;
            var numbers = NumberFormatInfo.CurrentInfo;
            if (schema == RebarXTables.Piles) return PileGuide.Of(row, numbers, table?.Problems);
            var guide = new GuideRow(schema.TableId, row, numbers, table?.Problems);
            if (schema == RebarXTables.PileTypes) return PileTypeGuide.Of(guide);
            if (schema == RebarXTables.PileCaps) return PileCapGuide.Of(guide);
            return CageZones.IsZoneTable(schema) ? ZoneGuide.Of(schema, guide, table, row) : null;
        }

        // Some inputs are absent in release builds, so look up only the headers the part actually has.
        private static string Words(TableSchema schema, string header)
        {
            if (schema == RebarXTables.PileTypes)
            {
                switch (header)
                {
                    case "Type": return "The type's mark. It starts every bar mark, such as P1-04.";
                    case "Diameter": return "The pile's diameter.";
                    case "Cover": return "The clear cover from the pile's face to the cage. Left blank, it is the Cover in Settings.";
                    case "Cage length": return "The cage's length, from its top at the cut-off down.";
                    case "Pile count": return "Counted from Piles when the type has rows there, else the number typed here. The schedule multiplies by it.";
                    case "Bottom cover": return "The clear cover from the cage's bottom to the toe. Left blank, it is the Bottom cover in Settings.";
                    case "CSL tube count": return "How many CSL tubes the cage has, 0 for none. Left blank, it follows the Diameter.";
                    case "Test pile": return "Yes marks a type whose piles are test piles.";
                }
            }
            if (CageZones.IsZoneTable(schema))
            {
                switch (header)
                {
                    case "Type": return "A mark from Pile types.";
                    case "No.": return "The zone's number, counted from the top of the cage.";
                    case "Length": return "The zone's length. It is the only depth typed: From–to follows from the lengths above it.";
                }
            }
            if (schema == RebarXTables.LongitudinalZones)
            {
                switch (header)
                {
                    case "Count": return "How many longitudinal bars run in the zone, bundled or not.";
                    case "Bar": return "The bar diameter. A change between zones is lapped as Settings says.";
                    case "Bars per bundle": return "2 or 3 where bars stand side by side in bundles. Left blank, single bars.";
                    case "Raise lap by": return "Raises the lap at this zone's end, where the bar size changes. Enter up to the whole lap. Leave blank to use Settings.";
                }
            }
            if (schema == RebarXTables.SpiralZones)
            {
                switch (header)
                {
                    case "Bar": return "The spiral bar's diameter.";
                    case "Pitch": return "The height of one turn.";
                }
            }
            if (schema == RebarXTables.RingZones)
            {
                switch (header)
                {
                    case "Bar": return "The ring bar's diameter.";
                    case "Spacing": return "The distance between rings.";
                }
            }
            if (schema == RebarXTables.Piles)
            {
                switch (header)
                {
                    case "Pile": return "The pile's own mark, as on the setting-out plan. Each pile has one row, and no two rows share a mark.";
                    case "Type": return "A mark from Pile types. It gives the pile its diameter, cage and bars; each row counts as one pile of that type.";
                    case "Easting": return "The pile centre's easting on the project grid. The site plan uses it.";
                    case "Northing": return "The pile centre's northing on the project grid. The site plan uses it.";
                    case "Cut-off": return "The level where the pile is cut. The cage starts here.";
                    case "Toe": return "The level of the pile's bottom. With Cut-off it checks the cage length.";
                    case "Platform": return "The level of the working platform. Left blank, none.";
                    case "On key plan": return "Yes for each pile that the key plan shows when Key plan piles in Settings is Chosen piles.";
                    case "Cap": return "The pile cap it stands under, one of Pile caps. Left blank, none.";
                }
            }
            if (schema == RebarXTables.Parties)
            {
                switch (header)
                {
                    case "Role": return "Which party this is. Each has its own block on the sheet.";
                    case "Name": return "The party's name, as its block prints it.";
                    case "Arabic name": return "Optional. Printed under the name.";
                    case "Address": return "Optional. Printed under the names.";
                }
            }
            if (schema == RebarXTables.Revisions)
            {
                switch (header)
                {
                    case "Rev": return "The revision's number or letter.";
                    case "Date": return "The revision's date, as a date or as text.";
                    case "Description": return "What this revision changed.";
                    case "By": return "Who drew it.";
                    case "Checked": return "Who checked it.";
                    case "Approved": return "Who approved it.";
                }
            }
            if (schema == RebarXTables.References)
            {
                switch (header)
                {
                    case "Type": return "What kind of document it is, such as GENERAL ARRANGEMENT.";
                    case "Document no.": return "Its number, as the sheet prints it.";
                }
            }
            if (schema == RebarXTables.PileCaps)
            {
                switch (header)
                {
                    case "Cap": return "The cap's name, which Piles uses.";
                    case "Thickness": return "The cap's thickness, typed once for every pile under it.";
                }
            }
            return null;
        }
    }
}
