using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform;
using mbi.platform.validation;
using Xunit;
using static Platform.Tests.Validation.FindingTests;

namespace Platform.Tests.Validation
{
    /// <summary>
    /// FindingSet (design 3.6.8; design-shell.md 7.6): one immutable set that every view reads and none copies, with
    /// the counts from the model, never from the module (3.4.2).
    /// </summary>
    public class FindingSetTests
    {
        private static readonly Finding ShortP01 = Make("S-01", Severity.Error, "piles", new[] { P01 }, blocks: new[] { "cages/P-01" });
        private static readonly Finding SpacingP01 = Make("S-02", Severity.Warning, "piles", new[] { P01, Zone });
        private static readonly Finding LevelP02 = Make("L-01", Severity.Info, "levels", new[] { P02 });
        private static readonly Finding NoSection = Make("table.missing-header", Severity.Error, null, new EntityRef[0]);

        private static FindingSet All() => new FindingSet(new[] { ShortP01, SpacingP01, LevelP02, NoSection }, 9, "fp-1");

        [Fact]
        public void A_set_keeps_its_findings_in_order_its_passed_count_and_its_fingerprint()
        {
            FindingSet set = All();

            Assert.Equal(new[] { ShortP01, SpacingP01, LevelP02, NoSection }, set.Findings);
            Assert.Equal(9, set.PassedCount);
            Assert.Equal("fp-1", set.InputFingerprint);
        }

        [Fact]
        public void A_set_copies_its_findings()
        {
            var findings = new List<Finding> { ShortP01 };

            var set = new FindingSet(findings, 0, "fp");
            findings.Add(LevelP02);

            Assert.Single(set.Findings);
            Assert.IsNotType<List<Finding>>(set.Findings);
        }

        [Fact]
        public void Counts_come_from_the_findings_by_severity()
        {
            FindingSet set = All();

            Assert.Equal(2, set.Count(Severity.Error));
            Assert.Equal(1, set.Count(Severity.Warning));
            Assert.Equal(1, set.Count(Severity.Info));
        }

        [Fact]
        public void A_severity_outside_the_three_has_no_count()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => All().Count((Severity)7));
        }

        [Fact]
        public void For_section_gives_that_sections_findings_in_order()
        {
            FindingSet set = All();

            Assert.Equal(new[] { ShortP01, SpacingP01 }, set.ForSection("piles"));
            Assert.Equal(new[] { LevelP02 }, set.ForSection("levels"));
            Assert.Empty(set.ForSection("PILES"));
            Assert.Empty(set.ForSection("supports"));
        }

        [Fact]
        public void For_section_null_gives_the_findings_shown_in_no_section()
        {
            Assert.Equal(new[] { NoSection }, All().ForSection(null));
        }

        [Fact]
        public void About_gives_the_findings_that_name_the_subject_in_order()
        {
            FindingSet set = All();

            Assert.Equal(new[] { ShortP01, SpacingP01 }, set.About(P01));
            Assert.Equal(new[] { SpacingP01 }, set.About(Zone));
            Assert.Equal(new[] { LevelP02 }, set.About(P02));
        }

        [Fact]
        public void About_compares_subjects_as_entity_references_do()
        {
            FindingSet set = All();

            Assert.Equal(new[] { ShortP01, SpacingP01 }, set.About(new EntityRef("row", "PILES/p-01")));
            Assert.Empty(set.About(new EntityRef("ROW", "piles/P-01")));
            Assert.Empty(set.About(new EntityRef("row", "piles/P-03")));
            Assert.Empty(set.About(default(EntityRef)));
        }

        [Fact]
        public void A_result_is_blocked_only_by_an_error_that_names_it()
        {
            FindingSet set = All();

            Assert.True(set.IsBlocked("cages/P-01"));
            Assert.False(set.IsBlocked("cages/P-02"));
            Assert.False(set.IsBlocked("CAGES/P-01"));
            Assert.False(set.IsBlocked(null));
        }

        [Fact]
        public void Find_gives_the_finding_with_a_key_or_null()
        {
            FindingSet set = All();

            Assert.Same(SpacingP01, set.Find(SpacingP01.Key));
            Assert.Same(SpacingP01, set.Find(Make("S-02", Severity.Error, "x", new[] { Zone, P01 }).Key));
            Assert.Null(set.Find(Make("S-09").Key));
            Assert.Null(set.Find(null));
        }

        [Fact]
        public void Two_findings_with_one_key_are_refused()
        {
            Finding again = Make("S-01", Severity.Warning, "other", new[] { new EntityRef("row", "PILES/P-01") });

            var error = Assert.Throws<ArgumentException>(() => new FindingSet(new[] { ShortP01, again }, 0, "fp"));
            Assert.Contains("S-01", error.Message);
        }

        [Fact]
        public void A_null_finding_or_list_and_a_negative_passed_count_are_refused()
        {
            Assert.Throws<ArgumentNullException>(() => new FindingSet(null, 0, "fp"));
            Assert.Throws<ArgumentException>(() => new FindingSet(new Finding[] { null }, 0, "fp"));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FindingSet(new Finding[0], -1, "fp"));
        }

        [Fact]
        public void The_empty_set_has_nothing_and_describes_no_input()
        {
            FindingSet empty = FindingSet.Empty;

            Assert.Empty(empty.Findings);
            Assert.Equal(0, empty.PassedCount);
            Assert.Null(empty.InputFingerprint);
            Assert.Equal(0, new[] { Severity.Error, Severity.Warning, Severity.Info }.Sum(empty.Count));
            Assert.Empty(empty.About(P01));
            Assert.False(empty.IsBlocked("cages/P-01"));
        }

        [Fact]
        public void What_a_set_gives_cannot_be_changed_through_a_cast()
        {
            FindingSet set = All();

            Assert.False(set.ForSection("piles") is List<Finding>);
            Assert.False(set.About(P01) is List<Finding>);
            Assert.Throws<NotSupportedException>(() => ((IList<Finding>)set.Findings).Add(LevelP02));
        }
    }
}
