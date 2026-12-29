using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform;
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
                .WithKinds()
                .WithAbout(RebarXTabs.HelpId)
                .WithWords(RebarXWords.Of(PileTables.Types))
                .WithNoRows(found.Found ? null : RebarXWords.Unread(types, found))
                .WithFallbacks(RebarXDerived.TypeFallbacks(settings.Found ? settings.Snapshot : null, piles.Found ? piles.Snapshot : null))
                .WithDerived(results.TypeColumns(types))
                .WithRefusalWords(KeyFaults.Refused)
                .WithFaultsInFindings()
                .WithAddCopyingLast()
                .WithRelatedEdits(PileTypeRenames.AddTo)
                .WithRowsBeside(copy => CageZones.CopyZones(read, Source(copy), Name(copy))));
        }

        private static readonly string Type = RebarXTables.HeaderOf(PileTables.Types, PileTables.Type);
        private static string Source(RowCopied copy) => copy.Source == null ? null : PileInput.MarkOf(copy.Source[Type]);
        private static string Name(RowCopied copy) => PileInput.MarkOf(copy.Values[Type]);

        internal sealed class RemovalBanner
        {
            private TableSnapshot _previous;
            private HashSet<string> _removed = new HashSet<string>(PileMarks.Comparer);

            internal void Check(WindowPage page, TableSnapshot types, bool written, RebarXReads core, Action<PagePlace> go)
            {
                var before = _previous;
                _previous = types;
                if (_removed.Count > 0 && !page.Banners.Any(b => b.Id == RebarXWords.RemovedTypesId)) _removed.Clear();
                if (written && types != null && before != null && types.Rows.Count < before.Rows.Count)
                {
                    string Mark(RowSnapshot row) => PileInput.MarkOf(row[Type]);
                    var now = new HashSet<string>(before.Rows.Select(Mark).Where(m => m.Length > 0), PileMarks.Comparer);
                    now.ExceptWith(types.Rows.Select(Mark));
                    // A type that no pile uses says nothing, and leaves what is said of an earlier one.
                    if (PilesOf(now, core.Current).Count > 0) _removed = now;
                }
                if (_removed.Count == 0) return;

                var read = core.Current;
                var piles = PilesOf(_removed, read);
                if (piles.Count == 0)
                {
                    _removed.Clear();
                    page.Close(RebarXWords.RemovedTypesId);
                    return;
                }

                var first = read.Input.Find(piles[0]);
                var action = new PageAction(RebarXWords.RemovedTypesId + ".go", RebarXWords.GoToPiles, null,
                    new ButtonAction(() => go(PagePlace.Of(RebarXPages.PilesPage,
                        TableEntities.Cell(first.TableId, first.Key, first.Header)))));
                page.Show(new PageBanner(RebarXWords.RemovedTypesId, RebarXWords.RemovedTypes(_removed.Count, _removed.First(), piles.Count),
                    BannerKind.Warning, new[] { action }));
            }

            // V-04 also reports zones and types that were already missing.
            private static List<SourceRef> PilesOf(HashSet<string> types, RebarXRead read) =>
                read == null || types.Count == 0 ? new List<SourceRef>() : read.Schedule.Issues
                    .Where(i => i.RuleId == PileRules.UnknownType && i.Cells[0].Table == PileTables.Piles && types.Contains(i.Data["type"]))
                    .Select(i => i.Cells[0]).ToList();
        }

        internal sealed class CopyBanner
        {
            private string _name;

            internal void Check(WindowPage page, Func<TableSchema, ReadResult> read, bool countChanged = false)
            {
                if (_name == null) return;
                bool HasType(TableSchema schema) =>
                    read(schema).Snapshot?.Rows.Any(row => CageZones.Matches(row[Type], _name)) == true;
                if (!countChanged && HasType(RebarXTables.PileTypes) && RebarXTables.All.Where(CageZones.IsZoneTable).Any(HasType)) return;
                _name = null;
                page.Close(RebarXWords.CopiedZonesId);
            }

            internal Func<RowCopied, IReadOnlyList<RowBeside>> Announcing(TablePart part, Func<WindowPage> page, Action redraw)
            {
                return copy =>
                {
                    var rows = part.RowsBeside(copy);
                    string name = rows.Count == 0 ? null : Name(copy);
                    string words = name == null ? null : RebarXWords.CopiedZones(name, Source(copy));
                    copy.Written += () =>
                    {
                        var types = page();
                        if (types == null) return;
                        _name = name;
                        if (words != null)
                        {
                            types.Close(RebarXWords.RemovedTypesId);
                            types.Show(new PageBanner(RebarXWords.CopiedZonesId, words, BannerKind.Info));
                        }
                        else if (!types.Close(RebarXWords.CopiedZonesId)) return;
                        redraw();
                    };
                    return rows;
                };
            }
        }
    }
}
