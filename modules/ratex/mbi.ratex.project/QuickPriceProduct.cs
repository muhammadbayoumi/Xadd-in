using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using mbi.platform.editing;
using mbi.platform.modules;
using mbi.platform.projects;
using mbi.platform.validation;
using mbi.ratex.core;

namespace mbi.ratex.project
{
    /// <summary>The caller supplies the initial data. Opening a file uses that file's input row.</summary>
    public sealed class QuickPriceProduct : IProduct
    {
        public const string Item = "EXC-0001";
        public const string ItemsPage = "items", ResourcesPage = "resources", ProductionPage = "production", PricePage = "pricing";

        public static string InputPage(string field)
        {
            switch (field)
            {
                case Quantity: return ItemsPage;
                case Hire: case Litres: case Diesel: case Workers: case Wage: return ResourcesPage;
                default: return ProductionPage;
            }
        }
        public const string Quantity = "Quantity", Output = "Output override", Hire = "Hire incl. operator",
            Litres = "Diesel use", Diesel = "Diesel price", Workers = "Workers", Wage = "Pay per worker",
            Bucket = "Bucket capacity", Fill = "Bucket fill", Cycle = "Cycle time", Efficiency = "Job efficiency",
            Swell = "Loose / bank volume", Hours = "Hours per day";

        public static readonly TableSchema Inputs = InputSchema("EGP");
        public static TableSchema InputSchema(string currency) => new TableSchema("excavation", "RateX_Excavation", Array.Empty<string>(),
            new[] {
                Number(Quantity, "m³"), Number(Output, "m³/h", false), Number(Hire, currency + "/h"),
                Number(Litres, "L/h"), Number(Diesel, currency + "/L"), new ColumnSpec(Workers, ColumnType.Integer, true),
                Number(Wage, currency + "/h"), Number(Bucket, "m³"), Number(Fill, "%"), Number(Cycle, "s"),
                Number(Efficiency, "%"), Number(Swell, null), Number(Hours, "h")
            }, new TableSheetLayout("Excavation inputs"));

        private static ColumnSpec Number(string name, string unit, bool required = true) =>
            new ColumnSpec(name, ColumnType.Number, required, unit: unit, numberFormat: "0.####");

        public string Id => "ratex";
        public string Name => "RateX";
        public string Glyph => "calculator";
        public string ResultsName => "the direct costs";
        public ProjectFormat Format { get; }
        public string SectionOf(string tableId) => ItemsPage;
        public IProductProject Open(IProject project, IModuleLog log) => new QuickPriceProject(project, _clock);
        private readonly Func<DateTimeOffset> _clock;

        public QuickPriceProduct(Excavation initial, Func<DateTimeOffset> clock)
        {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            if (initial == null) throw new ArgumentNullException(nameof(initial));
            var row = new Dictionary<string, CellValue> {
                [Quantity] = Value(initial.Quantity), [Hire] = Value(initial.Hire), [Litres] = Value(initial.Litres),
                [Diesel] = Value(initial.Diesel), [Workers] = Value(initial.Workers), [Wage] = Value(initial.Wage),
                [Bucket] = Value(initial.Bucket), [Fill] = Value(initial.Fill), [Cycle] = Value(initial.Seconds),
                [Efficiency] = Value(initial.Efficiency), [Swell] = Value(initial.Swell), [Hours] = Value(initial.Hours),
                [Output] = initial.Override.HasValue ? Value(initial.Override.Value) : CellValue.Empty
            };
            Format = new ProjectFormat(Name, 2, new[] { Inputs, ItemBook.Schema, PricingInputs.Schema },
                new Dictionary<string, IReadOnlyList<IReadOnlyDictionary<string, CellValue>>> { [Inputs.TableId] = new[] { row }, [ItemBook.Schema.TableId] = new[] { ItemBook.First(initial) } });
        }

        internal static CellValue Value(decimal n) => CellValue.FromNumber((double)n);

        internal static string Read(WorkbookSnapshot snapshot, out ExcavationPrice price, out string page)
        {
            price = null;
            page = ItemsPage;
            var rows = snapshot.Tables[Inputs.TableId].Rows;
            if (rows.Count != 1) return "Use one excavation record for this quick price.";
            var r = rows[0];
            foreach (var column in Inputs.Columns)
            {
                string name = column.Header;
                page = InputPage(name);
                var cell = r[name];
                if (name == Output && cell.IsBlank) continue;
                if (cell.Kind != CellKind.Number || !(cell.Number >= (name == Workers ? 0 : 0.0001) && cell.Number <= 1000000000))
                    return name + " needs a number from " + (name == Workers ? "0" : "0.0001") + " to 1,000,000,000.";
                if (name == Efficiency && cell.Number > 100) return "Job efficiency cannot exceed 100%.";
                if (name == Hours && cell.Number > 24) return "Hours per day cannot exceed 24.";
                if (name == Workers && cell.Number != Math.Truncate(cell.Number)) return "Enter a whole number of workers.";
            }
            decimal N(string name) => (decimal)r[name].Number;
            page = ProductionPage;
            try
            {
                price = new Excavation(N(Quantity), N(Hire), N(Litres), N(Diesel), N(Workers), N(Wage),
                    N(Bucket), N(Fill), N(Cycle), N(Efficiency), N(Swell), N(Hours),
                    r[Output].IsBlank ? (decimal?)null : N(Output)).Price();
                return null;
            }
            catch (ArithmeticException) { return "Check the scale of the quantities and production factors."; }
            catch (ArgumentOutOfRangeException) { return "Check the production factors. Output must be positive."; }
        }
    }

    public sealed class QuickPriceProject : IProductProject
    {
        private readonly IProject _project;
        private readonly Func<DateTimeOffset> _clock;
        internal QuickPriceProject(IProject project, Func<DateTimeOffset> clock)
        {
            _project = project;
            _clock = clock;
        }

        public Task<FindingSet> ValidateAsync(WorkbookSnapshot snapshot, CancellationToken cancellation)
        {
            cancellation.ThrowIfCancellationRequested();
            string issue = QuickPriceProduct.Read(snapshot, out _, out var page);
            var findings = new List<Finding>();
            if (issue != null) findings.Add(new Finding("RX-01", Severity.Error, issue, null,
                page, null, null, new[] { QuickPriceProduct.PricePage }));
            return Task.FromResult(new FindingSet(findings, 1, null));
        }

        public bool IsCurrent => _project.Results?.InputFingerprint == _project.Edits.Current.Fingerprint;
        public string Preview(out ExcavationPrice price, out string page) => QuickPriceProduct.Read(_project.Edits.Current, out price, out page);

        public string Calculate()
        {
            var snapshot = _project.Edits.Current;
            string issue = QuickPriceProduct.Read(snapshot, out var price, out _);
            if (issue != null) return issue;
            var pricing = PricingInputs.Read(snapshot);
            var stamp = new ResultStamp("RateX Quick Price", _clock(), typeof(Excavation).Assembly.GetName().Version.ToString(),
                2, _project.Name, pricing.Label + " · Example inputs. Direct cost only.");
            var sheets = new ResultSheetSet(stamp, new[] { new ResultSheet("Quick Price", PriceSheet.Blocks(price, pricing)) });
            _project.WriteResults(sheets, snapshot.Fingerprint);
            return null;
        }

        public void Dispose() { }
    }
}
