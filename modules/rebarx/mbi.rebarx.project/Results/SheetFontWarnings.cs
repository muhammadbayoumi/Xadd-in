using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.validation;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;

namespace mbi.rebarx.ui.results
{
    /// <summary>One finding at the source of each printed value that needs glyph zero.</summary>
    internal static class SheetFontWarnings
    {
        internal static IReadOnlyList<Finding> Of(PileInput input, PileSchedule schedule, SheetSize size, CancellationToken cancellation = default, Func<PileLayout> getLayout = null)
        {
            cancellation.ThrowIfCancellationRequested();
            bool positioned = input.Project.Piles.Any(p => p.HasCoordinates);
            Func<string, double> width = null;

            // Keep ordinary validation independent of drawing time. Measure the column only for a missing character.
            var title = RebarXSheets.TitleOf(input);
            var printed = new HashSet<string>(StringComparer.Ordinal);
            var marks = new HashSet<string>(PileMarks.Comparer);
            var piles = new HashSet<int>();
            int documents = 0, notes = 0;
            if (!SheetFont.HasMissing(Fields(null).Select(field => field.Text))) return Array.Empty<Finding>();
            var font = SheetFont.Read(out _);
            width = SheetFont.Width(font);
            // ProjectSheets reserves digits for all numbered pages. Without planning sections we know
            // each type has an elevation and schedule, and at most one sections page per cut (at least
            // one slot is reserved even with no cuts), plus a possible lists page.
            var layout = positioned ? getLayout?.Invoke() ?? PileLayout.Fit(input, size, "font") : null;
            int layoutPages = layout?.Count ?? 0;
            if (layoutPages > 0)
            {
                var column = RebarXSheet2.StackColumn(size, title, layout.Notes(), input.Parties, input.Revisions,
                    input.References, null, 0, layout);
                printed.UnionWith(column.Placed.Select(p => p.Box.Id));
                if (printed.Contains("references")) documents = input.References.Count;
            }
            int most = layoutPages;
            foreach (var type in schedule.Types)
            {
                cancellation.ThrowIfCancellationRequested();
                if (type.Zones.Count == 0 || PileScenes.Refusal(type) != null) continue;
                marks.Add(type.Mark);
                most += 4 + PileSections.CutsOf(type).Count;
            }
            if (marks.Count == 0 && layoutPages == 0) return Array.Empty<Finding>();
            int leastDigits = (layoutPages + 2 * marks.Count).ToString(CultureInfo.InvariantCulture).Length;
            int mostDigits = most.ToString(CultureInfo.InvariantCulture).Length;
            foreach (var type in schedule.Types)
            {
                cancellation.ThrowIfCancellationRequested();
                if (!marks.Contains(type.Mark)) continue;
                var plan = schedule.KeyPlan(type);
                // Generated references are measured as strings of eights. Keep any value that could fit.
                for (int digits = leastDigits; digits <= mostDigits; digits++)
                {
                    cancellation.ThrowIfCancellationRequested();
                    var fit = RebarXListsSheet.Measure(size, type, schedule, input, width, 1, digits, 2, plan);
                    IncludeColumn(type, fit, plan);
                    if (notes == input.ProjectNotes.Count && documents == input.References.Count &&
                        (plan == null || plan.All(p => piles.Contains(p.Pile.Row.Row)))) break;
                }
            }

            var findings = new List<Finding>();
            foreach (var field in Fields(printed))
            {
                int[] missing = font.MissingCharacters(field.Text);
                if (missing.Length == 0) continue;
                var cell = input.Find(field.Cell);
                string place = FindingWords.Cell(field.Cell.Table, field.Cell.Column);
                if (cell.TableId != PileTables.Settings) place += ", row " + cell.SheetRow.ToString(CultureInfo.InvariantCulture);
                string words = "The sheet's font can't print " + string.Join(", ", missing.Select(Name)) + " from " + place + ".";
                string advice = missing.Length == 1 ? "It prints as an empty box. Type another character."
                    : "Each prints as an empty box. Type other characters.";
                findings.Add(new Finding(WarningChoices.MissingLetters, Severity.Warning, words, advice, null,
                    new[] { TableEntities.Cell(cell.TableId, cell.Key, cell.Header) }, null, null));
            }
            return findings;

            void IncludeColumn(PileTypeSchedule type, RebarXListsSheet fit, IReadOnlyList<KeyPlanPile> plan)
            {
                // The schedule has the smallest legend. A larger one can itself be left out, freeing
                // room for the key plan. All the other typed boxes stack before the legend.
                int least = SheetLegend.Of(type, Array.Empty<Scene>(), fit.Notes).Count;
                for (int entries = least; entries <= SheetLegend.Most; entries++)
                {
                    var column = RebarXSheet2.StackColumn(size, title, fit.Notes, input.Parties, input.Revisions,
                        fit.References, plan, entries);
                    if (entries == least)
                    {
                        printed.UnionWith(column.Placed.Select(p => p.Box.Id));
                        if (column.Placed.Any(p => p.Box.Id == "references"))
                            documents = Math.Max(documents, input.References.Count - fit.DocumentsLeft);
                        if (column.Placed.Any(p => p.Box.Id == "notes"))
                            notes = Math.Max(notes, input.ProjectNotes.Count - fit.ProjectNotesLeft);
                    }
                    if (plan == null || plan.Count == 0) break;
                    if (!column.Placed.Any(p => p.Box.Id == "keyplan")) continue;
                    foreach (var pile in plan) piles.Add(pile.Pile.Row.Row);
                    break;
                }
                if (fit.DocumentsLeft == 0 && fit.ProjectNotesLeft == 0) return;
                var left = fit.Extra(size);
                documents = Math.Max(documents, input.References.Count - left.Documents);
                notes = Math.Max(notes, input.ProjectNotes.Count - left.Notes);
            }

            // Without a layout, consider the full values. With one, take the longest prefix printed on any sheet.
            IEnumerable<(SourceRef Cell, string Text)> Fields(HashSet<string> boxes)
            {
                bool Shows(string id) => boxes == null || boxes.Contains(id);
                SourceRef Setting(string column) => new SourceRef(PileTables.Settings, 0, column);
                if (Shows("project")) yield return (Setting(RebarXTables.ProjectName), title.Project);
                if (Shows("title"))
                {
                    foreach (string column in new[] { RebarXTables.DrawnBy, RebarXTables.CheckedBy, RebarXTables.ApprovedBy,
                        RebarXTables.DocumentType, RebarXTables.Scale, RebarXTables.DrawingNumberPrefix })
                        yield return (Setting(column), input.SettingText(column));
                    if (!title.UsesDefaultTitle && (boxes == null || marks.Count > 0))
                    {
                        string text = input.SettingText(RebarXTables.DrawingTitle);
                        if (boxes != null)
                        {
                            var fitTitle = SheetFont.Titles(title, width);
                            int kept = marks.Max(mark =>
                            {
                                var fit = fitTitle(mark);
                                // A shortened title ends in "\u2026 " and the mark, or consists of the mark alone.
                                return fit.Shortened ? Math.Max(0, fit.Text.Length - mark.Length - 2) : text.Length;
                            });
                            text = text.Substring(0, kept);
                        }
                        yield return (Setting(RebarXTables.DrawingTitle), text);
                    }
                }
                foreach (var type in schedule.Types)
                {
                    cancellation.ThrowIfCancellationRequested();
                    if (boxes == null || marks.Contains(type.Mark))
                        yield return (new SourceRef(PileTables.Types, type.Row.Row, PileTables.Type), type.Mark);
                }
                if (positioned && (boxes == null || boxes.Contains("title")))
                {
                    foreach (var row in input.Project.Piles)
                    {
                        yield return (new SourceRef(PileTables.Piles, row.Row, PileTables.Pile), row.Mark);
                        yield return (new SourceRef(PileTables.Piles, row.Row, PileTables.Type), row.Type);
                    }
                }
                else foreach (var pile in schedule.Piles)
                    if (boxes == null || piles.Contains(pile.Row.Row))
                        yield return (new SourceRef(PileTables.Piles, pile.Row.Row, PileTables.Pile), pile.Row.Mark);

                foreach (var party in input.Parties.GroupBy(p => p.Role).Select(g => g.First()))
                {
                    SourceRef PartyCell(string column) => new SourceRef(PileTables.Parties, party.Row, column);
                    if (Shows(RebarXSheet2.PartyBox(party.Role)))
                    {
                        yield return (PartyCell(PileTables.Name), party.Name);
                        yield return (PartyCell(PileTables.ArabicName), party.ArabicName);
                        yield return (PartyCell(PileTables.Address), party.Address);
                    }
                    else if (party.Role == input.LegalOwner && Shows("title"))
                        yield return (PartyCell(PileTables.Name), title.PrintedOwner(s => SheetFont.Fits(s, width, 2)));
                }

                // The newest revision and date also appear in the title block.
                int rows = Shows("revisions") ? RebarXSheet2.RevisionCount : Shows("title") ? 1 : 0;
                foreach (var revision in input.Revisions.Skip(Math.Max(0, input.Revisions.Count - rows)))
                {
                    SourceRef Rev(string column) => new SourceRef(PileTables.Revisions, revision.Row, column);
                    yield return (Rev(PileTables.Rev), revision.Rev);
                    yield return (Rev(PileTables.Date), revision.Date);
                    if (!Shows("revisions")) continue;
                    yield return (Rev(PileTables.Description), revision.Description);
                    yield return (Rev(PileTables.By), revision.By);
                    yield return (Rev(PileTables.Checked), revision.Checked);
                    yield return (Rev(PileTables.Approved), revision.Approved);
                }
                foreach (var reference in input.References.Take(boxes == null ? input.References.Count : documents))
                {
                    yield return (new SourceRef(PileTables.References, reference.Row, PileTables.Type), reference.Type);
                    yield return (new SourceRef(PileTables.References, reference.Row, PileTables.Document), reference.Document);
                }
                yield return (Setting(RebarXTables.Notes), string.Join("\n", input.ProjectNotes.Take(boxes == null ? input.ProjectNotes.Count : notes)));
            }
        }

        internal static string Name(int point)
        {
            string code = "U+" + point.ToString("X4", CultureInfo.InvariantCulture);
            if (point >= 0xD800 && point <= 0xDFFF) return code;
            string text = char.ConvertFromUtf32(point);
            switch (CharUnicodeInfo.GetUnicodeCategory(text, 0))
            {
                case UnicodeCategory.Format:
                case UnicodeCategory.Control:
                case UnicodeCategory.NonSpacingMark:
                case UnicodeCategory.SpacingCombiningMark:
                case UnicodeCategory.EnclosingMark:
                case UnicodeCategory.SpaceSeparator:
                case UnicodeCategory.LineSeparator:
                case UnicodeCategory.ParagraphSeparator:
                case UnicodeCategory.OtherNotAssigned:
                    return code;
                default:
                    return "\u201C" + text + "\u201D (" + code + ")";
            }
        }
    }
}
