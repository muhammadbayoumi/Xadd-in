using System;
using System.Collections.Generic;
using mbi.platform.editing;
using mbi.rebarx.core;
using mbi.window.pages;

namespace mbi.rebarx.ui
{
    /// <summary>
    /// The words RebarX's window takes data with (#1277 part 3, #1285): each keyed table's empty state and its Add button,
    /// the owner's table (option 1, #1277 -7902415745), and the one-time notice after the window's first write (Q3, #1277
    /// -7902987302).
    /// </summary>
    internal static class RebarXWords
    {
        internal const string CalculateAction = "rebarx.calculate";
        internal const string Calculate = "Calculate";
        internal const string InputsChanged = "Calculate \u00B7 inputs changed";
        internal const string Calculated = "Bar schedule calculated";
        internal const string OldSchedule = "The inputs changed since this schedule was calculated.";
        internal const string NoSchedule = "No bar schedule yet.";
        internal const string ScheduleDetail = "RebarX works it out from the pile types and their zones.";

        // By table id. Settings, one row shown as its record, has no Add (#1285 rule 8).
        private static readonly Dictionary<string, TablePartWords> Tables = new Dictionary<string, TablePartWords>(StringComparer.Ordinal)
        {
            [PileTables.Types] = new TablePartWords("Add pile type", "New pile type", "No pile types yet."),
            [PileTables.Longitudinal] = new TablePartWords("Add zone", "New zone", "No longitudinal zones yet."),
            [PileTables.Spiral] = new TablePartWords("Add zone", "New zone", "No spiral zones yet."),
            [PileTables.Rings] = new TablePartWords("Add zone", "New zone", "No ring zones yet."),
            [PileTables.Piles] = new TablePartWords("Add pile", "New pile",
                "No piles yet. Add one, or leave the table empty: the schedule then uses each type's typed count.", rowMarks: true),
            [PileTables.Parties] = new TablePartWords("Add party", "New party", "No parties yet."),
            [PileTables.Revisions] = new TablePartWords("Add revision", "New revision", "No revisions yet."),
            [PileTables.References] = new TablePartWords("Add reference", "New reference", "No references yet."),
            [PileTables.Caps] = new TablePartWords("Add pile cap", "New pile cap", "No pile caps yet."),
        };

        // What each zone table holds, for its words while Cage shows one pile type's zones.
        private static readonly Dictionary<string, string> Zones = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [PileTables.Longitudinal] = "longitudinal zones",
            [PileTables.Spiral] = "spiral zones",
            [PileTables.Rings] = "ring zones",
        };

        /// <summary>
        /// What a zone table says while Cage shows <paramref name="type"/>'s zones alone and the table holds none of them, such
        /// as «No longitudinal zones for P4 yet.»: the type is named, as the table may hold other types' zones (#1299 stage 5).
        /// Null for a table that is not a zone table.
        /// </summary>
        internal static string ZonesEmpty(string tableId, string type)
        {
            string zones;
            return tableId != null && type != null && Zones.TryGetValue(tableId, out zones) ? "No " + zones + " for " + type + " yet." : null;
        }

        /// <summary>The words of a keyed table, or null for a table that has none (Settings).</summary>
        internal static TablePartWords Of(string tableId)
        {
            TablePartWords words;
            return tableId != null && Tables.TryGetValue(tableId, out words) ? words : null;
        }

        /// <summary>Why a table shows no rows, in the words of its page.</summary>
        internal static string Unread(TableSchema schema, ReadResult read)
        {
            if (read.Outcome == WriteOutcome.Missing)
                return "The table " + schema.DefaultName + " is not in this workbook.";
            string busy = read.Outcome == WriteOutcome.Busy ? " while Excel was busy" : "";
            return RebarXTables.Words(schema.TableId) + " could not be read" + busy + ". Close the project, then open it again.";
        }

        /// <summary>Why the drawings failed. A missing table alone does not stop the drawing.</summary>
        internal static string Unread(Func<TableSchema, ReadResult> readOf)
        {
            foreach (TableSchema schema in RebarXTables.All)
            {
                ReadResult read = readOf(schema);
                if (!read.Found && read.Outcome != WriteOutcome.Missing) return Unread(schema, read);
            }
            return "RebarX could not draw the pile types. The log has the cause.";
        }

        /// <summary>The banner after the window's first write in a workbook (Q3), its words and its one action.</summary>
        internal const string UndoNoticeId = "rebarx.undo-notice";

        internal const string UndoNoticeText = "Changes made here are undone with Ctrl+Z in this window; Excel's own undo list is cleared.";

        internal const string UndoSaidId = "rebarx.undo-said";
        internal const string UndoSaidCloseId = "rebarx.undo-said.got-it";

        internal const string UndoNoticeCloseId = "rebarx.undo-notice.got-it";

        internal const string UndoNoticeCloseText = "Got it";

        /// <summary>What Cage's page says under «No pile types yet.» (#1885).</summary>
        internal const string CageEmptyDetail = "Cage holds the bars of a pile type, so a type comes first.";

        internal const string CageEmptyActionId = "rebarx.cage.add-type";

        internal const string OpenCageId = "rebarx.open-cage";
        internal const string OpenCage = "Open this type's cage";
        internal const string NoTypeName = "This row has no name yet.";

        internal const string CopiedZonesId = "rebarx.copied-zones";

        internal static string CopiedZones(string name, string source) =>
            name + " starts with " + source + "'s bars and zones. Change them in Cage.";

        internal const string RemovedTypesId = "rebarx.removed-types";
        internal const string GoToPiles = "Go to Piles";

        internal static string RemovedTypes(int types, string name, int piles)
        {
            if (types == 1)
                return name + " is removed. " + (piles == 1
                    ? "1 pile in Piles still uses it. Give it another type."
                    : piles + " piles in Piles still use it. Give them another type.");
            return types + " types are removed. " + (piles == 1
                ? "1 pile in Piles still uses one of them. Give it another type."
                : piles + " piles in Piles still use them. Give them other types.");
        }

        /// <summary>Pile types' banner once its first type is whole, which leads on to that type's bars in Cage (#1885).</summary>
        internal const string CageNextId = "rebarx.cage-next";

        internal static string CageNext(string type) => type + " has no bars yet. Type its zones in Cage (Ctrl+Enter).";

        internal const string CageNextActionId = "rebarx.cage-next.go";

        internal const string CageNextAction = "Go to Cage";

        /// <summary>
        /// The Warning on Cage's page where Pile types was not read, which says why Cage draws no row of pile types (#1299 part
        /// c, ruling 6). Its words are those Pile types' own page says it with under its headers (RebarXContent.Unread).
        /// </summary>
        internal const string TypesUnreadId = "rebarx.pile-types-unread";
    }
}
