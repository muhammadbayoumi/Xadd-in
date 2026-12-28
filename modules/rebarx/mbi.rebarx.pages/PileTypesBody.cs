using System;
using System.Collections.Generic;
using mbi.platform.editing;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.window.core;
using mbi.rebarx.ui.results;
using mbi.window.pages;

namespace mbi.rebarx.pages
{
    /// <summary>Pile types with the current defaults and counts, and results read whenever the cells are shown.</summary>
    internal static class PileTypesBody
    {
        internal static TablesBody Of(Func<TableSchema, ReadResult> read, RebarXResults results)
        {
            var types = RebarXTables.PileTypes;
            var found = read(types);
            var settings = read(RebarXTables.Settings);
            var piles = read(RebarXTables.Piles);
            return new TablesBody(new TablePart(types)
                .WithWords(RebarXWords.Of(PileTables.Types))
                .WithNoRows(found.Found ? null : RebarXWords.Unread(types, found))
                .WithFallbacks(RebarXDerived.TypeFallbacks(settings.Found ? settings.Snapshot : null, piles.Found ? piles.Snapshot : null))
                .WithDerived(results.TypeColumns(types))
                .WithRefusalWords(KeyFaults.Refused)
                .WithFaultsInFindings()
                .WithAddCopyingLast()
                .WithRowsBeside(copy => CageZones.CopyZones(read, Source(copy), Name(copy))));
        }

        private static readonly string Type = RebarXTables.HeaderOf(PileTables.Types, PileTables.Type);
        private static string Source(RowCopied copy) => copy.Source == null ? null : PileInput.MarkOf(copy.Source[Type]);
        private static string Name(RowCopied copy) => PileInput.MarkOf(copy.Values[Type]);

        internal static Func<RowCopied, IReadOnlyList<RowBeside>> Announcing(TablePart part, Func<WindowPage> page, Action redraw)
        {
            return copy =>
            {
                var rows = part.RowsBeside(copy);
                string words = rows.Count == 0 ? null : RebarXWords.CopiedZones(Name(copy), Source(copy));
                copy.Written += () =>
                {
                    var types = page();
                    if (types == null) return;
                    if (words != null) types.Show(new PageBanner(RebarXWords.CopiedZonesId, words, BannerKind.Info));
                    else if (!types.Close(RebarXWords.CopiedZonesId)) return;
                    redraw();
                };
                return rows;
            };
        }
    }
}
