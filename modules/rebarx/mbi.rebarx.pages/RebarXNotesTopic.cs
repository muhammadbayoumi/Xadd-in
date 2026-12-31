using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.drawing;
using mbi.rebarx.ui.results;
using mbi.window.pages;
using static mbi.rebarx.core.SheetNotes;

namespace mbi.rebarx.pages
{
    /// <summary>Drawing notes in print order, including those currently switched off.</summary>
    internal static class RebarXNotesTopic
    {
        internal const string Introduction = "Choose which notes to print on drawing sheets. Project notes always print.";

        internal static RecordTopic Of(RebarXRead read)
        {
            ChoiceCell Choices(CellValue cell) => ChoiceCell.Of(cell, Names);
            var words = new RecordChoiceWords("Note", "Print", "Default", "note", "All groups", Introduction);
            var choices = new RecordChoices(RebarXTables.HeaderOf(PileTables.Settings, RebarXTables.NoteChoices),
                words, Items(read),
                (cell, id) => Choices(cell).IsOn(id) ? 0 : 1,
                (cell, id, option) => Choices(cell).With(id, option == 0).Text,
                cell =>
                {
                    var selected = Choices(cell);
                    return Names.Count(id => !selected.IsOn(id)) + " off";
                });
            return new RecordTopic("sheet-notes", "Drawing sheet", "Sheet notes",
                new[] { "path M5 3h14v18H5zM8 8h8M8 12h8M8 16h5" }, choices);
        }

        private static Dictionary<string, string> Examples(RebarXRead read)
        {
            var examples = new Dictionary<string, string>();
            if (read == null) return examples;
            // Settings must not lay out the project just to quote two sheet numbers.
            var numbers = read.CachedNumbers(RebarXSheets.DefaultSize);
            int wanted = Names.Count - (numbers == null ? 2 : 0);
            foreach (var type in read.Schedule.Types)
            {
                if (type.DrawingStops || type.Zones.Count == 0 || PileScenes.Refusal(type) != null) continue;
                var fit = numbers?[type.Mark];
                if (numbers != null && fit == null) continue;
                var lines = Named(type, read.Schedule.Preferences, fit?.Schedule, fit?.First ?? 1, read.Input.NoteChoices.IsOn(LapLengths));
                foreach (var note in lines.Where(line => (fit != null || line.Name != SpiralTurns) && !examples.ContainsKey(line.Name))
                                          .GroupBy(line => line.Name))
                    examples.Add(note.Key, string.Join(" ", note.Select(line => line.Text.TrimStart())));
                if (examples.Count == wanted) break;
            }
            return examples;
        }

        private static IEnumerable<RecordChoice> Items(RebarXRead read)
        {
            var examples = Examples(read);
            var options = new[] { "On", "Off" };
            RecordChoice Note(string id, string title, string general) =>
                new RecordChoice(id, "Sheet notes", title, examples.TryGetValue(id, out var text) ? text : general, options, 0);

            yield return Note(Units, "Units and levels", "ALL DIMENSIONS ARE IN mm AND LEVELS IN m. DO NOT SCALE.");
            yield return Note(Shapes, "Shape codes", "The bar bending standard sets the shape codes and steel notation.");
            yield return Note(SteelGrade, "Steel grades", "The steel letter identifies the bar grades.");
            yield return Note(Cover, "Concrete cover", "Cover is measured to the spiral or, without a spiral, to the main bars.");
            yield return Note(LapLengths, "Lap lengths", "Lap lengths are shown in bar diameters and millimetres for each bar size.");
            yield return Note(BundlePositions, "Bundle laps", "Laps in a bundle can be level or staggered.");
            yield return Note(Stock, "Stock length", "Bars are cut from stock lengths and lapped for longer runs.");
            yield return Note(SpiralTurns, "Spiral turns", "The spiral detail shows the turns at the ends and at cage joints.");
            yield return Note(CapTies, "Pile cap", "The spiral or rings in the pile cap are fixed on site after the pile head is cut down.");
            yield return Note(SpiralChanges, "Spiral changes", "WHERE THE SPIRAL CHANGES PITCH OR SIZE INSIDE A CAGE, ONE SPIRAL LAPS THE OTHER.");
            yield return Note(Rings, "Rings", "RINGS ARE FIXED INSIDE THE LONGITUDINAL BARS.");
            yield return Note(Rounding, "Cut lengths", "Cut lengths are rounded up to the project increment.");
            yield return Note(Schedule, "Bar schedule", "The sheet number points to the bar schedule.");
        }
    }
}
