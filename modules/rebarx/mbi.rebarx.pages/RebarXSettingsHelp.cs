using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.window.pages;

namespace mbi.rebarx.pages
{
    /// <summary>What Help says of a row of Settings: its card, then its Source, its blank and its choices (#2765).</summary>
    internal static class RebarXSettingsHelp
    {
        internal static FactsBody Of(string header, Func<string, CellValue> values, PileInput input)
        {
            var schema = RebarXTables.Settings;
            var column = schema.FindColumn(header) ?? schema.Columns[0];
            header = column.Header;
            var row = RebarXSettings.Sections.SelectMany(s => s.Rows).FirstOrDefault(r => r.Header == header);
            string source = row?.SourceOf?.Invoke(values) ?? row?.Source;
            string description = Description(header);
            var cells = new TableCells(schema, NumberFormatInfo.CurrentInfo);
            string unit = column.Unit;
            if (row?.UnitHeader != null && !values(row.UnitHeader).IsBlank)
                unit = cells.Shown(row.UnitHeader, values(row.UnitHeader));
            string name = string.IsNullOrEmpty(unit) ? header : header + " (" + unit + ")";
            if (header == "Warning choices") name = "Warnings";

            // A source stands on its own when there is no separate description.
            var card = new Fact(name, description ?? source ?? RebarXResults.DashText);
            var sections = new List<FactSection> { new FactSection(null, new[] { card }, card: true) };
            var facts = new List<Fact>();
            if (description != null && !string.IsNullOrWhiteSpace(source)) facts.Add(new Fact("Source", source));

            const string joint = "Spiral at a cage joint";
            if (header == joint) facts.Add(new Fact("Scope", "Spiral at the cage joint only"));
            if (header == "Maximum lifted cage length") facts.Add(new Fact("Scope", "Maximum length of one lifted cage"));

            if (header == "Cover")
                facts.Add(new Fact("If blank", "Each pile type must provide its own cover."));
            else if (header == joint)
                facts.Add(new Fact("If blank", "Lap is the calculation default. It does not confirm the project detail."));
            else if (RebarXSettingsBlanks.Of(header)?.Invoke(values) is RecordBlank blank)
            {
                string text = blank.Words;
                if (text == null)
                {
                    if (blank.Value.Kind == CellKind.Boolean) text = blank.Value.Boolean ? "On" : "Off";
                    else text = cells.Shown(header, blank.Value) + (string.IsNullOrEmpty(unit) ? "" : " " + unit);
                }
                facts.Add(new Fact("If blank", text));
            }

            string choices = string.Join(" · ", column.Choices);
            if (header != joint && column.Choices.Count > 1) facts.Add(new Fact("Choices", choices));
            if (header == "Cover" || header == "Bottom cover")
            {
                int count = input?.Project.Types.Count(t => (header == "Cover" ? t.Cover : t.BottomCover).HasValue) ?? 0;
                string words = "A pile type’s value overrides the project value.";
                if (count == 1) words += " 1 pile type uses its own " + header + ".";
                if (count > 1) words += " " + count.ToString(TableNumbers.Whole, CultureInfo.InvariantCulture) + " pile types use their own " + header + ".";
                facts.Add(new Fact("Pile types", words));
            }
            if (header == "Longitudinal lap" || header == "Spiral lap" || header == "Ring lap")
            {
                var grades = new LapGrades(PileInput.Text(values(RebarXTables.HeaderOf(PileTables.Settings, PileTables.SteelGrade))),
                                           PileInput.Text(values(RebarXTables.HeaderOf(PileTables.Settings, PileTables.ConcreteGrade))));
                facts.Add(new Fact("Project grades", FormattableString.Invariant($"Concrete {grades.Concrete:0.##} MPa · Steel {grades.Steel:0} MPa")));
            }
            if (header == "Warning choices")
            {
                facts.Add(new Fact("Always on", "Can flag missing inputs or values replaced by defaults. You can’t turn this rule off."));
                facts.Add(new Fact("Info", "Appears in Issues without adding to the warning count."));
            }
            if (header == joint) facts.Add(new Fact("Project choices", choices));
            if (facts.Count > 0) sections.Add(new FactSection("Summary", facts));
            if (header == joint)
            {
                var options = ApprovedField.Load().Single(f => f.Id == "joint").Options;
                string labels = string.Join(" · ", options.Where(o => o.Conditional).Select(o => o.Label));
                sections.Add(new FactSection("Joint details", new[] { new Fact("Conditional details", labels) }));
            }
            return new FactsBody("About · " + header, sections, look: FactsLook.Words);
        }

        private static string Description(string header)
        {
            switch (header)
            {
                case "Cover": return "Clear distance from the pile face to the outside of the cage.";
                case "Bottom cover": return "Clear distance between the cage and the pile toe.";
                case "Legal owner": return "Whose name to print on the drawing. Leave blank for the contractor.";
                case "Drawing number prefix": return "The fixed part before the sheet number and revision.";
                case "Document type": return "The kind of document printed on every sheet.";
                case "Drawing title": return "The words printed before each pile type's mark.";
                case "Scale": return "The scale printed in the title block. It does not change the views.";
                case "Project": return "Project name in the title block.";
                case "Zone lengths": return "Where to show zone lengths on the drawing.";
                case "Levels where cut-offs differ": return "How to label levels when piles of the same type have different cut-offs.";
                case "Project notes": return "Each line adds one note below the drawing’s own notes.";
                case "Spiral at a cage joint": return "How to join the spiral between cages.";
                case "Bar sizes": return "Bar sizes in millimetres, separated by commas.";
                case "Maximum lifted cage length": return "Longest cage the crane can lift.";
                case "Length past zone change": return "Used when Bars past zone change is set to Typed length.";
                case "Spiral height in the pile cap": return "Used when Spiral into the pile cap is on.";
                case "Coordinate grid": return "Grid for setting-out coordinates.";
                case "PDF files": return "Choose One file to save the drawings in one PDF and the bar schedules in another. Choose One file for each sheet to save them separately.";
                case "CAD files": return "Choose Separate pile types to save a DWG and a DXF for each type. Choose Whole project to save all the types in one drawing, also when you export one type. Each sheet is a layout.";
                case "CAD frame": return "An xref is a separate DWG file that other drawings show without copying it. Choose Xref file to save the border, project and company boxes once, in a file that every drawing shows. Keep it in the same folder as the drawings. Choose Inside each drawing to save complete DWG files. DXF files are always complete.";
                case "Note choices": return RebarXNotesTopic.Introduction;
                case "Warning choices": return "Which warnings to show for this project. Checks still run. Errors always show.";
                default: return null;
            }
        }
    }
}
