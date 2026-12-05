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
                    case "vertical.json": Vertical(file, @case, ck); break;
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
    }
}
