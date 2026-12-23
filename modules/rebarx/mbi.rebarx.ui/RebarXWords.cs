using System;
using System.Collections.Generic;
using mbi.rebarx.core;

namespace mbi.rebarx.ui
{
    /// <summary>
    /// The words RebarX's window takes data with (#1277 part 3, #1285): each keyed table's empty state and its Add button,
    /// the owner's table (option 1, #1277 -7902415745), and the one-time notice after the window's first write (Q3, #1277
    /// -7902987302). One place, so the tables still to come (Parties, Revisions, References: #1264) each add one line.
    /// </summary>
    internal static class RebarXWords
    {
        /// <summary>A keyed table's words: what its empty state says, and its Add button.</summary>
        internal sealed class TableWords
        {
            internal TableWords(string empty, string add, string newRow)
            {
                Empty = empty;
                Add = add;
                NewRow = newRow;
            }

            /// <summary>What the table says while it holds no row.</summary>
            internal string Empty { get; }

            /// <summary>The Add button above the table, and the empty state's action.</summary>
            internal string Add { get; }

            /// <summary>The grey words on the row a new one is typed in, as concept v26's "New pile" (#1698 -7980693728).</summary>
            internal string NewRow { get; }
        }

        // By table id. Settings, one row shown as its record, has no Add (#1285 rule 8).
        private static readonly Dictionary<string, TableWords> Tables = new Dictionary<string, TableWords>(StringComparer.Ordinal)
        {
            [PileTables.Types] = new TableWords("No pile types yet.", "Add pile type", "New pile type"),
            [PileTables.Longitudinal] = new TableWords("No longitudinal zones yet.", "Add zone", "New zone"),
            [PileTables.Spiral] = new TableWords("No spiral zones yet.", "Add zone", "New zone"),
            [PileTables.Rings] = new TableWords("No ring zones yet.", "Add zone", "New zone"),
            [PileTables.Piles] = new TableWords("No piles yet.", "Add pile", "New pile"),
            [PileTables.Caps] = new TableWords("No pile caps yet.", "Add pile cap", "New pile cap"),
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
        internal static TableWords Of(string tableId)
        {
            TableWords words;
            return tableId != null && Tables.TryGetValue(tableId, out words) ? words : null;
        }

        /// <summary>The id of a table's Add action, in its empty state.</summary>
        internal static string AddActionId(string tableId) => "rebarx.add." + tableId;

        /// <summary>The banner after the window's first write in a workbook (Q3), its words and its one action.</summary>
        internal const string UndoNoticeId = "rebarx.undo-notice";

        internal const string UndoNoticeText = "Changes made here are undone with Ctrl+Z in this window; Excel's own undo list is cleared.";

        internal const string UndoNoticeCloseId = "rebarx.undo-notice.got-it";

        internal const string UndoNoticeCloseText = "Got it";

        /// <summary>What Cage's page says under «No pile types yet.» (#1885).</summary>
        internal const string CageEmptyDetail = "Cage holds the bars of a pile type, so a type comes first.";

        internal const string CageEmptyActionId = "rebarx.cage.add-type";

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
