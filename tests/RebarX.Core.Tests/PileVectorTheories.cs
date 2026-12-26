using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using mbi.rebarx.core;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using RebarX.Core.Tests.Support;
using Xunit;

namespace RebarX.Core.Tests
{
    /// <summary>
    /// The model's vectors (tools/rebarx/pile_model.py, schema rebarx-pile-vectors/27): one theory row per case, every
    /// expected field compared, the issues as a set. Lengths and counts must be equal; every other number within a
    /// relative 1e-9, so the same run passes on net8.0, net48 x64 and net48 x86.
    /// </summary>
    public class PileVectorTheories
    {
        private const string Schema = "rebarx-pile-vectors/27";
        private const double Relative = 1e-9;

        private static readonly Lazy<JObject> VectorDoc = new Lazy<JObject>(Load);

        public static IEnumerable<object[]> CaseIds()
        {
            return Cases().Select(c => new object[] { (string)c["id"] });
        }

        [Fact]
        public void The_vector_file_has_its_schema_and_cases()
        {
            Assert.Equal(Schema, (string)VectorDoc.Value["schema"]);
            Assert.Equal("mm", (string)VectorDoc.Value["units"]);
            Assert.True(Cases().Count() >= 5, "Too few vector cases.");
        }

        [Theory]
        [MemberData(nameof(CaseIds))]
        public void The_core_reproduces_the_model(string id)
        {
            JObject @case = Cases().Single(c => (string)c["id"] == id);
            PileSchedule schedule = PileSchedule.Build(ReadInput((JObject)@case["input"]));
            Expect.Consistent(schedule);

            var check = new Check();
            Compare(schedule, (JObject)@case["expect"], check);

            Assert.True(check.Failures.Count == 0,
                check.Failures.Count + " of " + check.Comparisons + " comparisons failed:\n" + string.Join("\n", check.Failures));
            Assert.True(check.Comparisons > 0, id + " compared nothing.");
        }

        /// <summary>
        /// The laps of each type's bar lines (#1583), the lines that lap alike counted together, as the model has them: where,
        /// how long, and the bar each is sized by, "-" where no lap rule sized it.
        /// </summary>
        [Theory]
        [MemberData(nameof(CaseIds))]
        public void The_core_gives_the_models_laps(string id)
        {
            JObject @case = Cases().Single(c => (string)c["id"] == id);
            var expected = @case["expect"]["types"].Select(t => (string)t["type"] + ": " + string.Join(", ", t["laps"].Select(l =>
                LapText((double)l["from"], (double)l["to"], (double?)l["bar"] ?? double.NaN, (int)l["lines"]))));

            var actual = PileSchedule.Build(ReadInput((JObject)@case["input"])).Types.Select(t => t.Mark + ": " + string.Join(", ",
                t.Lines.SelectMany(line => line.Laps)
                 .GroupBy(l => (From: Math.Round(l.From, 6), To: Math.Round(l.To, 6), Bar: double.IsNaN(l.Bar) ? 0 : l.Bar))
                 .OrderBy(g => g.Key.From).ThenBy(g => g.Key.To).ThenBy(g => g.Key.Bar)
                 .Select(g => LapText(g.Key.From, g.Key.To, g.First().Bar, g.Count()))));

            Assert.Equal(expected, actual);
        }

        private static string LapText(double from, double to, double bar, int lines)
        {
            return string.Format(CultureInfo.InvariantCulture, "{0:0.###}-{1:0.###} by {2} x{3}", from, to,
                                 double.IsNaN(bar) ? "-" : bar.ToString(CultureInfo.InvariantCulture), lines);
        }

        /// <summary>
        /// Every case the model writes, each with the comparisons it makes, as StationX's vector harness pins its files: a
        /// case dropped from the file, or a field the harness stops comparing, fails here and not in silence.
        /// </summary>
        [Fact]
        public void Every_case_is_compared_field_by_field()
        {
            // #1447 added the cutting notices, K-04 to K-06: one comparison more for each a case's runs give.
            // #1544 moved the shared cut-off from the cap to the type: one comparison more for each type without a cap.
            // #1523 added the toes, the shaft below the cage and the bottom cover: five comparisons more for each type.
            // #1936 adds one count per wound zone and eight comparisons per stretch (bounds and two turn ranges).
            var pinned = new Dictionary<string, int>(StringComparer.Ordinal)
            {
                { "workbook-spiral", 87 },
                { "example-p1", 225 },
                { "example-p1-one-lap", 225 },     // #1500: the study example as before #1494, #670's case
                { "example-p1-whole-mm", 225 },
                { "example-p1-projection", 242 },
                { "projection-reaches-the-cut-off", 610 },
                { "caps-example-p1", 226 },      // #788: the pile caps
                { "caps-new-project-embedment", 226 },     // #1635: caps-example-p1 at a new project's 100 mm
                { "caps-embedment-refused", 87 },
                { "caps-checks", 257 },
                { "caps-cut-offs", 254 },
                { "stock-off-the-step", 226 },
                { "stock-off-the-step-size-change", 103 },
                { "stock-off-the-25-step-at-1-mm", 225 },
                { "spiral-sizes-and-ring-zones", 413 },
                { "curtailment-at-the-bottom", 117 },
                { "long-cage", 200 },
                { "zones-that-do-not-cover", 124 },
                { "clear-spacing", 103 },
                { "count-drop-length-not-read", 229 },     // #1500: the length typed but not read, refused, stops nothing
                { "count-drop-one-lap", 229 },
                { "count-drop-typed-length", 229 },
                { "count-drop-typed-length-blank", 409 },     // #1500, #1839: the run read as none, with a Warning
                { "count-drop-typed-length-refused", 409 },
                { "count-drop-zone-end", 228 },     // #1494: the bars that stop end at their zone
                { "bundle-count-drop", 204 },     // #1501: #1494's pile, 13 pairs of T32 to 20,900, laps staggered 1.3 laps
                { "bundle-count-drop-one-lap", 202 },     // #1501: staggered one lap, K-04 on the 2,800 bar
                { "bundle-count-drop-each-bar-alone", 204 },
                { "bundle-count-drop-25-mm", 204 },
                { "bundle-of-three", 255 },
                { "bundle-added-below-the-top", 187 },     // #1624: cut plainly, its lap clear of the first bar's
                { "bundle-added-too-near", 187 },     // #1624: a plain cut would lap within a stagger: on the grid
                { "bundle-of-three-added", 222 },     // #1624: the third's grid laps beside the second: the longest first bar
                { "bundle-of-three-added-25-mm", 222 },
                { "bundle-of-three-longest-first", 222 },     // #1624: two first bars clear, the longer is cut
                { "bundle-of-three-nothing-clears", 239 },     // #1624: no first bar clears both: the place on the grid
                { "bundle-changes", 425 },     // #1501: Z-03, places for D1000 and size for E1000
                { "bundle-first-bar-whole", 190 },     // #1624: a plain cut just a stagger clear, all whole bars
                { "bundle-first-bar-whole-25-mm", 190 },     // a 5,990 first bar cut to 6,000: one mark with the whole bars
                { "bundle-first-bar-whole-then-last", 187 },     // with no whole bar after it, it keeps its own mark
                { "bundle-first-bar-whole-run-over-stock", 191 },   // K-06 on a folded run: first with the whole bars, no full
                { "bundle-beside-a-size-lap", 203 },     // #1709's review: the first bars' lap at a size change counts
                { "bundle-from-the-top-beside-a-size-lap", 202 },
                { "bundle-beside-a-bar-that-comes-back", 218 },     // #1716: the third bars now continue
                { "bundle-beside-a-bar-back-after-a-gap", 216 },     // with a gap between its runs there is no lap
                { "bundle-comes-back-beside-itself", 319 },     // K-14 for the two different bars that return together
                { "bundle-first-bar-all-lap", 240 },     // no first bar shorter than its lap
                { "bundle-grid-first-bar-one-lap-long", 240 },     // nor one just a lap long on the grid
                { "bundle-comes-back-lower", 202 },
                { "bundle-of-three-to-two", 221 },
                { "counts-and-levels", 292 },     // R1b: P-06 for N1 and N2, P-04 for N1; #592: P-07 for N1
                { "lengths-in-a-type", 103 },      // #592: P-07 beside P-05's toe above the cut-off
                { "rising-count", 208 },
                { "size-change", 175 },
                { "size-change-options", 243 },
                { "laps-and-spacing", 440 },
                { "laps-each-bar-alone", 440 },
                { "rings-even", 247 },
                { "rings-from-top", 247 },
                { "head-zones-in-the-top-75", 363 },     // #1561: a first zone that ends above, at and just below 75
                { "rings-bs8666-2020", 247 },     // #1555: rings-from-top under BS 8666:2020, every ring 25 mm longer
                { "bottom-cover", 892 },
                { "bottom-cover-refused", 226 },
                { "model-fields", 225 },
                { "model-fields-high", 225 },
                { "model-fields-low", 225 },
                { "model-fields-refused", 234 },
                { "lap-rise", 339 },      // #1447: K-04 suggests raising the lap where the bar size changes; one run made longer
                { "lap-rise-lines-that-stop", 297 },      // the run's lines stop: no lap ends them, nothing suggested
                { "lap-rise-size", 306 },     // the run made longer changes size at its zone's end
                { "lap-rise-bottom", 234 },       // the run made longer reaches the cage's bottom
                { "lap-rise-adds-steel", 252 },       // the rise saves the upper bars' last bar but adds more to the lower
                { "lap-rise-whole-lap", 289 },        // the lap rises all its length, the owner's limit
                { "lap-rise-past-the-whole-lap", 291 },     // the rise would pass the whole lap: nothing suggested
                { "lap-rise-lower-bars-run-up", 306 },    // the lap already lies in the upper zone: nothing suggested
                { "zone-end-past-the-bottom", 160 },     // #1547: a run past its zone, to the cage bottom, suggests nothing
                { "lap-rise-three-bars", 234 },     // #1595's review: a run of three stock bars, cut as two
                { "lap-rise-two-to-three", 396 },       // a run two stock bars held, then three
                { "lap-rise-two-ends", 306 },       // one run made longer, its lines named by how they end
                { "lap-rise-two-runs", 322 },       // two runs made longer, in mark order
                { "lap-rise-merged-run", 306 },     // one run made longer, its lines named by the zone they end in
                { "lap-rise-cut-off", 531 },        // the lap would start above the cut-off: nothing suggested
                { "lap-rise-bundle-stagger", 202 }, // a bundle's second bars, their stagger raised, take a stock bar more
                { "lap-rise-other-run-whole", 266 },    // a rise that cuts another run's whole stock bar short: not suggested
                { "lap-rise-bundle-evens-out", 202 },     // a bundle lower down that loses its whole bar, nothing wasted: suggested
                { "lap-rise-bundle-fewer-bars", 218 },     // a bundle lower down cut from two bars, not three: suggested
                { "lap-rise-runs-apart", 202 },     // two runs, a bundle's second bars among them, named apart in mark order
                { "round-as-code", 150 },     // #1556: the box ticked, A and B to 5 mm, lengths up to 25
                { "round-as-code-not-ticked", 150 },
                { "size-change-larger-runs-on", 816 },     // #1558: the larger bar runs on, down or up; both kinds of bar
                { "size-change-smaller-runs-on", 816 },
                { "blank-laps-none", 339 },     // #1527, #1800: every lap blank, over the steel and concrete grades
                { "blank-laps-b500b-c25", 339 },
                { "blank-laps-b500c-c40-cube", 340 },
                { "blank-laps-unknown", 341 },
                { "blank-laps-low", 340 },
                { "blank-laps-strong", 339 },
                { "bundle-lap-blank", 256 },     // #1580: a blank lap in a bundle of three
                { "bundle-lap-refit-middle", 241 },     // #1846: refit the middle bar to clear the third
                { "bundle-lap-blank-one-lap", 252 },
                { "bundle-lap-blank-to-pairs", 223 },
                { "bundle-lap-blank-added", 239 },
                { "bundle-lap-blank-one-two-three", 217 },
                { "bundle-lap-blank-second-pass", 217 },
                { "bundle-lap-blank-three-two-three", 232 },
                { "bundle-lap-blank-upper-shorter", 167 },
                { "bundle-lap-typed", 253 },
                { "bundle-lap-typed-enough", 252 },
                { "spiral-laps-both-ways", 232 },     // #1214: the size changes both ways, then the pitch alone
                { "warned-bundle", 102 },     // #1839: a finding warns, the bars are made
                { "warned-bundle-uneven", 102 },
                { "warned-close", 86 },
                { "warned-collide", 145 },
                { "warned-count", 102 },
                { "warned-cover-negative", 102 },
                { "warned-cover-over", 103 },
                { "warned-lap-half", 201 },
                { "warned-lap-short", 102 },
                { "warned-lap-stock", 161 },
                { "warned-no-zones", 22 },     // #1886: an Info
                { "warned-one-level", 121 },     // K-14 measures the final zero spacing
                { "warned-pairs-half", 121 },
                { "warned-pairs-long", 122 },
                { "warned-past-the-end", 102 },
                { "warned-pile", 101 },
                { "warned-cage-in-metres", 39 },
                { "warned-cage-75", 54 },
                { "warned-lap-three", 203 },
                { "warned-lap-none-cuts", 71 },
                { "warned-lap-rise", 340 },
                { "warned-stock-0", 160 },
                { "warned-stock-off-step", 160 },
                { "cages-added", 193 },
                { "cages-added-in-joint", 177 },
                { "cages-added-long", 251 },
                { "cages-gap", 37 },
                { "cages-gap-one", 86 },
                { "cages-just-over", 158 },
                { "cages-limit-refused", 160 },
                { "cages-mostly-lap", 159 },
                { "cages-one-typed", 118 },
                { "cages-over-limit", 102 },
                { "cages-size", 192 },
                { "cages-size-short", 133 },
                { "cages-size-smaller", 174 },
                { "cages-spiral-near", 257 },
                { "cages-spiral-sizes", 168 },
                { "cages-stops-in-joint", 175 },
                { "cages-three", 199 },
                { "cages-two", 159 },
                { "cages-two-bars", 158 },
                { "cages-closing-turns", 159 },
                { "cages-lap-and-closing-turns", 199 },
                { "cages-size-short-piece", 250 },
                { "cages-added-larger", 305 },
                { "cages-short-zone", 247 },
                { "cages-short-zone-low-limit", 207 },
                { "cages-spiral-lap-crosses", 193 },
                { "cages-spiral-lap-crosses-up", 193 },
                { "cages-lap-rise", 192 },
                { "cages-pairs", 201 },
                { "cages-pairs-added", 249 },
                { "cages-pairs-end-at-joint", 176 },
                { "cages-pairs-two-bars", 275 },
                { "cages-threes-two-bars", 358 },
                { "cages-pairs-end-at-two-bar-joint", 241 },
                { "cages-pairs-many-bars", 381 },
                { "cages-long-lap-into-pairs", 238 },
                { "cages-long-lap-from-bottom", 237 },
                { "cages-long-lap-small-raise", 286 },
                { "cages-blank-lap-beside-threes", 444 },
                { "cages-from-bottom-foot-inside", 374 },
                { "cages-from-bottom-pairs-decimal-lap", 321 },
                { "cages-laps-from-one-level", 225 },
                { "cages-under-stock-order", 193 },
                { "cages-pairs-close", 204 },
                { "counted-as-typed", 301 },
                { "cages-from-bottom", 159 },
                { "cages-from-bottom-added", 235 },
                { "cages-from-bottom-mostly-lap", 159 },
                { "cages-from-bottom-pairs", 201 },
                { "cages-from-bottom-pairs-end", 152 },
                { "cages-from-bottom-pairs-two-bars", 275 },
                { "cages-from-bottom-sizes", 231 },
                { "cages-from-bottom-stopped", 231 },
                { "cages-from-bottom-three", 199 },
                { "cages-from-bottom-threes", 307 },
                { "cages-from-bottom-two-bars", 158 },
                { "cages-stopped-past-toe", 38 },
                { "cages-from-bottom-end-beside", 152 },
                { "cages-from-bottom-k04-threes", 435 },
                { "cages-from-bottom-pairs-above", 208 },
                { "cages-from-bottom-pairs-sizes", 202 },
                { "cages-from-bottom-tie", 282 },
                { "cages-from-bottom-lap-at-cut-off", 160 },
                { "cages-from-bottom-no-lap-at-cut-off", 160 },
                { "cages-from-bottom-size-change", 192 },
                { "cages-from-bottom-threes-end-at-joint", 290 },
                { "cages-from-bottom-rise-of-three", 150 },
                { "cages-ring-zone-empty", 118 },
                { "caps-past-fits", 86 },
                { "caps-past-h16", 87 },
                { "caps-past-mm", 87 },
                { "caps-past-no-room", 87 },
                { "caps-past-thin", 87 },
                { "caps-past-two-caps", 88 },
                { "caps-past-two-sizes", 103 },
                { "cages-from-bottom-stop-at-size-change", 185 },
                { "cages-from-bottom-one-end", 193 },
                { "cages-from-bottom-stop-run-on-to-bottom", 201 },
                { "cages-toe-ring-zones", 103 },
                { "cages-toe-spiral-past-cage", 136 },
                { "cages-joint-through-singles", 210 },
                { "cages-joint-through-singles-threes", 243 },
                { "cages-uncut-after-a-joint", 70 },
                { "cages-joint-two-stretches", 207 },
                { "cages-staggered-bar-lengthens-cage", 310 },
                { "cages-joint-pairs-named-single", 211 },
                { "cages-joint-second-bar-whole", 191 },
                { "warned-thin-spiral", 103 },
                { "return-AtZoneTop-500-1", 120 },
                { "return-AtZoneTop-500-2", 160 },
                { "return-AtZoneTop-1000-1", 150 },
                { "return-AtZoneTop-1000-2", 207 },
                { "return-AtZoneTop-1500-1", 150 },
                { "return-AtZoneTop-1500-2", 207 },
                { "return-OneLapAbove-500-1", 120 },
                { "return-OneLapAbove-500-2", 160 },
                { "return-OneLapAbove-1000-1", 120 },
                { "return-OneLapAbove-1000-2", 160 },
                { "return-OneLapAbove-1500-1", 120 },
                { "return-OneLapAbove-1500-2", 160 },
                { "return-OneLapAbove-2000-1", 150 },
                { "return-OneLapAbove-2000-2", 207 },
                { "return-third-bar", 219 },
                { "projection-automatic", 102 },
                { "projection-fixed", 101 },
                { "projection-grades", 102 },
                { "projection-zero", 101 },
                { "projection-head-extra", 103 },
                { "projection-head-mixed", 118 },
                { "projection-head-overlap", 119 },
                { "projection-head-return", 103 },
                { "projection-head-third", 103 },
                { "spacing-10-14", 194 },
                { "spacing-lower-cage", 177 },
                { "spacing-10-21", 194 },
                { "spacing-13-20", 194 },
                { "spacing-aggregate-20", 159 },
                { "spacing-aggregate-25", 160 },
                // #1522: the detailing checks at their limits; one comparison more for each finding they give.
                { "detail-bars-3", 160 },
                { "detail-bars-4", 159 },
                { "detail-below-top", 190 },
                { "detail-cover-74", 160 },
                { "detail-cover-75", 159 },
                { "detail-in-top", 192 },
                { "detail-lap-k03", 160 },
                { "detail-lap-over", 159 },
                { "detail-lap-under", 160 },
                { "detail-lap-unread", 159 },
                { "detail-none", 159 },
                { "detail-pitch-at", 145 },
                { "detail-pitch-little-steel", 145 },
                { "detail-pitch-over", 146 },
                { "detail-pitch-tie-bars", 146 },
                { "detail-steel-over", 159 },
                { "detail-steel-under", 160 },
                { "detail-tie-10", 159 },
                { "detail-tie-12-h32", 159 },
                { "detail-tie-12-h40", 160 },
                { "detail-tie-12-pairs", 152 },
                { "detail-tie-16-pairs", 151 },
                { "detail-tie-8", 160 },
                { "detail-tie-8-below", 208 },
                { "detail-top-3000", 102 },
                { "detail-top-at", 101 },
                { "detail-top-no-levels", 104 },
                { "detail-top-under", 102 },
                { "detail-top-whole", 101 },
                { "detail-top-whole-under", 102 },
                { "detail-top-no-length", 160 },
                { "detail-bars-1-narrow", 145 },
                { "detail-bar-3", 145 },
                { "detail-bars-1-601", 145 },
                { "detail-cover-project", 160 },
                { "detail-cover-refused", 160 },
                { "detail-lap-two-sizes", 209 },
                { "detail-pitch-diameter", 147 },
                { "detail-spiral-to-70", 72 },
                { "detail-tie-12-h36", 160 },
                { "detail-worst-place", 137 },
                { "detail-lap-large-bar", 160 },
                { "detail-lap-tight-pitch", 159 },
                { "detail-lap-thin-cover", 161 },
                { "detail-lap-thin-cover-blank", 160 },
                { "detail-top-zones-longer", 40 },
                { "detail-top-zones-short", 102 },
                { "detail-turns-none", 160 },
            };

            var actual = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (JObject @case in Cases())
            {
                var check = new Check();
                Compare(PileSchedule.Build(ReadInput((JObject)@case["input"])), (JObject)@case["expect"], check);
                actual.Add((string)@case["id"], check.Comparisons);
            }

            Assert.True(Show(pinned) == Show(actual), "Pinned: " + Show(pinned) + "\nActual: " + Show(actual));
        }

        private static string Show(Dictionary<string, int> comparisons)
        {
            return string.Join(", ", comparisons.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + " " + p.Value));
        }

        private static IEnumerable<JObject> Cases()
        {
            return ((JArray)VectorDoc.Value["cases"]).Cast<JObject>();
        }

        private static JObject Load()
        {
            string path = Path.Combine(AppContext.BaseDirectory, "vectors", "pile_schedule.json");
            using (var text = new StreamReader(path))
            using (var reader = new JsonTextReader(text)
            {
                DateParseHandling = DateParseHandling.None,
                FloatParseHandling = FloatParseHandling.Double,
            })
            {
                return JObject.Load(reader);
            }
        }

        // ---- Input ----------------------------------------------------------------------------------------------

        /// <summary>
        /// The project of the vector case <paramref name="id"/>, for a test of what the vectors do not hold, such as the cage.
        /// </summary>
        internal static PileProject CaseInput(string id)
        {
            return ReadInput((JObject)Cases().Single(c => (string)c["id"] == id)["input"]);
        }

        internal static PileProject ReadInput(JObject input)
        {
            var s = (JObject)input["preferences"];
            var preferences = new PilePreferences((double)s["stockLength"], Number(s, "lapLongitudinal"), Number(s, "lapSpiral"),
                                            Number(s, "lapRing"), (double)s["minClearSpacing"],
                                            Option<BarPastSizeChange>(s, "barPastSizeChange"),
                                            Option<AddedBarsStart>(s, "addedBarsStart"),
                                            Option<LapClearSpacing>(s, "lapClearSpacing"),
                                            Option<RingDistribution>(s, "ringDistribution"),
                                            Option<SpiralEndTurns>(s, "spiralEndTurns"),
                                            (bool)s["roundAsCode"],
                                            Option<BarShapeReference>(s, "barShapeReference"),
                                            cover: (double)s["cover"],
                                            projection: Blank(s["projection"]) ? double.NaN : (double)s["projection"],
                                            embedment: Blank(s["embedment"]) ? double.NaN : (double)s["embedment"],
                                            bottomCover: Blank(s["bottomCover"]) ? double.NaN : (double)s["bottomCover"],
                                            cslTubeDiameter: Number(s, "cslTubeDiameter"),
                                            cslAboveCutOff: Number(s, "cslAboveCutOff"),
                                            spacerFewest: Number(s, "spacerFewest"),
                                            spacerSpacing: Number(s, "spacerSpacing"),
                                            overCasting: Number(s, "overCasting"),
                                            positionTolerance: Number(s, "positionTolerance"),
                                            verticalityTolerance: Number(s, "verticalityTolerance"),
                                            concreteGrade: (string)s["concreteGrade"], slump: (string)s["slump"],
                                            concreteMethod: (string)s["concreteMethod"],
                                            concreteTests: (string)s["concreteTests"], steelGrade: (string)s["steelGrade"],
                                            testPileTitle: OptionOr(s, "testPileTitle", TestPileTitle.TestPileType),
                                            settingOutPiles: OptionOr(s, "settingOutPiles", SettingOutPiles.KeyPlanPiles),
                                            coordinateGrid: OptionOr(s, "coordinateGrid", CoordinateGrid.Wgs84UtmZone38N),
                                            barsPastZoneChange: OptionOr(s, "barsPastZoneChange", BarsPastZoneChange.None),
                                            barsPastZoneChangeLength: Number(s, "barsPastZoneChangeLength"),
                                            bundleLapStagger: OptionOr(s, "bundleLapStagger", BundleLapStagger.OnePointThreeLaps),
                                            maxLiftedCageLength: Number(s, "maxLiftedCageLength"),
                                            spiralAtCageJoint: OptionOr(s, "spiralAtCageJoint", SpiralAtCageJoint.Lap),
                                            fullStockBars: OptionOr(s, "fullStockBars", FullStockBars.FromTop),
                                            projectionUnit: OptionOr(s, "projectionUnit", ProjectionUnit.BarDiameters),
                                            maxAggregateSize: Number(s, "maxAggregateSize"));
            var types = Rows(input, "types").Select((t, i) => new PileTypeRow(i, (string)t["mark"], (double)t["diameter"],
                                                                                (double?)t["cover"], (double)t["cageLength"],
                                                                                (double?)t["piles"],
                                                                                bottomCover: (double?)t["bottomCover"],
                                                                                cslTubes: (double?)t["cslTubes"],
                                                                                testPile: (bool?)t["testPile"] == true ? TestPile.Yes : TestPile.No));
            var longitudinal = Rows(input, "longitudinal").Select((z, i) =>
                new LongitudinalZoneRow(i, (string)z["type"], (double)z["from"], (double)z["to"], (double)z["count"], (double)z["bar"],
                                        Blank(z["bundle"]) ? double.NaN : (double)z["bundle"]));
            var spiral = Rows(input, "spiral").Select((z, i) =>
                new SpiralZoneRow(i, (string)z["type"], (double)z["from"], (double)z["to"], (double)z["bar"], (double)z["pitch"]));
            var rings = Rows(input, "ring").Select((z, i) =>
                new RingZoneRow(i, (string)z["type"], (double)z["from"], (double)z["to"], (double)z["bar"], (double)z["spacing"]));
            var piles = Rows(input, "piles").Select((p, i) =>
                new PileRow(i, (string)p["mark"], (string)p["type"], (double?)p["x"], (double?)p["y"], (double?)p["cutOff"],
                            (double?)p["toe"], cap: (string)p["cap"], platform: (double?)p["platform"]));
            var caps = input["caps"] == null ? Enumerable.Empty<PileCapRow>()
                : Rows(input, "caps").Select((c, i) => new PileCapRow(i, (string)c["cap"], (double)c["thickness"]));
            return new PileProject(preferences, types.ToList(), longitudinal.ToList(), spiral.ToList(), rings.ToList(), piles.ToList(),
                                   caps.ToList());
        }

        /// <summary>A Settings number the model may leave out (#1488): NaN, a blank, when absent or null.</summary>
        private static double Number(JObject settings, string name)
        {
            return Blank(settings[name]) ? double.NaN : (double)settings[name];
        }

        /// <summary>An option the model may leave out (#1488): its default when absent.</summary>
        private static T OptionOr<T>(JObject settings, string name, T blank) where T : struct
        {
            return Blank(settings[name]) ? blank : (T)Enum.Parse(typeof(T), (string)settings[name]);
        }

        /// <summary>A value the model leaves blank: absent, or null.</summary>
        private static bool Blank(JToken value)
        {
            return value == null || value.Type == JTokenType.Null;
        }

        private static T Option<T>(JObject settings, string name)
        {
            return (T)Enum.Parse(typeof(T), (string)settings[name]);
        }

        private static IEnumerable<JObject> Rows(JObject input, string table)
        {
            return ((JArray)input[table]).Cast<JObject>();
        }

        // ---- Comparison -----------------------------------------------------------------------------------------

        private static void Compare(PileSchedule actual, JObject expect, Check check)
        {
            check.Number("kgTotal", actual.KgTotal, expect["kgTotal"]);

            var types = (JArray)expect["types"];
            check.Exact("types.count", actual.Types.Count, types.Count);
            for (int t = 0; t < Math.Min(actual.Types.Count, types.Count); t++)
            {
                PileTypeSchedule a = actual.Types[t];
                var e = (JObject)types[t];
                string at = "types[" + (string)e["type"] + "]";
                check.Exact(at + ".type", a.Mark, (string)e["type"]);
                check.Exact(at + ".piles", a.Piles, (int)e["piles"]);
                var computed = (JObject)e["computed"];
                check.Exact(at + ".computed.longitudinal", !a.IsBlocked(BarRole.Longitudinal), (bool)computed["longitudinal"]);
                check.Exact(at + ".computed.spiral", !a.IsBlocked(BarRole.Spiral), (bool)computed["spiral"]);
                check.Exact(at + ".computed.ring", !a.IsBlocked(BarRole.Ring), (bool)computed["ring"]);
                check.Optional(at + ".spiralInsideDiameter", a.SpiralInsideDiameter, e["spiralInsideDiameter"]);
                check.Optional(at + ".cutOff", a.CutOff, e["cutOff"]);
                check.Optional(at + ".toe.least", a.Toe?.Least, e["toe"]["least"]);
                check.Optional(at + ".toe.most", a.Toe?.Most, e["toe"]["most"]);
                check.Optional(at + ".belowCage.least", a.BelowCage?.Least, e["belowCage"]["least"]);
                check.Optional(at + ".belowCage.most", a.BelowCage?.Most, e["belowCage"]["most"]);
                check.Optional(at + ".bottomCover", a.BottomCover, e["bottomCover"]);
                CompareCap(a.Cap, e["cap"], at + ".cap", check);
                check.Number(at + ".kgPerPile", a.KgPerPile, e["kgPerPile"]);
                check.Number(at + ".kgTotal", a.KgTotal, e["kgTotal"]);

                CompareSpirals(a, (JArray)e["spirals"], at + ".spirals", check);

                var bars = (JArray)e["bars"];
                check.Exact(at + ".bars.count", a.Bars.Count, bars.Count);
                for (int b = 0; b < Math.Min(a.Bars.Count, bars.Count); b++)
                    CompareBar(a.Bars[b], (JObject)bars[b], at + ".bars[" + b + "]", check);
            }

            CompareIssues(actual.Issues, (JArray)expect["issues"], check);
        }

        /// <summary>The spiral zones that make a turn, top down, with their extra turns and their pieces' lap (#1841).</summary>
        private static void CompareSpirals(PileTypeSchedule a, JArray e, string at, Check check)
        {
            List<CageZone> zones = a.Zones.Where(z => z.Table == PileTables.Spiral && z.Turns > 0).OrderBy(z => z.From).ToList();
            check.Exact(at + ".count", zones.Count, e.Count);
            for (int i = 0; i < Math.Min(zones.Count, e.Count); i++)
            {
                check.Number(at + "[" + i + "].to", zones[i].To, e[i]["to"]);
                check.Optional(at + "[" + i + "].lap", zones[i].SpiralLap, e[i]["lap"]);
                string path = at + "[" + i + "]";
                CompareEnds(zones[i].TopTurns, zones[i].ToeTurns, e[i], path, check);
                var stretches = zones[i].SpiralStretches;
                JArray parts = (JArray)e[i]["stretches"];
                check.Exact(path + ".stretches.count", stretches.Count, parts.Count);
                for (int k = 0; k < Math.Min(stretches.Count, parts.Count); k++)
                {
                    string part = path + ".stretches[" + k + "]";
                    check.Number(part + ".from", stretches[k].From, parts[k]["from"]);
                    check.Number(part + ".to", stretches[k].To, parts[k]["to"]);
                    CompareEnds(stretches[k].UpperTurns, stretches[k].LowerTurns, parts[k], part, check);
                }
            }
        }

        private static void CompareEnds(SpiralExtraTurns top, SpiralExtraTurns toe, JToken expected, string path, Check check)
        {
            foreach ((string end, SpiralExtraTurns turns) in new[] { ("top", top), ("toe", toe) })
            {
                JToken there = Blank(expected[end]) ? null : expected[end];
                check.Optional(path + "." + end + ".turns", turns?.Turns, there?[0]);
                check.Optional(path + "." + end + ".from", turns?.From, there?[1]);
                check.Optional(path + "." + end + ".to", turns?.To, there?[2]);
            }
        }

        /// <summary>The type's cap (#788): none where the model has none, else its thickness and embedment.</summary>
        private static void CompareCap(PileTypeCap a, JToken e, string at, Check check)
        {
            if (Blank(e) || a == null)
            {
                check.Exact(at, a == null ? "none" : "a cap", Blank(e) ? "none" : "a cap");
                return;
            }
            check.Number(at + ".thickness", a.Thickness, e["thickness"]);
            check.Number(at + ".embedment", a.Embedment, e["embedment"]);
        }

        private static void CompareBar(ScheduleBar a, JObject e, string at, Check check)
        {
            check.Exact(at + ".mark", a.Mark, (string)e["mark"]);
            check.Exact(at + ".role", Name(a.Role), (string)e["role"]);
            check.Exact(at + ".shape", Name(a.Shape), (string)e["shape"]);
            check.Exact(at + ".code", a.ShapeCode, (string)e["code"]);
            check.Number(at + ".bar", a.Bar, e["bar"]);
            check.Exact(at + ".length", a.Length, (int)e["length"]);
            check.Exact(at + ".perPile", a.PerPile, (int)e["perPile"]);
            check.Exact(at + ".piles", a.Piles, (int)e["piles"]);
            check.Exact(at + ".total", a.Total, (long)e["total"]);
            check.Optional(at + ".A", a.A, e["A"]);
            check.Optional(at + ".B", a.B, e["B"]);
            check.Optional(at + ".C", a.C, e["C"]);
            check.Number(at + ".from", a.From, e["from"]);
            check.Number(at + ".to", a.To, e["to"]);
            check.Number(at + ".kgEach", a.KgEach, e["kgEach"]);
            check.Number(at + ".kgTotal", a.KgTotal, e["kgTotal"]);
        }

        /// <summary>The issues as a set: every expected issue matched once, by rule, severity and every data value.</summary>
        private static void CompareIssues(IReadOnlyList<Issue> actual, JArray expected, Check check)
        {
            var left = actual.ToList();
            check.Exact("issues.count", actual.Count, expected.Count);
            foreach (JObject e in expected.Cast<JObject>())
            {
                string rule = (string)e["rule"];
                var severity = (IssueSeverity)Enum.Parse(typeof(IssueSeverity), (string)e["severity"]);
                var data = (JObject)e["data"];
                Issue match = left.FirstOrDefault(i => i.RuleId == rule && i.Severity == severity && SameData(i, data));
                check.Comparisons++;
                if (match == null)
                {
                    check.Failures.Add("issues: no " + rule + " " + severity + " with " + data.ToString(Formatting.None)
                                       + "; found " + string.Join("; ", left.Select(Describe)));
                    continue;
                }
                left.Remove(match);
            }
            check.Failures.AddRange(left.Select(i => "issues: more than the model's, " + Describe(i)));
        }

        private static bool SameData(Issue issue, JObject data)
        {
            if (issue.Data.Count != data.Count) return false;
            foreach (JProperty p in data.Properties())
            {
                string value;
                if (!issue.Data.TryGetValue(p.Name, out value)) return false;
                if (p.Value.Type == JTokenType.Integer || p.Value.Type == JTokenType.Float)
                {
                    double parsed;
                    if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed)) return false;
                    if (!Close(parsed, (double)p.Value)) return false;
                }
                else if (value != (string)p.Value)
                {
                    return false;
                }
            }
            return true;
        }

        private static string Describe(Issue issue)
        {
            return issue.RuleId + " " + issue.Severity + " {"
                   + string.Join(", ", issue.Data.Select(d => d.Key + "=" + d.Value)) + "}";
        }

        private static string Name(BarRole role)
        {
            return role == BarRole.Longitudinal ? "longitudinal" : role == BarRole.Spiral ? "spiral" : "ring";
        }

        private static string Name(BarShape shape)
        {
            return shape == BarShape.Straight ? "straight" : shape == BarShape.Helix ? "helix" : "ring";
        }

        private static bool Close(double actual, double expected)
        {
            return Math.Abs(actual - expected) <= Relative * Math.Max(Math.Abs(expected), 1.0);
        }

        private sealed class Check
        {
            public readonly List<string> Failures = new List<string>();
            public int Comparisons;

            public void Exact<T>(string field, T actual, T expected)
            {
                Comparisons++;
                if (!EqualityComparer<T>.Default.Equals(actual, expected))
                    Failures.Add(field + ": " + actual + " where the model has " + expected);
            }

            public void Number(string field, double actual, JToken expected)
            {
                Comparisons++;
                double e = (double)expected;
                if (!Close(actual, e))
                    Failures.Add(field + ": " + actual.ToString("R", CultureInfo.InvariantCulture) + " where the model has "
                                 + e.ToString("R", CultureInfo.InvariantCulture));
            }

            public void Optional(string field, double? actual, JToken expected)
            {
                if (expected == null || expected.Type == JTokenType.Null)
                {
                    Comparisons++;
                    if (actual.HasValue)
                        Failures.Add(field + ": " + actual.Value.ToString("R", CultureInfo.InvariantCulture) + " where the model has none");
                    return;
                }
                if (!actual.HasValue)
                {
                    Comparisons++;
                    Failures.Add(field + ": none where the model has " + expected);
                    return;
                }
                Number(field, actual.Value, expected);
            }
        }
    }
}
