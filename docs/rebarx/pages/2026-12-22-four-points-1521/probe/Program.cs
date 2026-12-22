using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;

// The column-width finding: does main's RebarXSheet2.Of refuse a type for its width alone? CS-13's pile (two runs of main
// bars, cover 75, a 20 m cage), with one spiral zone so it has two cuts, at diameters around the width limit the layout's
// constants give (D/10 + 47.04 + 6 + (D - 2 cover)/10 + 20 <= the middle column's width).
internal static class Program
{
    private const BindingFlags Any = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

    private static int Main(string[] args)
    {
        Assembly cases = Assembly.Load("Harness");
        object cs13 = ((IEnumerable)cases.GetType("Cases", true).GetMethod("All", Any).Invoke(null, null)).Cast<object>()
                      .Single(c => (string)Field(c, "Id") == "cs13");
        var source = (PileProject)Field(cs13, "Project");
        var title = (TitleBlock)Field(cs13, "Title_");
        var parties = (IReadOnlyList<Party>)Field(cs13, "Parties");
        var revisions = (IReadOnlyList<Revision>)Field(cs13, "Revisions");
        var references = (IReadOnlyList<Reference>)Field(cs13, "References");
        Type layout = typeof(RebarXSheet2).GetNestedType("Layout", BindingFlags.NonPublic);

        foreach (double d in new[] { 1600.0, 1640.0, 1650.0, 1652.0, 1660.0, 1700.0, 1800.0 })
        {
            var project = new PileProject(source.Preferences,
                new[] { new PileTypeRow(0, "W1", d, 75, 20000, null) },
                new[] { new LongitudinalZoneRow(0, "W1", 0, 10000, 24, 25), new LongitudinalZoneRow(1, "W1", 10000, 20000, 12, 25) },
                new[] { new SpiralZoneRow(0, "W1", 0, 20000, 12, 150) },
                new[] { new RingZoneRow(0, "W1", 0, 20000, 20, 2500) },
                new[] { new PileRow(0, "W1-1", "W1", 3500, 3500, -2.0, -22.075, OnKeyPlan.No, "PC-W1", null),
                        new PileRow(1, "W1-2", "W1", 7100, 3500, -2.0, -22.075, OnKeyPlan.No, "PC-W1", null) },
                new[] { new PileCapRow(0, "PC-W1", 2000) });
            PileSchedule schedule = PileSchedule.Build(project);
            PileTypeSchedule type = schedule.Types.Single();
            var cuts = (ICollection)typeof(PileSections).GetMethod("CutsOf", Any).Invoke(null, new object[] { type });
            double right = (double)layout.GetMethod("MainBarsRight", Any).Invoke(null, new object[] { type });
            double middleX = right + K("MainBarsGap") - K("ElevationLeft") + K("ElevationWidth") + K("MiddleGap");
            double w = RebarXSheet2.BlocksColumn.MinX - middleX;
            double largestA = type.Bars.Where(b => b.Role != BarRole.Longitudinal && b.A.HasValue).Select(b => b.A.Value).DefaultIfEmpty(0).Max();
            double need = 2 * K("UnitEdge") + K("UnitLeft") + d / K("SectionRatio") + K("UnitLead") + K("CallOutRoom")
                          + K("DetailsGap") + largestA / K("SectionRatio") + K("DetailsMore");
            string result;
            try
            {
                var notes = SheetNotes.Lines(type, project.Preferences, new string[0]);
                RebarXSheet2.Of(type, title, notes, parties, revisions, references, schedule.KeyPlan(type), 3, "probe");
                result = "DRAWN" + (RebarXSheet2.DetailsLeftOut(type) != null ? " (details left out)" : "");
            }
            catch (Exception e) { result = "REFUSED " + e.GetType().Name + ": " + e.Message; }
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "D {0} cuts {1} cover {2} A {3} width {4:0.##} need {5:0.##} -> {6}",
                d, cuts.Count, type.Cover, largestA, w, need, result));
        }
        return 0;
    }

    private static double K(string name)
        => Convert.ToDouble(typeof(RebarXSheet2).GetField(name, Any).GetValue(null), CultureInfo.InvariantCulture);

    private static object Field(object o, string name)
        => o.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).GetValue(o);
}
