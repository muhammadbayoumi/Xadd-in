using System;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json.Linq;

namespace StationX.Core.Tests.Harness
{
    /// <summary>
    /// Which tolerance each expected field takes (facts-geometry 9.3). The map is the study's own, from
    /// check_vectors.py, so the C# harness compares exactly what the study compared; an unknown field is a length.
    /// </summary>
    internal static class ToleranceKinds
    {
        private static readonly Dictionary<string, string> KindOf = Create();

        public static string Of(string field)
        {
            string kind;
            return KindOf.TryGetValue(field, out kind) ? kind : "length";
        }

        private static Dictionary<string, string> Create()
        {
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string f in new[]
                     {
                         "E", "N", "Z", "X", "Y", "station", "offset", "p", "k", "T_long", "T_short", "A", "Lh", "T",
                         "arc", "s_a", "z_a", "s_e", "z_e", "z", "rise", "crown", "d", "E_B", "N_B", "z_road",
                         "z_structure", "z_pier_top", "z_foundation_top", "h_current", "h_designer",
                         "diff_current_minus_designer", "diff_designer_minus_current", "rise_to_bridge_axis",
                         "z_ref", "chord",
                     })
            {
                map[f] = "length";
            }
            foreach (string f in new[] { "heading", "psi", "tau", "psi_bridge" }) map[f] = "angle";
            foreach (string f in new[] { "grade", "qL", "qR" }) map[f] = "grade";
            map["curvature"] = "curvature";
            map["theta_deg"] = "angle_deg";
            map["C"] = "coefficient";
            map["S"] = "coefficient";
            return map;
        }
    }

    /// <summary>A file's tolerances, with a case's own replacing them.</summary>
    internal sealed class Tolerances
    {
        private readonly JObject _merged;

        public Tolerances(JObject fileTolerances, JObject caseTolerance)
        {
            _merged = (JObject)fileTolerances.DeepClone();
            if (caseTolerance != null)
            {
                foreach (JProperty p in caseTolerance.Properties())
                    _merged[p.Name] = p.Value.DeepClone();
            }
        }

        /// <summary>
        /// Whether <paramref name="actual"/> is within the tolerance of <paramref name="expected"/>. A case's tolerance
        /// may name a field ("Lh") or a kind ("length"); a field's own wins.
        /// </summary>
        public bool Accepts(string field, double actual, double expected, out string rule)
        {
            string kind = ToleranceKinds.Of(field);
            var t = (JObject)(_merged[field] ?? _merged[kind] ?? _merged["length"]);
            double error = Math.Abs(actual - expected);
            if (t["abs"] != null)
            {
                double abs = (double)t["abs"];
                rule = kind + " abs " + abs.ToString("R", CultureInfo.InvariantCulture);
                return error <= abs;
            }
            double rel = (double)t["rel"];
            double floor = (double)t["floor"];
            rule = kind + " rel " + rel.ToString("R", CultureInfo.InvariantCulture) + " floor "
                   + floor.ToString("R", CultureInfo.InvariantCulture);
            return error <= rel * Math.Max(Math.Abs(expected), floor);
        }
    }

    /// <summary>Counts every comparison and keeps every one outside its tolerance.</summary>
    internal sealed class Checker
    {
        public int Comparisons { get; private set; }

        public List<string> Failures { get; } = new List<string>();

        public void Compare(string where, string field, double actual, JToken expected, Tolerances tolerances)
        {
            Compare(where, field, actual, (double)expected, tolerances);
        }

        public void Compare(string where, string field, double actual, double expected, Tolerances tolerances)
        {
            Comparisons++;
            string rule;
            if (!tolerances.Accepts(field, actual, expected, out rule))
            {
                Failures.Add(string.Format(CultureInfo.InvariantCulture,
                    "{0} {1}: actual {2:R} expected {3:R} (difference {4:R}; {5})",
                    where, field, actual, expected, actual - expected, rule));
            }
        }

        /// <summary>One comparison for an input StationX must refuse: it passes only when the core refused it.</summary>
        public void ExpectRefusal(string where, bool refused, string whatHappened)
        {
            Comparisons++;
            if (!refused)
                Failures.Add(where + ": expected the core to refuse, but " + whatHappened);
        }

        /// <summary>A case that could not run at all is one failure.</summary>
        public void CouldNotRun(string where, Exception e)
        {
            Failures.Add(where + ": " + e.GetType().Name + ": " + e.Message);
        }
    }
}
