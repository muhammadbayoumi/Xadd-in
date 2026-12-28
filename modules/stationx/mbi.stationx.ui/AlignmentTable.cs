using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.modules;
using mbi.platform.window;
using mbi.stationx.core;
using mbi.window.pages;

namespace mbi.stationx.ui
{
    /// <summary>Three views over the same project rows. The store always owns the six original inputs.</summary>
    internal sealed class AlignmentTable
    {
        internal const string Inputs = "Inputs", Results = "Results", Curves = "Curves";
        private const string T2 = StationXLayout.AlignmentTable;
        private readonly StationProject _work;
        private readonly IProject _project;
        private readonly TablePart _inputs;
        private readonly TablePart _results;
        private readonly TablePart _curves;
        private ProjectRead _seen;
        private Dictionary<int, AlignmentDetails> _details;

        internal AlignmentTable(IProject project, StationProject work)
        {
            _work = work;
            _project = project;
            var schema = StationProduct.Schema(StationProduct.Elements);
            _inputs = new TablePart(schema)
                .WithCaption("Horizontal elements · Calculated in No. order")
                .WithWords(new TablePartWords("Add element", "New element", "Enter a number, type and length for the first element."))
                .WithFaultsInFindings()
                .WithDerived(new[]
                {
                    Station("Start station", d => d.Start.Station),
                    Station("End station", d => d.End.Station)
                });

            // A projection has no key operations or new row. Sheet rows and entity references
            // continue to refer to the original T2, even when its numbers are not in file order.
            var columns = schema.Columns.Where(c => c.Header == "No." || c.Header == "Type").ToArray();
            var projection = new TablePart(new TableSchema(T2, schema.DefaultName, Array.Empty<string>(), columns, schema.Layout))
                .WithNewRow(null, "No.", "Type").WithFaultsInFindings();
            _results = projection.WithCaption("Coordinates and tangent directions · Read only")
                .WithDerived(new[]
                {
                    Number("Start E", d => d.Start.Point.E), Number("Start N", d => d.Start.Point.N),
                    Angle("Start azimuth", d => d.StartAzimuth),
                    Number("End E", d => d.End.Point.E), Number("End N", d => d.End.Point.N),
                    Angle("End azimuth", d => d.EndAzimuth)
                });
            _curves = projection.WithCaption("Curve geometry · Positive deflection turns right")
                .WithDerived(new[]
                {
                    Number("Length", d => d.Length),
                    Angle("Deflection", d => d.Deflection),
                    Number("Centre E", d => d.Centre?.E),
                    Number("Centre N", d => d.Centre?.N),
                    Number("Clothoid A", d => d.ClothoidA)
                });
        }

        internal TablePart Part(string view) => view == Results ? _results : view == Curves ? _curves : _inputs;

        private DerivedColumn Station(string heading, Func<AlignmentDetails, double> value) =>
            new DerivedColumn(heading, "Turn",
                rows => Values(rows, d => CellValue.FromText(StationDisplay.FormatStation(value(d)))), numeric: true);

        private DerivedColumn Angle(string heading, Func<AlignmentDetails, double?> value) =>
            Number(heading, value, "0.000000", "°");

        private DerivedColumn Number(string heading, Func<AlignmentDetails, double?> value,
                                     string format = "0.000", string unit = "m") =>
            new DerivedColumn(heading, "Type", rows => Values(rows, d =>
            {
                double? number = value(d);
                return number.HasValue ? CellValue.FromNumber(number.Value) : CellValue.Empty;
            }), format, numeric: true, unit: unit);

        private IReadOnlyList<CellValue> Values(IReadOnlyList<TableEditorRow> rows, Func<AlignmentDetails, CellValue> value)
        {
            var values = new CellValue[rows.Count];
            var read = _work.Read;
            if (_seen != read)
            {
                _details = new Dictionary<int, AlignmentDetails>();
                if (read.Alignment != null)
                {
                    var source = _project.Edits.Current.Tables[T2].Rows;
                    for (int i = 0; i < read.ElementRows.Count; i++)
                        _details.Add(source[read.ElementRows[i]].SheetRow, read.Alignment.Details(i));
                }
                _seen = read;
            }
            for (int i = 0; i < rows.Count; i++)
                if (_details.TryGetValue(rows[i].SheetRow, out var detail)) values[i] = value(detail);
            return values;
        }

        internal static IEnumerable<ChoiceRowRun> Summary(ProjectRead read)
        {
            if (!string.IsNullOrWhiteSpace(read.AlignmentName)) yield return new ChoiceRowRun(read.AlignmentName);
            var alignment = read.Alignment;
            if (alignment == null)
            {
                yield return new ChoiceRowRun("Complete the alignment to see its range and length.");
                yield break;
            }
            yield return new ChoiceRowRun("Sta ", StationDisplay.FormatStation(alignment.StartStation) +
                " → " + StationDisplay.FormatStation(alignment.EndStation), FallbackKind.Derived);
            yield return new ChoiceRowRun("Length ", (alignment.EndStation - alignment.StartStation)
                .ToString("0.000", CultureInfo.InvariantCulture) + " m", FallbackKind.Derived);
            yield return new ChoiceRowRun(read.ElementRows.Count == 1 ? "1 element" : read.ElementRows.Count + " elements");
        }
    }
}
