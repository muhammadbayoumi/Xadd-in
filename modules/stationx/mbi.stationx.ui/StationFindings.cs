using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.validation;
using mbi.stationx.core;
using mbi.window.pages;

namespace mbi.stationx.ui
{
    /// <summary>Places StationX checks on the same cells and rows that the shared tables and drawing name.</summary>
    internal static class StationFindings
    {
        private const string T1 = StationXLayout.ProjectTable;
        private const string T2 = StationXLayout.AlignmentTable;

        internal static FindingSet Of(WorkbookSnapshot snapshot, ProjectRead read, TypedRow typing, bool isNew = false)
        {
            var first = TableFindings.Of(snapshot, null).ToLookup(f => f.Subjects[0]);
            var findings = new List<Finding>();
            // An opened file can have exactly the same cells as a new project. Only the
            // latter starts with prompts. The calculation and report still use read.Issues.
            bool starting = isNew && read.CanEdit && snapshot.Tables.TryGetValue(T2, out var elements)
                && elements.Rows.Count == 0;
            foreach (Issue issue in read.Issues)
            {
                SourceRef source = issue.Cells.FirstOrDefault();
                RowSnapshot row = Row(snapshot, source);
                string setting = issue.Data.TryGetValue("setting", out string name) ? name : row?.Key;
                string section = source.Table == T1 && StationPages.TextSetting(setting)
                    ? StationPages.Project : StationPages.Alignment;

                EntityRef[] subjects = issue.Cells.SelectMany(c => Subjects(snapshot, c)).Distinct().ToArray();
                if (row == null && source.Table == T1 && issue.RuleId == "H-01" && setting != null)
                    subjects = new[] { TableEntities.Column(T1, "Setting"), TableEntities.Row(T1, setting) };

                // Validator.Merge replaces a table finding only for the very same rule and subjects.
                // Keep the StationX rule visible in the detail when the table already caught this cell.
                Finding prior = subjects.SelectMany(s => first[s]).FirstOrDefault(f => SameCause(issue, f));
                if (prior != null) subjects = prior.Subjects.ToArray();
                string prompt = Prompt(issue, source, row, typing, starting);
                string title = prompt ?? Title(issue, source, setting);
                var fixes = prompt != null ? null : Commands(snapshot, read.CanEdit, issue, subjects);
                var blocks = prompt != null ? null : issue.Blocks.Select(b => b.Kind.ToString()).Distinct().ToArray();
                findings.Add(new Finding(prior?.RuleId ?? issue.RuleId, prompt != null ? Severity.Info : (Severity)issue.Severity,
                    title, prior == null ? null : issue.RuleId, section, subjects, fixes, blocks));
            }

            // Repeated keys can make two different cells share an address. Never guess which edit to run.
            return new FindingSet(findings.GroupBy(f => f.Key, StringComparer.Ordinal).Select(Merge).ToList(),
                0, snapshot.Fingerprint);
        }

        private static string Prompt(Issue issue, SourceRef cell, RowSnapshot row, TypedRow typing, bool starting)
        {
            if (starting && issue.RuleId == "H-06") return Title(issue, cell, null);
            if (issue.Cells.Count != 1 || row == null || cell.Column == null || !row[cell.Column].IsBlank)
                return null;

            bool editing = typing != null && typing.TableId == cell.Table && typing.SheetRow == row.SheetRow;
            if (cell.Table == T1 && cell.Column == "Value" && issue.RuleId == "C-02" && (starting || editing))
                return "Enter " + row.Key + ".";
            if (!editing || cell.Table != T2) return null;

            switch (issue.RuleId)
            {
                case "H-05": return "Enter a unique element number.";
                case "C-02":
                    if (cell.Column == "Type") return "Choose Straight, Arc or Clothoid.";
                    if (cell.Column == "Length") return "Enter the element length in metres.";
                    break;
                case "H-02":
                    issue.Data.TryGetValue("reason", out string reason);
                    switch (reason)
                    {
                        case "missing-turn": return "Choose Left or Right for the turn.";
                        case "arc-without-radius": return "Enter the start radius of the arc.";
                        case "clothoid-without-radius": return "Enter a start or end radius for the clothoid.";
                    }
                    break;
            }
            return null;
        }

        private static bool SameCause(Issue issue, Finding table)
        {
            switch (issue.RuleId)
            {
                case "C-03": case "T-05": return table.RuleId == TableRuleIds.ErrorValue;
                case "C-02": return table.RuleId == TableRuleIds.MissingKey || table.RuleId == TableRuleIds.MissingValue;
                case "T-03": case "H-05": return table.RuleId == TableRuleIds.DuplicateKey || table.RuleId == TableRuleIds.MissingKey;
                case "T-02": return table.RuleId == TableRuleIds.MissingHeader ||
                    table.RuleId == TableRuleIds.MissingOptionalHeader || table.RuleId == TableRuleIds.DuplicateHeader;
                default: return false;
            }
        }

        private static Finding Merge(IGrouping<string, Finding> group)
        {
            if (group.Count() == 1) return group.First();
            var first = group.OrderByDescending(f => f.Severity).First();
            return new Finding(first.RuleId, first.Severity, first.Title,
                "Several rows share this key. Give each a different key before correcting this value.",
                first.SectionId, first.Subjects, first.Fixes.Where(f => f.Kind == FixKind.Navigate).ToArray(),
                group.SelectMany(f => f.Blocks).Distinct().ToArray());
        }

        private static RowSnapshot Row(WorkbookSnapshot snapshot, SourceRef cell) =>
            cell.Row >= 0 && snapshot.Tables.TryGetValue(cell.Table, out var table) && cell.Row < table.Rows.Count
                ? table.Rows[cell.Row] : null;

        private static IEnumerable<EntityRef> Subjects(WorkbookSnapshot snapshot, SourceRef cell)
        {
            var row = Row(snapshot, cell);
            bool header = !string.IsNullOrWhiteSpace(cell.Column);
            if (row == null)
                yield return header ? TableEntities.Column(cell.Table, cell.Column) : TableEntities.Table(cell.Table);
            else
            {
                if (header) yield return TableEntities.Cell(cell.Table, row.Key, cell.Column);
                yield return TableEntities.Row(cell.Table, row.Key);
            }
        }

        private static List<FixCommand> Commands(WorkbookSnapshot snapshot, bool canEdit, Issue issue, EntityRef[] subjects)
        {
            var fixes = new List<FixCommand>();
            foreach (FixSuggestion suggestion in issue.Fixes)
            {
                if (!canEdit || suggestion.Changes.Count == 0) continue;
                string label = Label(suggestion);
                fixes.Add(FixCommand.Edit(label, fixes.Count == 0, current =>
                {
                    // Fingerprints ignore row order. Only the snapshot that supplied the zero-based indices
                    // can safely map a renumber or a correction to a worksheet row.
                    if (!ReferenceEquals(snapshot, current)) return null;

                    var batch = new EditBatch(label);
                    foreach (var change in suggestion.Changes)
                    {
                        var row = Row(current, change.Cell);
                        if (row == null) return null;
                        CellValue value = change.Value == null ? CellValue.Empty :
                            change.Value is double number ? CellValue.FromNumber(number) : CellValue.FromText((string)change.Value);
                        batch.Set(change.Cell.Table, new RowRef(row.Key, row.SheetRow), change.Cell.Column, value);
                    }
                    return batch;
                }));
            }
            if (subjects.Length != 0 && issue.Fixes.Count > 0)
                fixes.Add(FixCommand.Navigate("Go to", fixes.Count == 0, subjects[0]));
            return fixes;
        }

        private static string Label(FixSuggestion fix)
        {
            if (fix.Kind == SuggestionKind.Renumber) return "Renumber elements in row order";
            if (fix.Changes.Count > 1) return "Clear unused curve fields";
            var change = fix.Changes[0];
            return change.Value == null ? "Clear " + change.Cell.Column
                : "Set " + change.Cell.Column + " to " + Convert.ToString(change.Value, CultureInfo.InvariantCulture);
        }

        internal static string Title(Issue issue, SourceRef cell, string setting)
        {
            string field = cell.Table == T1 ? setting ?? cell.Column ?? "Project" : cell.Column ?? "Alignment";
            if (cell.Table == T2 && issue.Data.TryGetValue("no", out string no)) field = "Element " + no + " · " + field;
            switch (issue.RuleId)
            {
                case "T-01": return "The " + cell.Table + " table is missing.";
                case "T-02": return "Check the " + cell.Column + " column in " + cell.Table + ".";
                case "T-03": return field + " appears more than once. Keep one setting.";
                case "T-04": return field + " is kept but not used in the calculation.";
                case "T-05": return "The table layout version is missing or invalid.";
                case "T-07": return "This project needs a newer version of StationX.";
                case "T-08": return "A copy of an input table is ignored.";
                case "C-01": return field + " must be a number.";
                case "C-02": return field + " is required.";
                case "C-03": return field + " contains an Excel error.";
                case "C-04": return field + " is outside the range the calculation can use.";
                case "C-05": return "Check the formulas in " + cell.Table + ". Their values may be out of date.";
                case "C-06": return field + " must be one of " + issue.Data["choices"] + ".";
                case "G-01": return "Matching tolerance must be above 0 and at most 1 m. Using 0.030 m.";
                case "H-01": return field + " is missing from the project settings.";
                case "H-02":
                    issue.Data.TryGetValue("reason", out string reason);
                    switch (reason)
                    {
                        case "missing-turn": return field + " must be Left or Right.";
                        case "arc-without-radius": return field + " is required for an arc.";
                        case "clothoid-without-radius": return field + " or End radius is required for a clothoid.";
                        case "arc-radii-differ": return field + " must match Start radius or be blank.";
                        case "clothoid-radii-equal": return field + " should be Arc for two equal radii.";
                        case "straight-with-curve-fields": return field + " is ignored on a straight.";
                        default: return field + " does not match the element type.";
                    }
                case "H-03": return field + " must be greater than zero.";
                case "H-04": return field + " does not match the adjoining element.";
                case "H-05": return field + " must be filled in and unique.";
                case "H-06": return "Add the first element to calculate the alignment.";
                default: return "Check " + field + ".";
            }
        }
    }
}
