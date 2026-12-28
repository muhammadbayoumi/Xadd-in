using System;
using System.Collections.Generic;
using System.Linq;
using mbi.stationx.core;
using mbi.window.pages;

namespace mbi.stationx.ui
{
    /// <summary>Help for the field under the cursor, followed by the fields of its view.</summary>
    internal static class StationHelp
    {
        private static readonly Fact[] Project =
        {
            new Fact("Project name", "An optional label for the report. The workbook file name is separate."),
            new Fact("Coordinate system", "Record the grid or local reference used for E and N. StationX keeps the coordinates as entered."),
            new Fact("Alignment name", "Name this path, for example A02 North Ramp. This name appears in the summary and report.")
        };

        private static readonly Fact[] Start =
        {
            new Fact("Matching tolerance", "Enter a distance greater than 0 and at most 1 m. A blank or invalid value uses 0.030 m."),
            new Fact("Alignment start station", "Enter metres, for example 1000. The same station appears as 1+000.000 on the plan."),
            new Fact("Alignment start E", "Enter the easting of the first point in metres, for example 500000."),
            new Fact("Alignment start N", "Enter the northing of the first point in metres, for example 2500000."),
            new Fact("Alignment start azimuth", "Enter the initial tangent in decimal degrees clockwise from north. North is 0° and east is 90°.")
        };

        private static readonly Fact[] Inputs =
        {
            new Fact("No.", "Give each element a unique number. StationX calculates in ascending order. Use 1.5 to insert between 1 and 2."),
            new Fact("Type", "Choose Straight for a tangent, Arc for a constant radius or Clothoid for a gradual change of curvature."),
            new Fact("Length", "Enter a positive distance along the element in metres. For a curve, use the length along the path."),
            new Fact("Start radius", "Enter a positive radius in metres at the lower station. Leave it blank at a straight tangent."),
            new Fact("End radius", "For an arc, leave this blank or repeat the start radius. For a clothoid, leave it blank when exiting to a straight."),
            new Fact("Turn", "Look towards increasing stations. Choose Left or Right for an arc or a clothoid. Leave this blank for a straight."),
            new Fact("Start station", "The first element uses the alignment start station. Each following element begins where the preceding one ends."),
            new Fact("End station", "StationX adds the length to the start station. An 80 m element starting at 1+000.000 ends at 1+080.000.")
        };

        private static readonly FactSection Types = new FactSection("Entering elements", new[]
        {
            new Fact("Straight", "Enter the length and leave both radii and Turn blank."),
            new Fact("Arc", "Enter the length, start radius and turn. A right arc of radius 120 m uses 120 and Right."),
            new Fact("Clothoid", "The end radii must differ. For an 80 m transition from a straight to a 120 m right arc, enter length 80, leave Start radius blank, set End radius to 120 and choose Right.")
        }, note: "At a clothoid joint, match the radius and turn of the adjoining curve. A blank radius at a tangent means infinite radius.");

        private static readonly Fact RowNumber = new Fact("No.", "The element number from Inputs. Geometry follows increasing numbers even when the table rows are out of order.");
        private static readonly Fact ElementType = new Fact("Type", "The shape chosen in Inputs. Select a row to locate the element in Plan.");

        private static readonly Fact[] Results =
        {
            RowNumber, ElementType,
            new Fact("Start E", "Easting of the element’s first point in metres."),
            new Fact("Start N", "Northing of the element’s first point in metres."),
            new Fact("Start azimuth", "Direction of the tangent at the start, in degrees clockwise from north."),
            new Fact("End E", "Easting of the final point in metres. This is the next element’s start easting."),
            new Fact("End N", "Northing of the final point in metres. This is the next element’s start northing."),
            new Fact("End azimuth", "Direction of the tangent at the end, in degrees clockwise from north. The next element starts in this direction.")
        };

        private static readonly Fact[] Curves =
        {
            RowNumber, ElementType,
            new Fact("Length", "Distance along the element in metres. Change it in Inputs."),
            new Fact("Deflection", "Change in tangent direction, in degrees. Right turns are positive and left turns are negative, including turns through north."),
            new Fact("Centre E", "Easting of the centre of a circular arc in metres. Only arcs have a single centre."),
            new Fact("Centre N", "Northing of the centre of a circular arc in metres. Only arcs have a single centre."),
            new Fact("Clothoid A", "The transition parameter in metres. For a straight joining an arc, A is the square root of length times radius. This value appears only for clothoids.")
        };

        private static readonly Fact[] Report =
        {
            new Fact("Summary", "Review the station range, total length and checks for the current inputs."),
            new Fact("Elements", "Read horizontal elements, coordinates and curve details in ascending No. order."),
            new Fact("Issues", "Check the affected inputs if geometry is unavailable. Row numbers start at the first data row of each input table."),
            new Fact("Save as", "Finish editing and leave the row. Saving the project writes a fresh StationX Report in the new workbook.")
        };

        internal static FactsBody Body(string tableId, string column, string setting, string view)
        {
            if (tableId == StationXLayout.ProjectTable)
            {
                bool names = StationPages.TextSetting(setting) || (setting == null && view == StationPages.Project);
                return Fields(names ? "Project" : "Alignment start", names ? Project : Start, setting,
                    "Edit the Value cell. StationX supplies the setting name and unit.");
            }
            if (tableId == null && view == StationDrawing.Id)
                return Fields("Drawing", new[] {
                    new Fact("Alignment plan", "The A3 preview and both export commands use the same sheet. Change geometry in Alignment."),
                    new Fact("Export PDF", "Save the plotted plan. Use Save for the editable workbook."),
                    new Fact("Export CAD", "The menu writes DWG and DXF together in paper millimetres. Coordinates on the sheet are in metres. Use Results for project coordinates.")
                }, null, null);
            if (tableId == null && view == "report")
                return Fields("Report", Report, null, null);
            if (tableId == null && view == StationPages.Project)
                return Fields("Project", Project, null, "Enter names and the coordinate reference in the Value column.");

            string current = tableId == StationXLayout.AlignmentTable ? column : null;
            const string readOnly = "This view is read only. Return to Inputs to edit an element.";
            if (view == AlignmentTable.Results) return Fields("Results", Results, current, readOnly);
            if (view == AlignmentTable.Curves) return Fields("Curves", Curves, current, readOnly);

            if (tableId == null)
                return new FactsBody("Alignment", new[]
                {
                    new FactSection("Start", Start),
                    Types,
                    new FactSection("Views", new[]
                    {
                        new Fact("Inputs", "Enter the start values and horizontal elements. Select a field for help."),
                        new Fact("Results", "Review the coordinates and tangent directions at both ends."),
                        new Fact("Curves", "Review deflection, arc centres and clothoid parameters.")
                    })
                }, look: FactsLook.Words);
            return Fields("Horizontal elements", Inputs, current,
                "Add numbered row assigns the next whole number. Add element lets you enter your own number.", Types);
        }

        private static FactsBody Fields(string title, Fact[] fields, string selected, string note, FactSection extra = null)
        {
            var sections = new List<FactSection>();
            Fact current = fields.FirstOrDefault(f => string.Equals(f.Name, selected?.Trim(), StringComparison.OrdinalIgnoreCase));
            if (current != null)
                sections.Add(new FactSection(null, new[] { new Fact(current.Name, current.Value, current: true) }, card: true));
            sections.Add(new FactSection(current == null ? null : "Other fields",
                fields.Where(f => f != current), note: note));
            if (extra != null) sections.Add(extra);
            return new FactsBody(title, sections, look: FactsLook.Words);
        }
    }
}
