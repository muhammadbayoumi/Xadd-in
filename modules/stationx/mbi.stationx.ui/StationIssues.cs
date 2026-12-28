using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.modules;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.stationx.core;
using mbi.window.pages;

namespace mbi.stationx.ui
{
    /// <summary>Resolve findings against the current tables. Reading the list must not switch views.</summary>
    internal sealed class StationIssues
    {
        private const string T1 = StationXLayout.ProjectTable, T2 = StationXLayout.AlignmentTable;
        private readonly IProject _project;
        private readonly StationProject _work;
        private readonly Func<string, RowSnapshot, PagePlace> _prepare;
        private readonly Action<string, Finding> _offer;
        private WorkbookSnapshot _indexed;
        private IReadOnlyDictionary<EntityRef, RowSnapshot> _rows;

        internal StationIssues(IProject project, StationProject work, Func<string, RowSnapshot, PagePlace> prepare,
                               Action<string, Finding> offer)
        {
            _project = project;
            _work = work;
            _prepare = prepare;
            _offer = offer;
            Body = new FindingsBody(Place, Go, Unreached,
                new FindingsListOptions(f => Resolve(f, false) != null,
                    "Some checks failed. Only table issues are shown.", "The alignment checks could not finish.",
                    project.Check, lastLines: Suggestions, emptyText: () => "No issues in this project."));
        }

        internal FindingsBody Body { get; }

        private RowSnapshot Lookup(string table, string key)
        {
            var snapshot = _project.Edits.Current;
            if (snapshot != _indexed)
            {
                _rows = IndexRows(snapshot);
                _indexed = snapshot;
            }
            return _rows.TryGetValue(TableEntities.Row(table, key), out var match) ? match : null;
        }

        internal static IReadOnlyDictionary<EntityRef, RowSnapshot> IndexRows(WorkbookSnapshot snapshot)
        {
            var rows = new Dictionary<EntityRef, RowSnapshot>();
            foreach (var part in snapshot.Tables)
                foreach (var row in part.Value.Rows)
                {
                    if (row.Key == null) continue;
                    var id = TableEntities.Row(part.Key, row.Key);
                    // A destination has no sheet index. A repeated key cannot identify a row.
                    rows[id] = rows.ContainsKey(id) ? null : row;
                }
            return rows;
        }

        private static string Place(Finding finding)
        {
            foreach (var subject in finding.Subjects)
            {
                if (!TableEntities.TryRead(subject, out var table, out var key, out var column)) continue;
                if (table == T1 && !string.IsNullOrEmpty(key))
                    return (StationPages.TextSetting(key) ? "Project · " : "Alignment · ") + key;
                if (table == T2)
                {
                    string where = key == null ? "Horizontal elements" : key.Length == 0 ? "Missing No." : "No. " + key;
                    return column == null ? where : where + " · " + column;
                }
            }
            return finding.SectionId == StationPages.Project ? "Project" : "Alignment";
        }

        private static IReadOnlyList<string> Suggestions(Finding finding) =>
            finding.Fixes.Where(f => f.Kind == FixKind.Edit).Select(f => "Suggested correction · " + f.Label).ToArray();

        private static string Unreached(Finding finding, TableGoTo result)
        {
            if (result == TableGoTo.EditOpen) return "Finish the current edit, then select the issue again.";
            if (result == TableGoTo.Reading) return "The project is loading. Try again after the checks finish.";
            return "The cell is no longer available. Check the current inputs.";
        }

        private PagePlace Go(Finding finding)
        {
            var destination = Resolve(finding, true);
            if (destination != null) _offer(destination.PageOrTabId, finding);
            return destination;
        }

        private PagePlace Resolve(Finding finding, bool prepare)
        {
            if (!_work.Read.CanEdit) return null;
            var snapshot = _project.Edits.Current;
            if (finding.RuleId == "H-06" && snapshot.Tables.TryGetValue(T2, out var elements) &&
                elements.Rows.Count == 0 && _project.ReadOnlyReason == null)
            {
                if (prepare) _prepare(T2, null);
                return PagePlace.NewRow(StationPages.Alignment, T2);
            }

            foreach (var subject in finding.Subjects)
            {
                if (!TableEntities.TryRead(subject, out string table, out string key, out string column)
                    || key == null || (table != T1 && table != T2)) continue;
                var row = Lookup(table, key);
                if (row == null) return null;
                if (table == T1 && !StationProduct.Settings.Settings.Any(s =>
                    !s.WrittenByStationX && string.Equals(s.Name, row.Key.Trim(), StringComparison.OrdinalIgnoreCase))) return null;

                string page = table == T1 && StationPages.TextSetting(row.Key) ? StationPages.Project : StationPages.Alignment;
                if (prepare) _prepare(table, row);
                var field = table == T1 ? "Value" : column ?? "No.";
                return PagePlace.Of(page, TableEntities.Cell(table, row.Key, field));
            }
            return null;
        }
    }
}
