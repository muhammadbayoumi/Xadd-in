using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.stationx.core;
using Newtonsoft.Json.Linq;

namespace StationX.Core.Tests.Harness
{
    /// <summary>
    /// Runs one vector case from its inputs only, through the core's public API, and compares every field the study's
    /// own checker compares (check_vectors.py), each with its tolerance kind. A case that expects an error passes only
    /// when the core refuses it, never by extrapolating (facts-geometry 9.2).
    /// </summary>
    internal static class VectorRunner
    {
        /// <summary>The rule each invalid profile of vertical.json must raise.</summary>
        private static readonly Dictionary<string, string> RefusedProfiles = new Dictionary<string, string>
        {
            { "V-ERR-PASSES-PVI", "V-03" },
            { "V-ERR-OVERLAP", "V-04" },
            { "V-ERR-CURVE-AT-END", "V-02" },
        };

        public static void Run(VectorFile file, JObject @case, Checker ck)
        {
            string id = (string)@case["id"];
            try
            {
                switch (file.Name)
                {
                    case "fresnel.json": Fresnel(file, @case, ck); break;
                    case "horizontal_elements.json": HorizontalElements(file, @case, ck); break;
                    case "alignment.json": Alignment(file, @case, ck); break;
                    case "vertical.json": Vertical(file, @case, ck); break;
                    case "published_clothoids.json": Published(file, @case, ck); break;
                    default: throw new InvalidOperationException("No runner for " + file.Name);
                }
            }
            catch (Exception e)
            {
                ck.CouldNotRun(file.Name + " " + id, e);
            }
        }

        private static string At(string id, string format, params object[] args)
        {
            return id + " " + string.Format(CultureInfo.InvariantCulture, format, args);
        }

        private static void Fresnel(VectorFile f, JObject c, Checker ck)
        {
            string id = (string)c["id"];
            var tol = f.TolerancesFor(c);
            double cz, sz;
            ThroughTheCore.Fresnel((double)c["inputs"]["z"], out cz, out sz);
            ck.Compare(id, "C", cz, c["expected"]["C"], tol);
            ck.Compare(id, "S", sz, c["expected"]["S"], tol);
        }

        private static void HorizontalElements(VectorFile f, JObject c, Checker ck)
        {
            string id = (string)c["id"];
            var inp = (JObject)c["inputs"];
            var exp = (JObject)c["expected"];
            var tol = f.TolerancesFor(c);
            double k1 = (double)inp["curvature_start"];
            double k2 = (double)inp["curvature_end"];
            var element = new HorizontalElement(VectorModel.KindOf((string)inp["kind"]), (double)inp["length"], k1, k2,
                                                SourceRef.None);
            var axis = VectorModel.Alignment((double)inp["start_E"], (double)inp["start_N"],
                                             (double)inp["start_heading"], 0.0, new[] { element });
            foreach (JObject p in exp["points"])
            {
                double t = (double)p["t"];
                string where = At(id, "t={0}", t);
                AxisState st = VectorModel.Ok(axis.At(t), where);
                ck.Compare(where, "E", st.Point.E, p["E"], tol);
                ck.Compare(where, "N", st.Point.N, p["N"], tol);
                ck.Compare(where, "heading", st.Heading, p["heading"], tol);
                ck.Compare(where, "curvature", st.Curvature, p["curvature"], tol);
            }
            var sq = (JObject)exp["standard_quantities"];
            if (sq != null)
            {
                double radius = Math.Abs(1.0 / (k1 == 0.0 ? k2 : k1));
                var q = ThroughTheCore.Standard((double)inp["length"], radius);
                ck.Compare(id, "A", q.A, sq["A"], tol);
                ck.Compare(id, "tau", q.Tau, sq["tau"], tol);
                ck.Compare(id, "X", q.X, sq["X"], tol);
                ck.Compare(id, "Y", q.Y, sq["Y"], tol);
                ck.Compare(id, "p", q.P, sq["p"], tol);
                ck.Compare(id, "k", q.K, sq["k"], tol);
                ck.Compare(id, "T_long", q.TLong, sq["T_long"], tol);
                ck.Compare(id, "T_short", q.TShort, sq["T_short"], tol);
            }
        }

        private static JObject AlignmentSpec()
        {
            return (JObject)VectorFile.Load("alignment.json").Case("AL-ELEMENT-ENDS")["inputs"]["alignment"];
        }

        private static void Alignment(VectorFile f, JObject c, Checker ck)
        {
            string id = (string)c["id"];
            var exp = (JObject)c["expected"];
            var tol = f.TolerancesFor(c);
            var axis = VectorModel.Alignment(AlignmentSpec());
            switch (id)
            {
                case "AL-ELEMENT-ENDS":
                {
                    var expected = (JArray)exp["element_starts_and_end"];
                    if (axis.ElementEnds.Count != expected.Count)
                    {
                        ck.Failures.Add(id + ": " + axis.ElementEnds.Count + " element ends, expected " + expected.Count);
                        return;
                    }
                    for (int i = 0; i < expected.Count; i++)
                    {
                        AxisState st = axis.ElementEnds[i];
                        var e = expected[i];
                        ck.Compare(id, "station", st.Station, e["station"], tol);
                        ck.Compare(id, "E", st.Point.E, e["E"], tol);
                        ck.Compare(id, "N", st.Point.N, e["N"], tol);
                        ck.Compare(id, "heading", st.Heading, e["heading"], tol);
                    }
                    break;
                }
                case "AL-FORWARD":
                    foreach (JObject p in exp["points"])
                    {
                        double s = (double)p["station"];
                        double v = (double)p["offset"];
                        string where = At(id, "s={0} v={1}", s, v);
                        PlanPoint point = VectorModel.Ok(axis.PointAt(s, v), where);
                        AxisState st = VectorModel.Ok(axis.At(s), where);
                        ck.Compare(where, "E", point.E, p["E"], tol);
                        ck.Compare(where, "N", point.N, p["N"], tol);
                        ck.Compare(where, "heading", st.Heading, p["heading"], tol);
                        ck.Compare(where, "curvature", st.Curvature, p["curvature"], tol);
                    }
                    break;
                case "AL-INVERSE":
                    foreach (JObject p in exp["points"])
                    {
                        var found = axis.Locate(new PlanPoint((double)p["E"], (double)p["N"]));
                        string where = At(id, "s={0} v={1}", (double)p["station"], (double)p["offset"]);
                        if (!found.IsOk)
                        {
                            ck.Failures.Add(where + ": no foot (" + found.Status + ")");
                            continue;
                        }
                        ck.Compare(where, "station", found.Value.Station, p["station"], tol);
                        ck.Compare(where, "offset", found.Value.Offset, p["offset"], tol);
                    }
                    break;
                case "AL-INVERSE-OUTSIDE":
                    foreach (JObject p in c["inputs"]["points"])
                    {
                        var found = axis.Locate(new PlanPoint((double)p["E"], (double)p["N"]));
                        ck.ExpectRefusal(id + " " + (string)p["where"],
                                         found.Status == EvaluationStatus.OutsideRange,
                                         "it returned " + found.Status);
                    }
                    break;
                default:
                    throw new InvalidOperationException("Unknown case " + id);
            }
        }

        private static void Vertical(VectorFile f, JObject c, Checker ck)
        {
            string id = (string)c["id"];
            var inp = (JObject)c["inputs"];
            var exp = (JObject)c["expected"];
            var tol = f.TolerancesFor(c);
            if (id == "V-ERR-OUTSIDE")
            {
                var profile = VectorModel.Profile((JArray)f.Case((string)inp["pvis"])["inputs"]["pvis"]);
                foreach (double s in inp["stations"].Select(t => (double)t))
                {
                    var at = profile.At(s);
                    ck.ExpectRefusal(At(id, "s={0}", s), at.Status == EvaluationStatus.OutsideRange,
                                     "it returned " + at.Status);
                }
                return;
            }
            if (id.StartsWith("V-ERR-", StringComparison.Ordinal))
            {
                string rule;
                if (!RefusedProfiles.TryGetValue(id, out rule))
                    throw new InvalidOperationException("No expected rule for " + id);
                var built = VectorModel.BuildProfile((JArray)inp["pvis"]);
                bool refused = !built.IsAvailable
                               && built.Issues.Any(i => i.RuleId == rule && i.Severity == IssueSeverity.Error);
                ck.ExpectRefusal(id + " (" + rule + ")", refused,
                                 "it gave " + (built.IsAvailable ? "a profile" : "no profile") + " with issues ["
                                 + string.Join(", ", built.Issues.Select(i => i.RuleId)) + "]");
                return;
            }
            if ((string)c["source"] == "analytic")
            {
                var profile = VectorModel.Profile((JArray)inp["pvis"]);
                foreach (JObject p in exp["points"])
                {
                    double s = (double)p["station"];
                    string where = At(id, "s={0}", s);
                    ProfilePoint at = VectorModel.Ok(profile.At(s), where);
                    ck.Compare(where, "z", at.Elevation, p["z"], tol);
                    if (p["grade"] != null)
                        ck.Compare(where, "grade", at.GradeAhead, p["grade"], tol);
                }
                foreach (JObject circle in exp["circular_curves"] ?? new JArray())
                {
                    double pviStation = (double)circle["pvi_station"];
                    VerticalCurveInfo info = profile.Curves.Single(cv => cv.Pvi.Station == pviStation);
                    string where = At(id, "circle at {0}", pviStation);
                    ck.Compare(where, "T", info.TangentLength ?? double.NaN, circle["T"], tol);
                    ck.Compare(where, "s_a", info.StartStation, circle["s_a"], tol);
                    ck.Compare(where, "z_a", info.StartElevation, circle["z_a"], tol);
                    ck.Compare(where, "s_e", info.EndStation, circle["s_e"], tol);
                    ck.Compare(where, "z_e", info.EndElevation, circle["z_e"], tol);
                    ck.Compare(where, "Lh", info.EndStation - info.StartStation, circle["Lh"], tol);
                    ck.Compare(where, "arc", info.ArcLength ?? double.NaN, circle["arc"], tol);
                }
                return;
            }
            // Published circles (AL22): the horizontal length depends only on R and the two grades, so the PVI is
            // placed anywhere with room for the curve on both grade lines.
            double g1 = (double)inp["g1"];
            double g2 = (double)inp["g2"];
            double sv = (double)inp["start_station"] + 100.0;
            double zv = (double)inp["start_z"] + 100.0 * g1;
            var pvis = new[]
            {
                new Pvi(sv - 1000.0, zv - 1000.0 * g1, VerticalCurve.None, SourceRef.None),
                new Pvi(sv, zv, VerticalCurve.Circular((double)inp["R"]), SourceRef.None),
                new Pvi(sv + 1000.0, zv + 1000.0 * g2, VerticalCurve.None, SourceRef.None),
            };
            var published = VectorModel.Require(VerticalProfile.Build(pvis), "profile");
            VerticalCurveInfo only = published.Curves.Single();
            ck.Compare(id, "Lh", only.EndStation - only.StartStation, exp["Lh"], tol);
        }

        private static void Published(VectorFile f, JObject c, Checker ck)
        {
            string id = (string)c["id"];
            var inp = (JObject)c["inputs"];
            var exp = (JObject)c["expected"];
            var tol = f.TolerancesFor(c);
            if (id == "PUB-JLANDXML-P63")
            {
                var bp = (JArray)inp["line_start_BP_EN"];
                var ka = (JArray)inp["spiral_start_KA_EN"];
                double phi0 = Math.Atan2((double)ka[1] - (double)bp[1], (double)ka[0] - (double)bp[0]);
                var spiral = (JObject)inp["spiral"];
                if ((string)spiral["radiusStart"] != "INF" || (string)spiral["rot"] != "ccw"
                    || (string)spiral["spiType"] != "clothoid" || (string)inp["curve"]["rot"] != "ccw")
                    throw new InvalidOperationException("The case no longer describes a left clothoid out of a straight.");
                double length = (double)spiral["length"];
                double radius = (double)spiral["radiusEnd"];
                var clothoid = new HorizontalElement(ElementKind.Clothoid, length, 0.0, 1.0 / radius, SourceRef.None);
                var axis = VectorModel.Alignment((double)ka[0], (double)ka[1], phi0, 0.0, new[] { clothoid });
                PlanPoint end = VectorModel.Ok(axis.At(length), id).Point;
                var q = ThroughTheCore.Standard(length, radius);
                double piE = (double)ka[0] + q.TLong * Math.Cos(phi0);
                double piN = (double)ka[1] + q.TLong * Math.Sin(phi0);
                PlanPoint centre = VectorModel.Ok(axis.PointAt(length, (double)inp["curve"]["radius"]), id);
                ck.Compare(id + " spiral end", "E", end.E, exp["spiral_end_KE_EN"][0], tol);
                ck.Compare(id + " spiral end", "N", end.N, exp["spiral_end_KE_EN"][1], tol);
                ck.Compare(id + " spiral PI", "E", piE, exp["spiral_PI_EN"][0], tol);
                ck.Compare(id + " spiral PI", "N", piN, exp["spiral_PI_EN"][1], tol);
                ck.Compare(id + " curve centre", "E", centre.E, exp["curve_centre_EN"][0], tol);
                ck.Compare(id + " curve centre", "N", centre.N, exp["curve_centre_EN"][1], tol);
                return;
            }
            if (id.StartsWith("PUB-AL22", StringComparison.Ordinal))
            {
                // The dataset's radius is positive to the right and 0 means infinite: curvature = -1 / R.
                double r1 = (double)inp["csv_radius_start"];
                double r2 = (double)inp["csv_radius_end"];
                double k1 = r1 == 0.0 ? 0.0 : -1.0 / r1;
                double k2 = r2 == 0.0 ? 0.0 : -1.0 / r2;
                double length = (double)inp["length"];
                var element = new HorizontalElement(VectorModel.KindOf((string)inp["type"]), length, k1, k2,
                                                    SourceRef.None);
                var axis = VectorModel.Alignment((double)inp["start_E"], (double)inp["start_N"],
                                                 (double)inp["start_heading"], 0.0, new[] { element });
                AxisState end = VectorModel.Ok(axis.At(length), id);
                ck.Compare(id, "E", end.Point.E, exp["E"], tol);
                ck.Compare(id, "N", end.Point.N, exp["N"], tol);
                ck.Compare(id, "heading", end.Heading, exp["heading"], tol);
                return;
            }
            // WSDOT: US survey feet; the exact US arc definition R = 18000 / (pi D).
            double r = 18000.0 / (Math.PI * (double)inp["D_deg"]);
            var w = ThroughTheCore.Standard((double)inp["Ls"], r);
            ck.Compare(id, "k", w.K, exp["k"], tol);
            ck.Compare(id, "chord", w.Chord, exp["chord"], tol);
            ck.Compare(id, "X", w.X, exp["X"], tol);
            ck.Compare(id, "Y", w.Y, exp["Y"], tol);
            ck.Compare(id, "p", w.P, exp["p"], tol);
        }
    }
}
