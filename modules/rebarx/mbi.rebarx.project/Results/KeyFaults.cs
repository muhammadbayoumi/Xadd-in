using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.validation;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.results
{
    /// <summary>
    /// A name typed on two rows, or left blank, in Pile types, Piles or Pile caps is one fault that both the table's own check
    /// and the core find: the first as an Error on the row's key, the second as a Warning that says what RebarX does with it.
    /// They are shown as one, in the core's words, at the graver level, with its rows named (#1851). Pure: no COM, no UI.
    /// </summary>
    internal static class KeyFaults
    {
        // The most rows a title names; the rest are counted, as the tables' own messages count them.
        private const int MostRows = 5;

        // The table's own rule that finds the same fault as a rule of the core.
        private static readonly IReadOnlyDictionary<string, string> TableRules = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [PileRules.TypeMarkRepeated] = TableRuleIds.DuplicateKey,
            [PileRules.PileMarkRepeated] = TableRuleIds.DuplicateKey,
            [PileRules.CapNameRepeated] = TableRuleIds.DuplicateKey,
            [PileRules.TypeWithoutMark] = TableRuleIds.MissingKey,
            [PileRules.PileWithoutMark] = TableRuleIds.MissingKey,
            [PileRules.CapWithoutName] = TableRuleIds.MissingKey,
        };

        /// <summary>
        /// Puts one finding in the place of each two that tell one fault: it takes the table's rule and subjects, so that it
        /// takes that finding's place in the set too (<see cref="Validator"/>), and the core's words. One with no such pair,
        /// as a name that holds an Excel error, stays as it is. <paramref name="detailsOf"/> gives the lines a finding of several
        /// issues says, by its place, or null for one of a single issue: the title names the rows, so their own titles go, and of
        /// lines that differ the shortest is said, which tells what is true of every row (a row left out is not counted).
        /// </summary>
        internal static void Join(List<(Finding Finding, Issue Issue)> findings, PileInput input, Func<int, IEnumerable<string>> detailsOf)
        {
            var ownOf = new Dictionary<string, TableFaults>(StringComparer.Ordinal);
            for (int i = 0; i < findings.Count; i++)
            {
                Finding core = findings[i].Finding;
                string rule, tableId = null, key = null, header;
                TableSnapshot table = null;
                if (!TableRules.TryGetValue(core.RuleId, out rule) || core.Subjects.Count != 1
                    || !TableEntities.TryRead(core.Subjects[0], out tableId, out key, out header) || key == null
                    || !input.Tables.TryGetValue(tableId, out table)) continue;
                EntityRef row = TableEntities.Row(tableId, key);
                TableFaults all;
                if (!ownOf.TryGetValue(tableId, out all)) ownOf.Add(tableId, all = new TableFaults(table));
                Finding own = all.Findings[(rule, row)].FirstOrDefault();
                if (own == null) continue;
                string title = Title(findings[i].Issue, all.Rows(rule, key)) ?? core.Title;
                Severity severity = own.Severity > core.Severity ? own.Severity : core.Severity;
                IEnumerable<string> details = detailsOf(i);
                string detail = details == null ? core.Detail ?? "" : details.OrderBy(d => d.Length).FirstOrDefault() ?? "";
                findings[i] = (new Finding(rule, severity, title, detail.Length == 0 ? null : detail, own.SectionId, own.Subjects, own.Fixes, core.Blocks), findings[i].Issue);
            }
        }

        /// <summary>
        /// The tables' own problems the core's issues tell again, which the BBS sheet's summary leaves to the core's words: a
        /// repeated name's on every row it is on, and a blank one's on its row.
        /// </summary>
        internal static ISet<TableProblem> Told(PileInput input, IEnumerable<Issue> issues)
        {
            var told = new HashSet<TableProblem>();
            foreach (var ofTable in issues.Where(i => TableRules.ContainsKey(i.RuleId))
                                          .SelectMany(i => i.Cells.Select(input.Find).Where(c => c != null && c.Key != null)
                                                            .Select(c => (Rule: TableRules[i.RuleId], Cell: c)))
                                          .GroupBy(f => (f.Rule, f.Cell.TableId)))
            {
                var keys = new HashSet<string>(ofTable.Select(f => f.Cell.Key), TableReading.KeyComparer);
                var rows = new HashSet<int>(ofTable.Select(f => f.Cell.SheetRow));
                TableSnapshot table;
                if (!input.Tables.TryGetValue(ofTable.Key.TableId, out table)) continue;
                told.UnionWith(table.Problems.Where(p => p.RuleId == ofTable.Key.Rule && p.Key != null && keys.Contains(p.Key) && rows.Contains(p.SheetRow)));
            }
            return told;
        }

        /// <summary>The title of an issue on a name typed on several rows, with the rows; null for any other issue.</summary>
        internal static string TitleOfRepeated(Issue issue, PileInput input)
        {
            string rule;
            if (!TableRules.TryGetValue(issue.RuleId, out rule) || rule != TableRuleIds.DuplicateKey) return null;
            return Title(issue, issue.Cells.Select(input.Find).Where(c => c != null).Select(c => c.SheetRow).Distinct().OrderBy(r => r).ToList());
        }

        /// <summary>
        /// What the row says when Excel is not given a name because another row of <paramref name="table"/> has it (#1897): the
        /// name in the table's own words, where it is, and what to do. Null for any other refusal, and for a zone, whose No. is
        /// not a name; the platform's words stay then.
        /// </summary>
        internal static string Refused(EditTicket ticket, TableSnapshot table)
        {
            string key = ticket.Refusal == EditRefusal.DuplicateKey ? ticket.Problems.Select(p => p.Key).FirstOrDefault(k => !string.IsNullOrEmpty(k)) : null;
            string noun = table.TableId == PileTables.Types ? "Type " : table.TableId == PileTables.Piles ? "Pile "
                        : table.TableId == PileTables.Caps ? "Cap " : null;
            if (key == null || noun == null) return null;
            RowSnapshot held = table.Rows.FirstOrDefault(r => TableReading.KeyComparer.Equals(r.Key, key));
            string name = noun + TableReading.DisplayKey(key);
            return held == null ? name + " is typed on more than one row. Type a different name on each."
                                : name + " is already on row " + held.SheetRow.ToString(CultureInfo.InvariantCulture) + " of "
                                  + RebarXTables.Words(table.TableId) + ". Type another name.";
        }

        // Index once per affected table. A cell finding also names its row, and the first match still wins.
        private sealed class TableFaults
        {
            internal readonly ILookup<(string Rule, EntityRef Subject), Finding> Findings;
            private readonly ILookup<string, TableProblem> _problems;

            internal TableFaults(TableSnapshot table)
            {
                Findings = TableFindings.Of(table, RebarXSections.SectionOf(table.TableId))
                    .Where(f => f.RuleId == TableRuleIds.DuplicateKey || f.RuleId == TableRuleIds.MissingKey)
                    .SelectMany(f => f.Subjects, (f, subject) => (Finding: f, Subject: subject))
                    .ToLookup(pair => (pair.Finding.RuleId, pair.Subject), pair => pair.Finding);
                _problems = table.Problems.Where(p => p.Key != null).ToLookup(p => p.Key, TableReading.KeyComparer);
            }

            internal List<int> Rows(string rule, string key) =>
                _problems[key].Where(p => p.RuleId == rule).Select(p => p.SheetRow).Distinct().OrderBy(r => r).ToList();
        }

        // Null where a row is not on the sheet yet, which has no number to name.
        private static string Title(Issue issue, IReadOnlyList<int> rows)
        {
            if (rows.Count == 0 || rows[0] <= 0) return null;
            bool one = rows.Count == 1;
            string named = (one ? "ow " : "ows ") + string.Join(", ", rows.Take(MostRows).Select(r => r.ToString(CultureInfo.InvariantCulture)))
                           + (rows.Count > MostRows ? " and " + (rows.Count - MostRows).ToString(CultureInfo.InvariantCulture) + " more" : "");
            string of = " of " + RebarXTables.Words(issue.Cells[0].Table), none = "R" + named + of + (one ? " has no " : " have no ");
            string name;
            switch (issue.RuleId)
            {
                case PileRules.TypeMarkRepeated: return issue.Data.TryGetValue("type", out name) ? "Type " + name + " is on r" + named + of + "." : null;
                case PileRules.PileMarkRepeated: return issue.Data.TryGetValue("pile", out name) ? "Pile " + name + " is on r" + named + of + "." : null;
                case PileRules.CapNameRepeated: return issue.Data.TryGetValue("cap", out name) ? "Cap " + name + " is on r" + named + of + "." : null;
                case PileRules.TypeWithoutMark: return none + "Type.";
                case PileRules.PileWithoutMark: return none + "Pile name.";
                case PileRules.CapWithoutName: return none + "Cap name.";
                default: return null;
            }
        }
    }
}
