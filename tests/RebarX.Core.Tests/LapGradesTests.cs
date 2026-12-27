using System.Globalization;
using System.Linq;
using mbi.rebarx.core;
using RebarX.Core.Tests.Support;
using Xunit;

namespace RebarX.Core.Tests
{
    /// <summary>
    /// The blank laps follow the project's steel and concrete (#1527 and #1800, the owner's answers of 2026-12-23). Every number
    /// is worked out by hand from ACI 318-25: 1.3 fy ψg / (2.1 √f'c) under 20 mm and 1.3 fy ψg / (1.7 √f'c) from 20 mm, up to
    /// the next whole diameter.
    /// </summary>
    public class LapGradesTests
    {
        private const double Blank = double.NaN;

        private static PilePreferences Blanks(string steel, string concrete, double stock = 12000) =>
            Input.With(stock: stock, lapLong: Blank, lapSpiral: Blank, lapRing: Blank, steel: steel, concrete: concrete);

        // The steel, in the concrete of no grade: #1527's table (-7987799346).
        [Theory]
        [InlineData(null, 48, 60)]
        [InlineData("", 48, 60)]
        [InlineData("420", 48, 60)]
        [InlineData("grade 420 ", 48, 60)]
        [InlineData("B500A", 65, 81)]
        [InlineData("B500B", 65, 81)]
        [InlineData(" b500b ", 65, 81)]
        [InlineData("B500C", 65, 81)]
        [InlineData("b500", 65, 81)]
        [InlineData("500 ", 65, 81)]
        [InlineData("GRADE 500", 65, 81)]
        [InlineData("B 500 B", 65, 81)]
        [InlineData("500 MPa", 65, 81)]
        [InlineData("MPa", 48, 60)]
        [InlineData("S400", 48, 60)]     // not known: 420's
        [InlineData("550", 48, 60)]      // ACI names it, RebarX has no laps for it
        public void The_steel_grade_sets_the_blank_laps(string steel, double small, double large)
        {
            PilePreferences settings = Blanks(steel, null);
            foreach (BarRole role in new[] { BarRole.Longitudinal, BarRole.Spiral })
            {
                Assert.Equal(small, settings.LapInBars(role, 19));
                Assert.Equal(large, settings.LapInBars(role, 20));
            }
            Assert.Equal(small, settings.LapInBars(BarRole.Ring, 16));
            Assert.Equal(small, settings.LapInBars(BarRole.Ring, 25));      // a ring has one multiple at every size
        }

        // The concrete, with each steel: #1800's table (-7987846771), its checks (-7990043526), and the rest by the same sum.
        [Theory]
        [InlineData("420", "C25/30", 52, 65)]       // 52.0 exactly: not 53
        [InlineData("420", "C30/37", 48, 60)]
        [InlineData("420", "C35/45", 44, 55)]
        [InlineData("420", "C40/50", 42, 51)]
        [InlineData("B500B", "C25/30", 72, 88)]
        [InlineData("B500B", "C30/37", 65, 81)]
        [InlineData("B500B", "C35/45", 61, 75)]
        [InlineData("B500B", "C40/50", 57, 70)]
        [InlineData("420", "C45", 44, 55)]          // a cube of 45 is 35 (EN 206), where 0.8 gives 36 and 54
        [InlineData("B500B", "C45", 61, 75)]
        [InlineData("420", "C20", 65, 81)]          // a cube of 20 is 16, used as read
        [InlineData("B500B", "C20", 89, 110)]
        [InlineData("420", "C20/25", 59, 72)]
        [InlineData("B500B", "C68/80", 44, 54)]     // √68 = 8.25
        [InlineData("B500B", "C70/85", 43, 53)]     // √f'c is no more than 8.3 from here
        [InlineData("B500B", "C90/105", 43, 53)]
        [InlineData("420", "C100/115", 32, 39)]
        public void The_concrete_grade_sets_the_main_bars_blank_lap(string steel, string concrete, double small, double large)
        {
            PilePreferences settings = Blanks(steel, concrete);
            Assert.Equal(small, settings.LapInBars(BarRole.Longitudinal, 19));
            Assert.Equal(large, settings.LapInBars(BarRole.Longitudinal, 20));
        }

        // The spiral takes the main bars' or 48, whichever is longer, and a ring the small spiral bar's.
        [Theory]
        [InlineData("420", "C25/30", 52, 65)]
        [InlineData("420", "C35/45", 48, 55)]
        [InlineData("420", "C40/50", 48, 51)]
        [InlineData("420", "C60/75", 48, 48)]
        [InlineData("B500B", "C40/50", 57, 70)]
        [InlineData("B500B", "C60/75", 48, 57)]     // 46 under 20 mm by the rule
        public void A_spiral_and_a_ring_take_48_at_least(string steel, string concrete, double small, double large)
        {
            PilePreferences settings = Blanks(steel, concrete);
            Assert.Equal(small, settings.LapInBars(BarRole.Spiral, 19));
            Assert.Equal(large, settings.LapInBars(BarRole.Spiral, 20));
            Assert.Equal(small, settings.LapInBars(BarRole.Ring, 25));
        }

        [Theory]
        [InlineData(null, 30, ConcreteReading.Blank)]
        [InlineData("  ", 30, ConcreteReading.Blank)]
        [InlineData("C25/30", 25, ConcreteReading.Cylinder)]
        [InlineData(" c25 / 30 MPa ", 25, ConcreteReading.Cylinder)]
        [InlineData("25/30", 25, ConcreteReading.Cylinder)]
        [InlineData("C40", 32, ConcreteReading.Cube)]
        [InlineData("40 N/mm2", 32, ConcreteReading.Cube)]
        [InlineData("40 N/mm²", 32, ConcreteReading.Cube)]
        [InlineData("37.5", 30, ConcreteReading.Cube)]
        [InlineData("C45", 35, ConcreteReading.Cube)]
        [InlineData("C20", 16, ConcreteReading.Cube)]
        [InlineData("C125", 100, ConcreteReading.Cube)]
        [InlineData("C250", 30, ConcreteReading.Unread)]        // kg/cm2
        [InlineData("30/25", 30, ConcreteReading.Unread)]
        [InlineData("30/30", 30, ConcreteReading.Unread)]
        [InlineData("C0", 30, ConcreteReading.Unread)]
        [InlineData("C110/125", 30, ConcreteReading.Unread)]
        [InlineData("strong", 30, ConcreteReading.Unread)]
        [InlineData("C25/30/37", 30, ConcreteReading.Unread)]
        public void A_concrete_grade_is_read_as_the_cylinder_s_strength(string typed, double strength, ConcreteReading reading)
        {
            var grades = new LapGrades(null, typed);
            Assert.Equal(strength, grades.Concrete, 9);
            Assert.Equal(reading, grades.ConcreteReading);
        }

        [Fact]
        public void A_blank_lap_shortened_by_strong_concrete_is_raised_to_300_mm()
        {
            PilePreferences settings = Blanks("420", "C70/85");
            Assert.Equal(32, settings.LapInBars(BarRole.Longitudinal, 8));      // 256 mm
            Assert.Equal(300, settings.LapLength(BarRole.Longitudinal, 8));
        }

        [Fact]
        public void A_typed_lap_reads_no_grade()
        {
            PilePreferences settings = Input.With(lapLong: 40, lapSpiral: 41, lapRing: 42, steel: "B500B", concrete: "C20/25");
            Assert.Equal(40, settings.LapInBars(BarRole.Longitudinal, 25));
            Assert.Equal(41, settings.LapInBars(BarRole.Spiral, 25));
            Assert.Equal(42, settings.LapInBars(BarRole.Ring, 25));
        }

        /// <summary>An H40 in 6 m stock: 60Ø is 2,400, under half of it, and B500's 81Ø is 3,240, which K-01 refuses.</summary>
        [Theory]
        [InlineData("420", false)]
        [InlineData("B500B", true)]
        public void A_longer_blank_lap_can_be_too_long_for_the_stock(string steel, bool refused)
        {
            PileSchedule schedule = new Input { Preferences = Blanks(steel, null, 6000) }.WithLongitudinal(0, 12000, 10, 40).Build();
            Assert.Equal(refused, schedule.Issues.Any(i => i.RuleId == PileRules.LapTooLong && i.Data["role"] == "longitudinal"));
        }

        // ---- what RebarX says of a grade (K-07 to K-09) ------------------------------------------------------------------------

        [Theory]
        [InlineData(null, null, "")]
        [InlineData("B500B", "C25/30", "")]
        [InlineData("420", "C17/20", "")]
        [InlineData("S400", null, "K-07 Warning SteelGrade grade=S400 steel=420")]
        [InlineData("MPa", null, "K-07 Warning SteelGrade grade=MPa steel=420")]
        [InlineData(null, "C250", "K-08 Warning ConcreteGrade concrete=30 grade=C250 problem=unread")]
        [InlineData(null, "C20", "K-08 Warning ConcreteGrade concrete=16 cube=true grade=C20 least=17 problem=low")]
        [InlineData(null, "C16/20", "K-08 Warning ConcreteGrade concrete=16 cube=false grade=C16/20 least=17 problem=low")]
        [InlineData(null, "C40", "K-09 Warning ConcreteGrade concrete=32 grade=C40")]
        public void A_grade_RebarX_had_to_guess_is_said_while_a_lap_is_blank(string steel, string concrete, string expected)
        {
            foreach (int blank in new[] { 0, 1, 2 })
            {
                PileSchedule schedule = new Input
                {
                    Preferences = Input.With(lapLong: blank == 0 ? Blank : 40, lapSpiral: blank == 1 ? Blank : 60,
                                             lapRing: blank == 2 ? Blank : 40, steel: steel, concrete: concrete),
                }.Build();
                Assert.Equal(expected, string.Join("; ", schedule.Issues.Where(i => i.RuleId != PileRules.RingGapsDiffer && !i.RuleId.StartsWith("D-", System.StringComparison.Ordinal)).Select(Said)));
                Assert.NotEmpty(Expect.Bars(Expect.Type(schedule, "P1"), BarRole.Longitudinal));        // it stops nothing
            }
            Expect.Only(new Input { Preferences = Input.With(steel: steel, concrete: concrete) }.Build());     // all typed
        }

        private static string Said(Issue issue)
        {
            Assert.Empty(issue.Blocks);
            Assert.Equal(PileTables.Settings, Assert.Single(issue.Cells).Table);
            return issue.RuleId + " " + issue.Severity + " " + issue.Cells[0].Column + " "
                   + string.Join(" ", issue.Data.OrderBy(d => d.Key, System.StringComparer.Ordinal)
                                               .Select(d => string.Format(CultureInfo.InvariantCulture, "{0}={1}", d.Key, d.Value)));
        }
    }
}
