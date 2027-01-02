using System;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.window.pages;
using RebarX.UI.Tests;
using Xunit;
using static mbi.rebarx.core.PileTables;
using static mbi.rebarx.pages.RebarXSettingsBlanks;

namespace RebarX.Pages.Tests
{
    public class RebarXSettingsBlanksTests
    {
        private static string Header(string column) => RebarXTables.HeaderOf(Settings, column);
        private static RecordBlank Blank(string column) => Of(Header(column))(_ => CellValue.Empty);
        private static PileInput Read(params (string column, object value)[] cells) =>
            PileInput.Read(Example.Workbook(Sheet.Read(RebarXTables.Settings, RebarXTables.Settings.Columns
                .Select(c => cells.FirstOrDefault(x => Header(x.column) == c.Header).value).ToArray())));

        private static void Check(string column, CellValue value, string words = null)
        {
            var blank = Blank(column);
            Assert.Equal(value, blank.Value);
            Assert.Equal(words, blank.Words);
        }

        [Fact]
        public void Every_column_with_unread_inputs() => Columns(true);

#if NETFRAMEWORK
        [Fact]
        public void Every_release_column()
        {
            var domain = AppDomain.CreateDomain("Release settings", null, AppDomain.CurrentDomain.SetupInformation);
            try { domain.DoCallBack(Release); }
            finally { AppDomain.Unload(domain); }
        }

        private static void Release()
        {
            AppContext.SetSwitch(RebarXTables.UnreadInputsSwitch, false);
            Columns(false);
        }
#endif

        private static void Columns(bool shows)
        {
            Assert.Equal(shows, RebarXTables.ShowsUnreadInputs);
            Assert.Equal(NoDefault.Where(c => !RebarXTables.IsLeftOut(Settings, c)).Select(Header).OrderBy(h => h),
                RebarXTables.Settings.Columns.Select(c => c.Header).Where(h => Of(h) == null).OrderBy(h => h));
        }

        private static readonly string[] NoDefault = { RebarXTables.ProjectName, RebarXTables.DrawnBy, RebarXTables.CheckedBy,
            RebarXTables.ApprovedBy, RebarXTables.Notes, Slump, ConcreteMethod, ConcreteTests, RebarXTables.WarningChoices, RebarXTables.NoteChoices,
            RebarXTables.DrawingNumberPrefix, RebarXTables.DocumentType, RebarXTables.DrawingTitle, RebarXTables.Scale };

        [Fact]
        public void Empty_text_and_warnings_have_no_substitute()
        {
            var input = Read();
            foreach (var column in NoDefault)
            {
                Assert.Empty(input.SettingText(column));
                Assert.Null(Of(Header(column)));
            }
            Assert.Empty(input.ProjectNotes);
            Assert.Empty(input.Warnings.Text);
        }

        [Fact]
        public void Choices_match_the_blank_reading()
        {
            var input = Read();
            var prefs = input.Project.Preferences;
            Assert.Equal(mbi.rebarx.core.SpiralAtCageJoint.Lap, prefs.SpiralAtCageJoint);
            Assert.All(RebarXTables.BlankChoices(Settings), pair =>
            {
                string column = RebarXTables.CoreColumns(Settings).Single(c => Header(c) == pair.Key);
                Check(column, pair.Value);
                if (column == RebarXTables.LegalOwner)
                    Assert.Equal(input.LegalOwner, RebarXTables.LegalOwnerChoice(pair.Value));
                else if (column == RebarXTables.PdfFiles)
                    Assert.False(RebarXTables.SeparatePdfs(input));
                else if (column == RebarXTables.CadDrawings)
                    Assert.False(RebarXTables.OneDrawing(input));
                else if (column == RebarXTables.CadFrame)
                    Assert.False(RebarXTables.CompleteDrawings(input));
                else if (pair.Value.Kind == CellKind.Boolean)
                    Assert.Equal(Options.Of(prefs, column), Convert.ToInt32(pair.Value.Boolean));
                else
                    Assert.Equal(Options.Of(prefs, column), RebarXTables.ChoiceNumber(Settings, column, pair.Value));
            });
        }

        [Theory]
        [InlineData(null, false)]
        [InlineData("One file", false)]
        [InlineData("One file for each sheet", true)]
        [InlineData("many", false)]
        public void Pdf_choice(string text, bool apart)
        {
            var input = Read((RebarXTables.PdfFiles, text));
            Assert.Equal(apart, RebarXTables.SeparatePdfs(input));
            Assert.True(RebarXTables.Settings.FindColumn("PDF files").WarnOnInvalidChoice);
        }

        [Theory]
        [InlineData(null, null, false, false)]
        [InlineData("One for each pile type", "In its own file", false, false)]
        [InlineData("One for the project", "Inside each drawing", true, true)]
        [InlineData("many", "somewhere", false, false)]
        public void Cad_choices(string drawings, string frame, bool one, bool complete)
        {
            var input = Read((RebarXTables.CadDrawings, drawings), (RebarXTables.CadFrame, frame));
            Assert.Equal(one, RebarXTables.OneDrawing(input));
            Assert.Equal(complete, RebarXTables.CompleteDrawings(input));
            foreach (string header in new[] { "CAD drawings", "CAD frame" })
            {
                Assert.True(RebarXTables.Settings.FindColumn(header).WarnOnInvalidChoice);
                Assert.True(RebarXTables.Settings.FindColumn(header).QuietWhenMissing);
            }
        }

        [Fact]
        public void Numbers_match_the_schedule()
        {
            var schedule = PileSchedule.Build(Read().Project);
            var type = Assert.Single(schedule.Types);
            var p = schedule.Preferences;
            var i = schedule.Inputs;
            void Number(string column, double value, string words = null) => Check(column, CellValue.FromNumber(value), words);
            Assert.All(new (string, double)[] {
                (StockLength, p.StockLength), (MinClearSpacing, p.MinClearSpacing), (BottomCover, type.BottomCover.Value),
                (Embedment, type.Cap.Embedment), (CslTubeDiameter, i.CslTubeDiameter.Value), (CslAboveCutOff, i.CslAboveCutOff.Value),
                (SpacerFewest, i.SpacerFewest.Value), (SpacerSpacing, i.SpacerSpacing.Value), (OverCasting, i.OverCasting.Value),
                (PositionTolerance, i.PositionTolerance.Value)
            }, x => Number(x.Item1, x.Item2));
            Number(VerticalityTolerance, i.VerticalityTolerance.Value, "1:" + i.VerticalityTolerance.Value);
        }

        [Fact]
        public void Grades_and_bar_sizes_match_the_reading()
        {
            var grades = Read().Project.Preferences.LapGrades;
            Check(ConcreteGrade, CellValue.Empty, grades.Concrete + " MPa");
            Check(SteelGrade, CellValue.Empty, grades.Steel + " MPa");
            var sizes = PileInput.BarSizes(Sheet.Read(RebarXTables.Settings, Sheet.Row()));
            Check(RebarXTables.BarSizes, CellValue.FromText(string.Join(", ", sizes)));
        }

        [Fact]
        public void Descriptions_match_the_scheduled_cage()
        {
            var input = Read((SpiralIntoCap, true));
            var schedule = PileSchedule.Build(input.Project);
            var type = Assert.Single(schedule.Types);
            Assert.Equal(input.Project.Types.Single().Cover.Value, type.Cover);
            Check(Cover, CellValue.Empty, "By pile type");
            Assert.True(double.IsNaN(schedule.Preferences.BarsPastZoneChangeLength));
            Check(BarsPastZoneChangeLength, CellValue.Empty, "No typed length");
            Assert.Contains(schedule.Issues, i => i.RuleId == PileRules.AutomaticProjection);
            Check(Projection, CellValue.Empty, "Development length (Ld)");
            double end = type.Placements.Where(b => b.Role == BarRole.Longitudinal).Min(b => b.From);
            double spiral = type.Placements.Where(b => b.InCap && b.Role == BarRole.Spiral).Min(b => b.From);
            Check(SpiralIntoCapLength, CellValue.Empty, (spiral - end) + " mm below bar ends");

            // Crowd the lap so the schedule reports the minimum it actually applied.
            var bars = Sheet.Read(RebarXTables.Find(Longitudinal), Sheet.Row("P1", 1, 18000, 26, 25));
            var crowded = PileSchedule.Build(PileInput.Read(Example.Workbook(bars)).Project);
            Assert.Contains(crowded.Issues, i => i.RuleId == PileRules.ClearSpacing && i.Data.ContainsKey("lap")
                && i.Data["minimum"] == crowded.Preferences.MinClearSpacing.ToString(CultureInfo.InvariantCulture));
            Check(MaxAggregateSize, CellValue.Empty, "Keep minimum spacing");
        }

        [Theory]
        [InlineData(420, "C40/50")]
        [InlineData("B500B", null)]
        [InlineData(null, null)]
        public void Laps_follow_both_grades(object steel, string concrete)
        {
            var grades = Read((SteelGrade, steel), (ConcreteGrade, concrete)).Project.Preferences.LapGrades;
            CellValue Value(string h) => h == Header(SteelGrade) && steel is int n ? CellValue.FromNumber(n)
                : h == Header(SteelGrade) && steel is string s ? CellValue.FromText(s)
                : h == Header(ConcreteGrade) && concrete != null ? CellValue.FromText(concrete) : CellValue.Empty;
            Assert.All(new[] { (LapLongitudinal, BarRole.Longitudinal), (LapSpiral, BarRole.Spiral), (LapRing, BarRole.Ring) }, x =>
            {
                var blank = Of(Header(x.Item1))(Value);
                string Lap(double bar) => grades.LapInBars(x.Item2, bar).ToString("0.##", CultureInfo.InvariantCulture) + "d";
                string small = Lap(19), large = Lap(20);
                Assert.Equal(CellValue.Empty, blank.Value);
                Assert.Equal(x.Item2 == BarRole.Ring || small == large ? small : small + " to 19 mm, " + large + " from 20 mm", blank.Words);
                Assert.Contains("blank = " + blank.Words, RebarXSettings.LapSource(x.Item2, grades));
            });
        }

        [Fact]
        public void Same_function_reads_the_changed_grade()
        {
            var lap = Of(Header(LapLongitudinal));
            string before = lap(_ => CellValue.Empty).Words;
            string after = lap(h => h == Header(SteelGrade) ? CellValue.FromText("B500B") : CellValue.Empty).Words;
            Assert.NotEqual(before, after);
        }

        [Theory]
        [InlineData(9000)]
        [InlineData(null)]
        [InlineData("9000")]
        public void Lift_limit_follows_only_numeric_stock(object stock)
        {
            var blank = Of(Header(MaxLiftedCageLength))(h => h != Header(StockLength) || stock == null ? CellValue.Empty
                : stock is int n ? CellValue.FromNumber(n) : CellValue.FromText((string)stock));
            double limit = Read((StockLength, stock)).Project.Preferences.CageLimit;
            Assert.Equal(double.IsNaN(limit) ? CellValue.Empty : CellValue.FromNumber(limit), blank.Value);
            Assert.Equal(double.IsNaN(limit) ? "Stock length" : "Stock length \u00b7 " + limit.ToString("#,##0", CultureInfo.InvariantCulture) + " mm", blank.Words);
        }

        [Theory]
        [InlineData(0, true, 12000)]
        [InlineData(500, true, 12000)]
        [InlineData(40000, true, 12000)]
        [InlineData(11990, true, 11975)]
        [InlineData(11990, false, 11990)]
        public void Lift_limit_says_the_stock_the_schedule_uses(double stock, bool roundAsCode, double used)
        {
            var schedule = PileSchedule.Build(Read((StockLength, stock), (RoundAsCode, roundAsCode)).Project);
            Assert.Equal(used, schedule.Preferences.CageLimit);
            var blank = Of(Header(MaxLiftedCageLength))(h => h == Header(StockLength) ? CellValue.FromNumber(stock)
                : h == Header(RoundAsCode) ? CellValue.FromBoolean(roundAsCode) : CellValue.Empty);
            Assert.Equal(CellValue.FromNumber(used), blank.Value);
            Assert.Equal("Stock length \u00b7 " + used.ToString("#,##0", CultureInfo.InvariantCulture) + " mm", blank.Words);
        }
    }
}
