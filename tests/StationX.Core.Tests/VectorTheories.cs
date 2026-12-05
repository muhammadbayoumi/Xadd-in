using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using StationX.Core.Tests.Harness;
using Xunit;
using Xunit.Abstractions;

namespace StationX.Core.Tests
{
    /// <summary>
    /// The study's vectors (facts-geometry 9): one data-driven theory per file, one row per case, every expected
    /// field compared with its tolerance kind. The same run must pass on net8.0, net48 x64 and net48 x86.
    /// </summary>
    public class VectorTheories
    {
        private readonly ITestOutputHelper _output;

        public VectorTheories(ITestOutputHelper output)
        {
            _output = output;
        }

        public static IEnumerable<object[]> CasesOf(string file)
        {
            return VectorFile.Load(file).CaseIds.Select(id => new object[] { id });
        }

        private static void Pass(string file, string id)
        {
            var vectors = VectorFile.Load(file);
            var ck = new Checker();
            VectorRunner.Run(vectors, vectors.Case(id), ck);
            Assert.True(ck.Failures.Count == 0,
                ck.Failures.Count + " of " + ck.Comparisons + " comparisons failed:\n" + string.Join("\n", ck.Failures));
            Assert.True(ck.Comparisons > 0, file + " " + id + " compared nothing.");
        }

        [Theory]
        [MemberData(nameof(CasesOf), "fresnel.json")]
        public void Fresnel(string id) => Pass("fresnel.json", id);

        [Theory]
        [MemberData(nameof(CasesOf), "horizontal_elements.json")]
        public void HorizontalElements(string id) => Pass("horizontal_elements.json", id);

        [Theory]
        [MemberData(nameof(CasesOf), "alignment.json")]
        public void Alignment(string id) => Pass("alignment.json", id);

        [Theory]
        [MemberData(nameof(CasesOf), "vertical.json")]
        public void Vertical(string id) => Pass("vertical.json", id);

        [Theory]
        [MemberData(nameof(CasesOf), "crossfall.json")]
        public void Crossfall(string id) => Pass("crossfall.json", id);

        [Theory]
        [MemberData(nameof(CasesOf), "section_placement.json")]
        public void SectionPlacement(string id) => Pass("section_placement.json", id);

        [Theory]
        [MemberData(nameof(CasesOf), "level_comparison.json")]
        public void LevelComparison(string id) => Pass("level_comparison.json", id);

        [Theory]
        [MemberData(nameof(CasesOf), "published_clothoids.json")]
        public void PublishedClothoids(string id) => Pass("published_clothoids.json", id);

        [Theory]
        [MemberData(nameof(CasesOf), "sample_bridge1.json")]
        public void SampleBridge1(string id) => Pass("sample_bridge1.json", id);

        [Theory]
        [MemberData(nameof(CasesOf), "sample_bridge2.json")]
        public void SampleBridge2(string id) => Pass("sample_bridge2.json", id);

        /// <summary>
        /// The study's checker (check_vectors.py) made 1,906 comparisons over 105 cases in 10 files. The C# harness must
        /// make exactly as many in each file, so no field is silently skipped and no case silently dropped.
        /// </summary>
        [Fact]
        public void Every_vector_file_is_compared_field_by_field_as_the_study_did()
        {
            var study = new Dictionary<string, int[]>(StringComparer.Ordinal)
            {
                // file: { cases, comparisons }
                { "alignment.json", new[] { 4, 464 } },
                { "crossfall.json", new[] { 2, 254 } },
                { "fresnel.json", new[] { 9, 18 } },
                { "horizontal_elements.json", new[] { 11, 208 } },
                { "level_comparison.json", new[] { 3, 24 } },
                { "published_clothoids.json", new[] { 10, 35 } },
                { "sample_bridge1.json", new[] { 35, 351 } },
                { "sample_bridge2.json", new[] { 13, 167 } },
                { "section_placement.json", new[] { 9, 270 } },
                { "vertical.json", new[] { 9, 115 } },
            };

            var report = new List<string>();
            var failures = new List<string>();
            int total = 0;
            int cases = 0;
            foreach (string name in VectorFile.AllNames)
            {
                var vectors = VectorFile.Load(name);
                Assert.Equal(VectorFile.Schema, (string)vectors.Doc["schema"]);
                var ck = new Checker();
                int fileCases = 0;
                foreach (var c in vectors.Cases)
                {
                    VectorRunner.Run(vectors, c, ck);
                    fileCases++;
                }
                cases += fileCases;
                total += ck.Comparisons;
                failures.AddRange(ck.Failures);
                report.Add(string.Format(CultureInfo.InvariantCulture, "{0,-28} {1,5} comparisons, {2} outside tolerance",
                                         name, ck.Comparisons, ck.Failures.Count));
                int[] want;
                if (study.TryGetValue(name, out want) && (want[0] != fileCases || want[1] != ck.Comparisons))
                    failures.Add(name + ": " + fileCases + " cases and " + ck.Comparisons + " comparisons; the study had "
                                 + want[0] + " and " + want[1]);
            }
            report.Add(string.Format(CultureInfo.InvariantCulture, "TOTAL {0} cases, {1} comparisons, {2} failures",
                                     cases, total, failures.Count));
            foreach (string line in report) _output.WriteLine(line);
            _output.WriteLine("CI-SUMMARY: vectors: " + report[report.Count - 1]);

            Assert.Equal(study.Keys.OrderBy(k => k, StringComparer.Ordinal), VectorFile.AllNames);
            Assert.True(failures.Count == 0,
                string.Join("\n", report) + "\nfirst failures:\n" + string.Join("\n", failures.Take(40)));
            Assert.Equal(study.Values.Sum(v => v[0]), cases);
            Assert.Equal(study.Values.Sum(v => v[1]), total);
        }
    }
}
