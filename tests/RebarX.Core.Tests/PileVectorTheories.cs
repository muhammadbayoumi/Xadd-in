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
    /// The model's vectors (tools/rebarx/pile_model.py, schema rebarx-pile-vectors/31): one theory row per case, every
    /// expected field compared, the issues as a set. Lengths and counts must be equal; every other number within a
    /// relative 1e-9, so the same run passes on net8.0, net48 x64 and net48 x86.
    /// </summary>
    public class PileVectorTheories
    {
        private const string Schema = "rebarx-pile-vectors/31";
        private const double Relative = 1e-9;

        private static readonly Lazy<JObject> VectorDoc = new Lazy<JObject>(Load);

        /// <summary>CageZoneTests checks schedules in which a cut has just one mark across the whole type.</summary>
        public static IEnumerable<object[]> CaseIds() => PlacementCases(false);

        /// <summary>CapTiesTests checks the same placement invariants with separate marks for loose steel.</summary>
        public static IEnumerable<object[]> CapCaseIds() => PlacementCases(true);

        private static IEnumerable<object[]> PlacementCases(bool loose) =>
            Cases().Where(c => c["expect"]["types"].Any(t => t["placements"].Any(p => (bool?)p["inCap"] == true)) == loose)
                   .Select(c => new object[] { (string)c["id"] });

        /// <summary>Every vector, including both placement groups, for the model and lap comparisons.</summary>
        public static IEnumerable<object[]> AllCaseIds() => Cases().Select(c => new object[] { (string)c["id"] });

        /// <summary>A case's schedule, for a check of its own over every case.</summary>
        internal static PileSchedule Schedule(string id) => Build(Cases().Single(c => (string)c["id"] == id));

        // A case that never ends fails by its name, and not as the whole job's time running out (#2191).
        private static PileSchedule Build(JObject @case)
        {
            PileSchedule schedule = null;
            LongLapTests.Ends(() => schedule = PileSchedule.Build(ReadInput((JObject)@case["input"])), () => "Case " + (string)@case["id"]);
            return schedule;
        }

        [Fact]
        public void The_vector_file_has_its_schema_and_cases()
        {
            Assert.Equal(Schema, (string)VectorDoc.Value["schema"]);
            Assert.Equal("mm", (string)VectorDoc.Value["units"]);
            Assert.True(Cases().Count() >= 5, "Too few vector cases.");
        }

        [Theory]
        [MemberData(nameof(AllCaseIds))]
        public void The_core_reproduces_the_model(string id)
        {
            JObject @case = Cases().Single(c => (string)c["id"] == id);
            PileSchedule schedule = Build(@case);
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
        [MemberData(nameof(AllCaseIds))]
        public void The_core_gives_the_models_laps(string id)
        {
            JObject @case = Cases().Single(c => (string)c["id"] == id);
            var expected = @case["expect"]["types"].Select(t => (string)t["type"] + ": " + string.Join(", ", t["laps"].Select(l =>
                LapText((double)l["from"], (double)l["to"], (double?)l["bar"] ?? double.NaN, (int)l["lines"]))));

            var actual = Build(@case).Types.Select(t => t.Mark + ": " + string.Join(", ",
                t.Lines.SelectMany(line => line.Laps)
                 .GroupBy(l => (From: Math.Round(l.From, 6), To: Math.Round(l.To, 6), Bar: double.IsNaN(l.Bar) ? 0 : l.Bar))
                 .OrderBy(g => g.Key.From).ThenBy(g => g.Key.To).ThenBy(g => g.Key.Bar)
                 .Select(g => LapText(g.Key.From, g.Key.To, g.First().Bar, g.Count()))));

            Assert.Equal(expected, actual);
        }

        private static string LapText(double from, double to, double bar, int lines)
        {
            // Adding zero turns the core's -0 at cut-off into the 0 the model writes.
            return string.Format(CultureInfo.InvariantCulture, "{0:0.###}-{1:0.###} by {2} x{3}", from + 0.0, to + 0.0,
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
            // #1459 moved each bar's two depths to its placement: one comparison more for each type, and five for each placement.
            // #1936 adds one count per wound zone and eight comparisons per stretch (bounds and two turn ranges).
            var pinned = new Dictionary<string, int>(StringComparer.Ordinal)
            {
                { "project-name-overflow", 4 },
                { "raise-lap-after-a-lap-that-runs-up", 289 },
                { "raise-lap-as-suggested", 331 },
                { "raise-lap-automatic-projection", 297 },
                { "raise-lap-bars-added-below", 329 },
                { "raise-lap-bars-added-one-lap-above", 343 },
                { "raise-lap-beside-bars-that-stop", 334 },
                { "raise-lap-beside-three", 209 },
                { "raise-lap-beside-three-past-its-zone", 231 },
                { "raise-lap-blank-and-0", 306 },
                { "raise-lap-both-laps", 303 },
                { "raise-lap-count-between-bars", 261 },
                { "raise-lap-filled-size", 308 },
                { "raise-lap-from-the-bottom", 260 },
                { "raise-lap-last-zone", 307 },
                { "raise-lap-lower-bars-run-up", 261 },
                { "raise-lap-negative", 307 },
                { "raise-lap-no-size-change", 240 },
                { "raise-lap-part-of-the-way", 384 },
                { "raise-lap-past-the-whole-lap", 261 },
                { "raise-lap-past-the-whole-lap-beside-three", 210 },
                { "raise-lap-past-the-whole-lap-clear-of-three", 209 },
                { "raise-lap-room-from-the-lap-above", 328 },
                { "raise-lap-runs-through", 247 },
                { "raise-lap-smaller-bars-run-down", 260 },
                { "raise-lap-smaller-bars-whole-lap", 260 },
                { "raise-lap-suggestion-above-added-bars", 323 },
                { "raise-lap-suggestion-past-the-start", 349 },
                { "raise-lap-to-the-cut-off", 297 },
                { "raise-lap-two-changes", 283 },
                { "raise-lap-under-a-lap-of-bars-that-return", 364 },
                { "raise-lap-under-a-lap-of-bars-that-stopped", 342 },
                { "raise-lap-under-a-lap-with-no-room", 319 },
                { "raise-lap-under-another-lap", 318 },
                { "raise-lap-under-another-raised-lap", 318 },
                { "raise-lap-whole-lap", 260 },
                { "workbook-spiral", 103 },
                { "example-p1", 262 },
                { "example-p1-one-lap", 263 },     // #1500: the study example as before #1494, #670's case
                { "example-p1-whole-mm", 262 },
                { "example-p1-projection", 271 },
                { "projection-reaches-the-cut-off", 694 },
                { "caps-example-p1", 263 },      // #788: the pile caps
                { "caps-new-project-embedment", 263 },     // #1635: caps-example-p1 at a new project's 100 mm
                { "caps-embedment-refused", 103 },
                { "caps-checks", 305 },
                { "caps-cut-offs", 302 },
                { "stock-off-the-step", 263 },
                { "stock-off-the-step-size-change", 124 },
                { "stock-off-the-25-step-at-1-mm", 262 },
                { "spiral-sizes-and-ring-zones", 468 },
                { "curtailment-at-the-bottom", 144 },
                { "long-cage", 218 },
                { "zones-that-do-not-cover", 147 },
                { "clear-spacing", 124 },
                { "count-drop-length-not-read", 238 },     // #1500: the length typed but not read, refused, stops nothing
                { "count-drop-one-lap", 253 },
                { "count-drop-typed-length", 253 },
                { "count-drop-typed-length-blank", 431 },     // #1500, #1839: the run read as none, with a Warning
                { "count-drop-typed-length-refused", 431 },
                { "count-drop-zone-end", 237 },     // #1494: the bars that stop end at their zone
                { "bundle-count-drop", 236 },     // #1501: #1494's pile, 13 pairs of T32 to 20,900, laps staggered 1.3 laps
                { "bundle-count-drop-one-lap", 234 },     // #1501: staggered one lap, K-04 on the 2,800 bar
                { "bundle-count-drop-each-bar-alone", 236 },
                { "bundle-count-drop-25-mm", 236 },
                { "bundle-of-three", 288 },
                { "bundle-added-below-the-top", 215 },     // #1624: cut plainly, its lap clear of the first bar's
                { "bundle-added-too-near", 229 },     // #1624: a plain cut would lap within a stagger: on the grid
                { "bundle-of-three-added", 260 },     // #1624: the third's grid laps beside the second: the longest first bar
                { "bundle-of-three-added-25-mm", 260 },
                { "bundle-of-three-longest-first", 260 },     // #1624: two first bars clear, the longer is cut
                { "bundle-of-three-nothing-clears", 282 },     // #1624: no first bar clears both: the place on the grid
                { "bundle-changes", 471 },     // #1501: Z-03, places for D1000 and size for E1000
                { "bundle-first-bar-whole", 218 },     // #1624: a plain cut just a stagger clear, all whole bars
                { "bundle-first-bar-whole-25-mm", 218 },     // a 5,990 first bar cut to 6,000: one mark with the whole bars
                { "bundle-first-bar-whole-then-last", 215 },     // with no whole bar after it, it keeps its own mark
                { "bundle-first-bar-whole-run-over-stock", 219 },   // K-06 on a folded run: first with the whole bars, no full
                { "bundle-beside-a-size-lap", 250 },     // #1709's review: the first bars' lap at a size change counts
                { "bundle-from-the-top-beside-a-size-lap", 249 },
                { "bundle-beside-a-bar-that-comes-back", 256 },     // #1716: the third bars now continue
                { "bundle-beside-a-bar-back-after-a-gap", 254 },     // with a gap between its runs there is no lap
                { "bundle-joint-typed", 405 },
                { "bundle-joint-blank", 403 },
                { "bundle-joint-return", 312 },
                { "bundle-joint-bottom", 377 },
                { "bundle-joint-short", 395 },
                { "bundle-joint-sum", 236 },
                { "bundle-joint-tie", 325 },
                { "bundle-comes-back-beside-itself", 338 },     // K-14 for the two different bars that return together
                { "bundle-first-bar-all-lap", 282 },     // no first bar shorter than its lap
                { "bundle-grid-first-bar-one-lap-long", 255 },     // nor one just a lap long on the grid
                { "bundle-comes-back-lower", 235 },
                { "bundle-of-three-to-two", 258 },
                { "cages-threes-pairs-singles", 373 },     // #2475: the second bars return inside their own run-on
                { "counts-and-levels", 350 },     // R1b: P-06 for N1 and N2, P-04 for N1; #592: P-07 for N1
                { "lengths-in-a-type", 125 },      // #592: P-07 beside P-05's toe above the cut-off
                { "rising-count", 232 },
                { "size-change", 202 },
                { "size-change-options", 282 },
                { "laps-and-spacing", 531 },
                { "laps-each-bar-alone", 531 },
                { "rings-even", 306 },
                { "rings-from-top", 304 },
                { "head-zones-in-the-top-75", 416 },     // #1561: a first zone that ends above, at and just below 75
                { "rings-bs8666-2020", 304 },     // #1555: rings-from-top under BS 8666:2020, every ring 25 mm longer
                { "bottom-cover", 1040 },
                { "bottom-cover-refused", 263 },
                { "bottom-cover-refused-not-taken", 261 },     // #1468: the same without its V-01 and Z-06
                { "bottom-cover-greatest", 521 },
                { "model-fields", 262 },
                { "model-fields-high", 262 },
                { "model-fields-low", 262 },
                { "model-fields-refused", 271 },
                { "lap-rise", 355 },      // #1447: K-04 suggests raising the lap where the bar size changes; one run made longer
                { "lap-rise-lines-that-stop", 331 },      // the run's lines stop: no lap ends them, nothing suggested
                { "lap-rise-size", 326 },     // the run made longer changes size at its zone's end
                { "lap-rise-bottom", 248 },       // the run made longer reaches the cage's bottom
                { "lap-rise-adds-steel", 285 },       // the rise saves the upper bars' last bar but adds more to the lower
                { "lap-rise-whole-lap", 318 },        // the lap rises all its length, the owner's limit
                { "lap-rise-past-the-whole-lap", 320 },     // the rise would pass the whole lap: nothing suggested
                { "lap-rise-lower-bars-run-up", 326 },    // the lap already lies in the upper zone: nothing suggested
                { "zone-end-past-the-bottom", 183 },     // #1547: a run past its zone, to the cage bottom, suggests nothing
                { "lap-rise-three-bars", 262 },     // #1595's review: a run of three stock bars, cut as two
                { "lap-rise-two-to-three", 413 },       // a run two stock bars held, then three
                { "lap-rise-two-ends", 327 },       // one run made longer, its lines named by how they end
                { "lap-rise-two-runs", 361 },       // two runs made longer, in mark order
                { "lap-rise-merged-run", 327 },     // one run made longer, its lines named by the zone they end in
                { "lap-rise-cut-off", 452 },        // the lap would start above the cut-off: nothing suggested
                { "lap-rise-bundle-stagger", 255 }, // a bundle's second bars, their stagger raised, take a stock bar more
                { "lap-rise-other-run-whole", 256 },
                { "lap-rise-other-run-whole-warned", 257 },    // a rise that cuts another run's whole stock bar short: not suggested
                { "lap-rise-bundle-evens-out", 240 },     // a bundle lower down that loses its whole bar, nothing wasted: suggested
                { "lap-rise-bundle-fewer-bars", 262 },     // a bundle lower down cut from two bars, not three: suggested
                { "lap-rise-runs-apart", 255 },     // two runs, a bundle's second bars among them, named apart in mark order
                { "round-as-code", 183 },     // #1556: the box ticked, A and B to 5 mm, lengths up to 25
                { "round-as-code-not-ticked", 181 },
                { "round-near-bar", 161 },
                { "round-formula", 161 },
                { "round-two-cages", 162 },
                { "round-two-zones", 221 },
                { "round-toe", 162 },
                { "size-change-larger-runs-on", 996 },     // #1558: the larger bar runs on, down or up; both kinds of bar
                { "size-change-smaller-runs-on", 996 },
                { "blank-laps-none", 378 },     // #1527, #1800: every lap blank, over the steel and concrete grades
                { "blank-laps-b500b-c25", 378 },
                { "blank-laps-b500c-c40-cube", 379 },
                { "blank-laps-unknown", 380 },
                { "blank-laps-low", 379 },
                { "blank-laps-strong", 378 },
                { "bundle-lap-blank", 289 },     // #1580: a blank lap in a bundle of three
                { "cages-bundle-stretch-apart", 266 },
                { "cages-bundle-stretch-blank", 266 },
                { "cages-bundle-stretch-bottom", 267 },
                { "cages-bundle-stretch-touch", 237 },
                { "cages-bundle-stretch-lifts", 353 },
                { "cages-bundle-stretch-long", 267 },
                { "bundle-lap-refit-middle", 283 },     // #1846: refit the middle bar to clear the third
                { "bundle-lap-blank-one-lap", 285 },
                { "bundle-lap-blank-to-pairs", 260 },
                { "bundle-lap-blank-added", 283 },
                { "bundle-lap-blank-one-two-three", 269 },
                { "bundle-lap-blank-second-pass", 269 },
                { "bundle-lap-blank-three-two-three", 275 },
                { "bundle-lap-blank-upper-shorter", 195 },
                { "bundle-lap-typed", 286 },
                { "bundle-lap-typed-enough", 285 },
                { "spiral-laps-both-ways", 278 },     // #1214: the size changes both ways, then the pitch alone
                { "warned-bundle", 123 },     // #1839: a finding warns, the bars are made
                { "warned-bundle-uneven", 123 },
                { "warned-close", 102 },
                { "warned-collide", 162 },
                { "warned-count", 123 },
                { "warned-cover-negative", 123 },
                { "warned-cover-over", 124 },
                { "warned-lap-half", 219 },
                { "warned-lap-short", 123 },
                { "warned-lap-stock", 183 },
                { "warned-no-zones", 23 },     // #1886: an Info
                { "warned-one-level", 147 },     // K-14 measures the final zero spacing
                { "warned-pairs-half", 147 },
                { "cages-smaller-clearance", 148 },
                { "cages-smaller-combined-too-long", 144 },
                { "cages-smaller-count-returns", 125 },
                { "cages-smaller-extra-bars", 124 },
                { "cages-smaller-fill-twice", 103 },
                { "cages-smaller-count-only", 187 },
                { "cages-smaller-gap", 83 },
                { "cages-smaller-gap-spiral", 22 },
                { "cages-smaller-larger-middle", 143 },
                { "cages-smaller-least-steel", 102 },
                { "cages-smaller-one-mm-under", 102 },
                { "cages-smaller-pairs", 103 },
                { "cages-smaller-short", 102 },
                { "cages-smaller-smaller-runs-on", 143 },
                { "cages-smaller-toe", 123 },
                { "cages-smaller-two-lifts", 160 },
                { "cages-smaller-unequal-neighbours", 123 },
                { "cages-smaller-whole-lap", 143 },
                { "cages-stock-main-300", 1284 },
                { "cages-stock-main-299", 262 },
                { "cages-stock-main-240", 262 },
                { "cages-stock-threes-240", 286 },
                { "cages-stock-main-250", 183 },
                { "cages-stock-spiral-300", 219 },
                { "cages-stock-spiral-240", 219 },
                { "cages-stock-blank-80", 89 },
                { "warned-pairs-long", 148 },
                { "warned-past-the-end", 123 },
                { "warned-pile", 122 },
                { "warned-cage-in-metres", 45 },
                { "warned-cage-75", 65 },
                { "warned-lap-three", 240 },
                { "warned-replaced-singles", 202 },
                { "warned-replaced-threes", 230 },
                { "warned-replaced-other-bar", 218 },
                { "warned-replaced-sizes", 409 },
                { "warned-replaced-sizes-threes", 242 },
                { "warned-replaced-sizes-all", 402 },
                { "warned-replaced-zone-below", 148 },
                { "warned-replaced-zone-above", 172 },
                { "warned-replaced-zone-end", 172 },
                { "warned-replaced-zone-start", 171 },
                { "warned-replaced-blank", 173 },
                { "warned-typed-beside-threes", 202 },
                { "warned-typed-beside-threes-cut", 237 },
                { "warned-typed-beside-threes-size-change", 241 },
                { "warned-typed-beside-threes-stagger", 323 },
                { "warned-lap-none-cuts", 82 },
                { "warned-lap-rise", 356 },
                { "warned-stock-0", 182 },
                { "warned-stock-off-step", 182 },
                { "cages-added", 211 },
                { "cages-added-in-joint", 204 },
                { "cages-added-long", 256 },
                { "cages-gap", 43 },
                { "cages-gap-one", 102 },
                { "cages-just-over", 180 },
                { "cages-limit-refused", 182 },
                { "cages-mostly-lap", 181 },
                { "cages-one-typed", 144 },
                { "cages-over-limit", 123 },
                { "cages-size", 224 },
                { "cages-size-short", 164 },
                { "cages-size-smaller", 201 },
                { "cages-spiral-near", 299 },
                { "cages-spiral-sizes", 204 },
                { "cages-stops-in-joint", 202 },
                { "cages-three", 217 },
                { "cages-two", 181 },
                { "cages-two-bars", 180 },
                { "cages-closing-turns", 181 },
                { "cages-lap-and-closing-turns", 217 },
                { "cages-size-short-piece", 283 },
                { "cages-added-larger", 327 },
                { "cages-short-zone", 281 },
                { "cages-short-zone-low-limit", 245 },
                { "cages-spiral-lap-crosses", 234 },
                { "cages-spiral-lap-crosses-up", 234 },
                { "cages-returning-bar", 247 },
                { "cages-bottom-projection", 206 },
                { "cages-bottom-projection-foot", 286 },
                { "cages-stopping-pairs", 357 },
                { "cages-stopping-1150", 248 },
                { "cages-stopping-500", 248 },
                { "cages-lap-rise", 224 },
                { "cages-pairs", 219 },
                { "cages-pairs-added", 254 },
                { "cages-pairs-end-at-joint", 189 },
                { "cages-pairs-two-bars", 262 },
                { "cages-threes-two-bars", 328 },
                { "cages-pairs-end-at-two-bar-joint", 246 },
                { "cages-pairs-many-bars", 328 },
                { "cages-long-lap-into-pairs", 238 },
                { "cages-long-lap-from-bottom", 237 },
                { "cages-long-lap-small-raise", 296 },
                { "cages-blank-lap-beside-threes", 415 },
                { "cages-from-bottom-foot-inside", 379 },
                { "cages-from-bottom-pairs-decimal-lap", 285 },
                { "cages-laps-from-one-level", 254 },
                { "cages-under-stock-order", 226 },
                { "cages-pairs-close", 222 },
                { "counted-as-typed", 367 },
                { "cages-from-bottom", 181 },
                { "cages-from-bottom-added", 249 },
                { "cages-from-bottom-mostly-lap", 181 },
                { "cages-from-bottom-pairs", 219 },
                { "cages-from-bottom-pairs-end", 174 },
                { "cages-from-bottom-pairs-two-bars", 262 },
                { "cages-from-bottom-sizes", 259 },
                { "cages-from-bottom-stopped", 245 },
                { "cages-from-bottom-three", 217 },
                { "cages-from-bottom-threes", 304 },
                { "cages-from-bottom-two-bars", 180 },
                { "cages-stopped-past-toe", 44 },
                { "cages-from-bottom-end-beside", 188 },
                { "cages-from-bottom-k04-threes", 531 },
                { "cages-from-bottom-pairs-above", 232 },
                { "cages-from-bottom-pairs-sizes", 239 },
                { "cages-from-bottom-tie", 312 },
                { "cages-from-bottom-lap-at-cut-off", 182 },
                { "cages-from-bottom-no-lap-at-cut-off", 182 },
                { "cages-from-bottom-size-change", 224 },
                { "cages-from-bottom-threes-end-at-joint", 296 },
                { "cages-from-bottom-rise-of-three", 186 },
                { "cages-ring-zone-empty", 130 },
                { "caps-past-fits", 102 },
                { "caps-past-h16", 103 },
                { "caps-past-mm", 103 },
                { "caps-past-no-room", 103 },
                { "caps-past-thin", 103 },
                { "caps-past-tied-caps", 103 },
                { "caps-past-two-caps", 104 },
                { "caps-past-two-sizes", 125 },
                { "cages-from-bottom-stop-at-size-change", 232 },
                { "cages-from-bottom-one-end", 225 },
                { "cages-from-bottom-stop-run-on-to-bottom", 239 },
                { "cages-toe-ring-zones", 124 },
                { "cages-toe-spiral-past-cage", 162 },
                { "cages-joint-through-singles", 219 },
                { "cages-joint-through-singles-threes", 248 },
                { "cages-uncut-after-a-joint", 81 },
                { "cages-joint-two-stretches", 230 },
                { "cages-staggered-bar-lengthens-cage", 350 },
                { "cages-joint-pairs-named-single", 220 },
                { "cages-joint-second-bar-whole", 196 },
                { "lap-above-cut-off", 284 },
                { "rise-collides-long-pile", 404 },
                { "rise-collides-three-in-a-place", 288 },
                { "warned-thin-spiral", 124 },
                { "return-AtZoneTop-500-1", 146 },
                { "return-AtZoneTop-500-2", 182 },
                { "return-AtZoneTop-1000-1", 186 },
                { "return-AtZoneTop-1000-2", 230 },
                { "return-AtZoneTop-1500-1", 186 },
                { "return-AtZoneTop-1500-2", 230 },
                { "return-OneLapAbove-500-1", 146 },
                { "return-OneLapAbove-500-2", 182 },
                { "return-OneLapAbove-1000-1", 146 },
                { "return-OneLapAbove-1000-2", 182 },
                { "return-OneLapAbove-1500-1", 146 },
                { "return-OneLapAbove-1500-2", 182 },
                { "return-OneLapAbove-2000-1", 187 },
                { "return-OneLapAbove-2000-2", 231 },
                { "return-mixed-lines", 172 },
                { "return-third-bar", 247 },
                { "cages-pairs-not-laid", 330 },
                { "cages-staggered-singles", 265 },
                { "projection-automatic", 123 },
                { "projection-fixed", 122 },
                { "projection-grades", 123 },
                { "projection-zero", 122 },
                { "projection-head-extra", 125 },
                { "projection-head-mixed", 144 },
                { "projection-head-overlap", 146 },
                { "projection-head-return", 124 },
                { "projection-head-third", 125 },
                { "spacing-10-14", 213 },
                { "spacing-tie-c", 463 },
                { "spacing-tie-d", 451 },
                { "spacing-tie-rising", 456 },
                { "spacing-fewer-tightest", 291 },
                { "spacing-lower-cage", 191 },
                { "spacing-10-21", 213 },
                { "spacing-13-20", 213 },
                { "spacing-aggregate-20", 181 },
                { "spacing-aggregate-25", 182 },
                // #1522: the detailing checks at their limits; one comparison more for each finding they give.
                { "detail-bars-3", 182 },
                { "detail-bars-4", 181 },
                { "detail-below-top", 222 },
                { "detail-cover-74", 182 },
                { "detail-cover-75", 181 },
                { "detail-in-top", 224 },
                { "detail-lap-k03", 182 },
                { "detail-lap-over", 181 },
                { "detail-lap-under", 182 },
                { "detail-lap-unread", 181 },
                { "detail-none", 181 },
                { "detail-pitch-at", 177 },
                { "detail-pitch-little-steel", 177 },
                { "detail-pitch-over", 178 },
                { "detail-pitch-tie-bars", 177 },
                { "detail-steel-over", 181 },
                { "detail-steel-under", 182 },
                { "detail-tie-10", 181 },
                { "detail-tie-12-h32", 181 },
                { "detail-tie-12-h40", 182 },
                { "detail-tie-12-pairs", 188 },
                { "detail-tie-16-pairs", 187 },
                { "detail-tie-8", 182 },
                { "detail-tie-8-below", 240 },
                { "detail-top-3000", 124 },
                { "detail-top-at", 123 },
                { "detail-top-no-levels", 126 },
                { "detail-top-under", 124 },
                { "detail-top-whole", 123 },
                { "detail-top-whole-under", 124 },
                { "detail-top-no-length", 182 },
                { "detail-bars-1-narrow", 176 },
                { "detail-bar-3", 176 },
                { "detail-bars-1-601", 176 },
                { "detail-cover-project", 182 },
                { "detail-cover-refused", 182 },
                { "detail-lap-two-sizes", 241 },
                { "detail-pitch-diameter", 179 },
                { "detail-spiral-to-70", 88 },
                { "detail-tie-12-h36", 182 },
                { "detail-worst-place", 164 },
                { "detail-lap-large-bar", 182 },
                { "detail-lap-tight-pitch", 181 },
                { "detail-lap-thin-cover", 183 },
                { "detail-lap-thin-cover-blank", 182 },
                { "detail-top-zones-longer", 46 },
                { "detail-top-zones-short", 123 },
                { "detail-turns-none", 182 },
                { "at-head-bottom", 123 },
                { "at-head-even", 124 },
                { "at-head-top", 123 },
                { "at-head-short-zone", 169 },
                { "at-head-short-cage", 104 },
                { "toe-empty-140", 45 },
                { "toe-empty-60", 45 },
                { "toe-empty-150", 66 },
                { "toe-empty-overlap", 46 },
                { "at-head-cap", 201 },
                { "at-head-cap-ring", 199 },
                { "size-lap-past-line-start", 225 },
                { "size-lap-past-line-start-returns", 267 },
                { "size-lap-past-line-stop-returns", 253 },
                { "size-lap-past-line-stop", 225 },
                { "size-lap-past-line-start-head", 228 },
                { "size-lap-past-line-just-in", 224 },
                { "size-lap-tie-above", 212 },
                { "size-lap-tie-below", 214 },
                { "ring-zone-short-EvenWithBothEnds", 196 },
                { "ring-zone-short-FromTop", 189 },
                { "ring-zone-short-FromTopWithBottomRing", 196 },
                { "stock-ring-empty", 286 },
                { "stock-ring-overlap", 264 },
                { "at-head-tie", 162 },
                { "cap-ties-off", 122 },
                { "cap-ties-blank", 198 },
                { "cap-ties-short", 198 },
                { "cap-ties-ends", 198 },
                { "cap-ties-past", 199 },
                { "cap-ties-open", 199 },
                { "cap-ties-room", 124 },
                { "cap-ties-zone", 89 },
                { "cap-ties-900", 199 },
                { "cap-ties-950", 200 },
                { "cap-ties-shifted-ring", 223 },
                { "cap-ties-second-zone", 201 },
                { "cage-end-ring-even", 182 },
                { "cage-end-ring-from-top", 181 },
                { "cage-end-ring-half", 181 },
                { "cage-end-ring-no-depth", 183 },
                { "cage-end-ring-no-room", 181 },
                { "cage-end-ring-on-toe", 184 },
                { "cage-end-ring-on-toe-whole", 183 },
                { "cage-end-ring-past", 189 },
                { "cage-end-ring-shared", 182 },
                { "cage-end-ring-top", 182 },
                { "cage-end-ring-under-half", 182 },
                { "cage-end-ring-whole", 181 },
                { "cage-end-ring-zones", 189 },
                { "cage-end-ring-zones-more", 188 },
                { "short-size-lap-bottom", 227 },
                { "short-size-lap-just-enough", 261 },
                { "short-size-lap-just-short", 262 },
                { "short-size-lap-three", 277 },
            };

            var actual = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (JObject @case in Cases())
            {
                var check = new Check();
                Compare(Build(@case), (JObject)@case["expect"], check);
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
                                            spiralIntoCap: (bool?)s["spiralIntoCap"] == true,
                                            spiralIntoCapLength: Number(s, "spiralIntoCapLength"),
                                            maxAggregateSize: Number(s, "maxAggregateSize"),
                                            transverseBelowHead: (bool?)s["transverseBelowHead"] ?? true,
                                            zoneLengths: OptionOr(s, "zoneLengths", ZoneLengths.BesideTheLine),
                                            varyingLevels: OptionOr(s, "varyingLevels", VaryingLevels.HighestToLowest));
            var types = Rows(input, "types").Select((t, i) => new PileTypeRow(i, (string)t["mark"], (double)t["diameter"],
                                                                                (double?)t["cover"], (double)t["cageLength"],
                                                                                (double?)t["piles"],
                                                                                bottomCover: (double?)t["bottomCover"],
                                                                                cslTubes: (double?)t["cslTubes"],
                                                                                testPile: (bool?)t["testPile"] == true ? TestPile.Yes : TestPile.No));
            var longitudinal = Rows(input, "longitudinal").Select((z, i) =>
                new LongitudinalZoneRow(i, (string)z["type"], (double)z["from"], (double)z["to"], (double)z["count"], (double)z["bar"],
                                        Blank(z["bundle"]) ? double.NaN : (double)z["bundle"], (double?)z["raise"]));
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
                                   caps.ToList(), projectNameFits: (bool?)input["projectNameFits"] ?? true);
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

                if (e["capRings"] is JArray levels)
                {
                    var rings = a.Rings.Where(r => r.Placement.InCap).ToList();
                    check.Exact(at + ".capRings.count", rings.Count, levels.Count);
                    for (int i = 0; i < Math.Min(rings.Count, levels.Count); i++)
                        check.Number(at + ".capRings[" + i + "]", rings[i].At, levels[i]);
                }

                var bars = (JArray)e["bars"];
                check.Exact(at + ".bars.count", a.Bars.Count, bars.Count);
                for (int b = 0; b < Math.Min(a.Bars.Count, bars.Count); b++)
                    CompareBar(a.Bars[b], (JObject)bars[b], at + ".bars[" + b + "]", check);

                var placements = (JArray)e["placements"];
                check.Exact(at + ".placements.count", a.Placements.Count, placements.Count);
                for (int p = 0; p < Math.Min(a.Placements.Count, placements.Count); p++)
                    ComparePlacement(a.Placements[p], placements[p], at + ".placements[" + p + "]", check);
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
            check.Number(at + ".kgEach", a.KgEach, e["kgEach"]);
            check.Number(at + ".kgTotal", a.KgTotal, e["kgTotal"]);
        }

        /// <summary>Where the bars of a mark stand (#1459): the run they are cut for, or the row of the zone that made them.</summary>
        private static void ComparePlacement(BarPlacement a, JToken e, string at, Check check)
        {
            check.Exact(at + ".mark", a.Mark, (string)e["mark"]);
            check.Exact(at + ".role", Name(a.Role), (string)e["role"]);
            check.Exact(at + ".perPile", a.PerPile, (int)e["perPile"]);
            check.Number(at + ".from", a.From, e["from"]);
            check.Number(at + ".to", a.To, e["to"]);
            if (e["inCap"] != null || a.InCap)
                check.Exact(at + ".inCap", a.InCap, (bool?)e["inCap"] == true);
            check.Exact(at + ".run", a.Run, (int?)e["run"]);
            check.Exact(at + ".row", a.Row, (int?)e["row"]);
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
