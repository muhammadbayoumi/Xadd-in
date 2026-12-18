using System;
using System.Collections.Generic;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.validation;
using Xunit;

namespace Platform.Tests.Validation
{
    /// <summary>Finding (design 3.6.8; design-shell.md 7.6): one finding, with its subjects, fixes and blocked results.</summary>
    public class FindingTests
    {
        internal static readonly EntityRef P01 = new EntityRef("row", "piles/P-01");
        internal static readonly EntityRef P02 = new EntityRef("row", "piles/P-02");
        internal static readonly EntityRef Zone = new EntityRef("zone", "Z-1");

        internal static Finding Make(string ruleId = "S-01", Severity severity = Severity.Warning, string sectionId = "piles",
                                     EntityRef[] subjects = null, FixCommand[] fixes = null, string[] blocks = null)
            => new Finding(ruleId, severity, "Title", "Detail", sectionId, subjects ?? new[] { P01 }, fixes, blocks);

        [Fact]
        public void Severity_keeps_the_values_of_the_hosts_and_rebarxs_twins()
        {
            // ValidationSeverity (mbiXaddin/Core/Validation/Validation.cs) and IssueSeverity
            // (modules/rebarx/mbi.rebarx.core/Issues.cs): Info 0, Warning 1, Error 2 (#138 -7836306178, call 1).
            Assert.Equal(0, (int)Severity.Info);
            Assert.Equal(1, (int)Severity.Warning);
            Assert.Equal(2, (int)Severity.Error);
            Assert.Equal(3, Enum.GetValues(typeof(Severity)).Length);
        }

        [Fact]
        public void A_finding_keeps_what_it_was_given()
        {
            FixCommand go = FixCommand.Navigate("Go to P-01", false, P01);
            FixCommand set = FixCommand.Edit("Set it", true, s => new EditBatch("Set it"));

            var finding = new Finding("S-01", Severity.Error, "Pile too short", "P-01 is 2 m.", "piles",
                                      new[] { P01, Zone }, new[] { go, set }, new[] { "cages/P-01" });

            Assert.Equal("S-01", finding.RuleId);
            Assert.Equal(Severity.Error, finding.Severity);
            Assert.Equal("Pile too short", finding.Title);
            Assert.Equal("P-01 is 2 m.", finding.Detail);
            Assert.Equal("piles", finding.SectionId);
            Assert.Equal(new[] { P01, Zone }, finding.Subjects);
            Assert.Equal(new[] { go, set }, finding.Fixes);
            Assert.Equal(new[] { "cages/P-01" }, finding.Blocks);
        }

        [Fact]
        public void A_finding_copies_its_lists()
        {
            var subjects = new List<EntityRef> { P01 };
            var fixes = new List<FixCommand> { FixCommand.Navigate("Go", true, P01) };
            var blocks = new List<string> { "cages/P-01" };

            var finding = new Finding("S-01", Severity.Error, "T", null, null, subjects, fixes, blocks);
            subjects.Add(P02);
            fixes.Clear();
            blocks.Add("cages/P-02");

            Assert.Equal(new[] { P01 }, finding.Subjects);
            Assert.Single(finding.Fixes);
            Assert.Equal(new[] { "cages/P-01" }, finding.Blocks);
            Assert.IsNotType<List<EntityRef>>(finding.Subjects);
        }

        [Fact]
        public void Null_lists_read_as_empty_and_detail_and_section_may_be_missing()
        {
            var finding = new Finding("table.missing-header", Severity.Error, "A column is missing", null, null, null, null, null);

            Assert.Empty(finding.Subjects);
            Assert.Empty(finding.Fixes);
            Assert.Empty(finding.Blocks);
            Assert.Null(finding.Detail);
            Assert.Null(finding.SectionId);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData(" ")]
        public void A_finding_needs_a_rule_id(string ruleId)
        {
            Assert.Throws<ArgumentException>(() => new Finding(ruleId, Severity.Info, "T", null, null, null, null, null));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData(" ")]
        public void A_finding_needs_a_title(string title)
        {
            Assert.Throws<ArgumentException>(() => new Finding("S-01", Severity.Info, title, null, null, null, null, null));
        }

        [Fact]
        public void A_severity_outside_the_three_is_refused()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Make(severity: (Severity)3));
        }

        [Fact]
        public void An_empty_subject_is_refused()
        {
            Assert.Throws<ArgumentException>(() => Make(subjects: new[] { P01, default(EntityRef) }));
        }

        [Fact]
        public void A_subject_named_twice_is_refused_even_in_another_case()
        {
            Assert.Throws<ArgumentException>(() => Make(subjects: new[] { P01, new EntityRef("row", "PILES/p-01") }));
        }

        [Fact]
        public void A_null_fix_is_refused()
        {
            Assert.Throws<ArgumentException>(() => Make(fixes: new FixCommand[] { null }));
        }

        [Fact]
        public void Two_primary_fixes_are_refused()
        {
            Assert.Throws<ArgumentException>(() => Make(fixes: new[]
            {
                FixCommand.Navigate("Go", true, P01),
                FixCommand.Action("Renumber", true, "renumber", null),
            }));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData(" ")]
        public void An_empty_block_is_refused(string block)
        {
            Assert.Throws<ArgumentException>(() => Make(severity: Severity.Error, blocks: new[] { block }));
        }

        [Theory]
        [InlineData(Severity.Warning)]
        [InlineData(Severity.Info)]
        public void Only_an_error_blocks_a_result(Severity severity)
        {
            // R4: an Error blocks only the results it feeds; a Warning or an Info is computed through.
            Assert.Throws<ArgumentException>(() => Make(severity: severity, blocks: new[] { "cages/P-01" }));
        }

        [Fact]
        public void The_key_is_the_rule_id_and_the_subjects_in_any_order_and_case()
        {
            Finding one = Make(subjects: new[] { P01, Zone });
            Finding other = new Finding("S-01", Severity.Error, "Other words", "Other detail", "other section",
                                        new[] { new EntityRef("zone", "z-1"), new EntityRef("row", "PILES/P-01") }, null, null);

            Assert.Equal(one.Key, other.Key);
        }

        [Fact]
        public void The_key_ignores_the_order_of_two_subjects_of_one_kind()
        {
            Assert.Equal(Make(subjects: new[] { P01, P02 }).Key, Make(subjects: new[] { P02, P01 }).Key);
        }

        [Fact]
        public void The_key_compares_the_rule_id_as_exact_text()
        {
            Assert.NotEqual(Make(ruleId: "S-01").Key, Make(ruleId: "s-01").Key);
        }

        [Fact]
        public void Subjects_keep_the_modules_order_even_when_unsorted()
        {
            Finding finding = Make(subjects: new[] { Zone, P02, P01 });

            Assert.Equal(new[] { Zone, P02, P01 }, finding.Subjects);
        }

        [Fact]
        public void Every_list_of_a_finding_is_read_only()
        {
            Finding finding = Make(severity: Severity.Error, fixes: new[] { FixCommand.Navigate("Go", true, P01) }, blocks: new[] { "cages/P-01" });

            Assert.Throws<NotSupportedException>(() => ((IList<EntityRef>)finding.Subjects).Add(P02));
            Assert.Throws<NotSupportedException>(() => ((IList<FixCommand>)finding.Fixes).Clear());
            Assert.Throws<NotSupportedException>(() => ((IList<string>)finding.Blocks).Add("cages/P-02"));
        }

        [Fact]
        public void Keys_meet_exactly_when_the_subjects_are_equal_entity_references_even_outside_the_bmp()
        {
            // Deseret small and capital LONG I: OrdinalIgnoreCase on net48 keeps them apart, string.ToUpperInvariant
            // folds them (#821 gate, code quality and architecture SHOULD-1). The key follows EntityRef.
            var small = new EntityRef("row", "P-\U00010428");
            var capital = new EntityRef("row", "P-\U00010400");
            Assert.False(small.Equals(capital));

            Assert.NotEqual(Make(subjects: new[] { small }).Key, Make(subjects: new[] { capital }).Key);
            Assert.Equal(2, new FindingSet(new[] { Make(subjects: new[] { small }), Make(subjects: new[] { capital }) }, 0, null).Findings.Count);
        }

        [Fact]
        public void The_key_changes_with_the_rule_id_or_a_subject()
        {
            string key = Make().Key;

            Assert.NotEqual(key, Make(ruleId: "S-02").Key);
            Assert.NotEqual(key, Make(subjects: new[] { P02 }).Key);
            Assert.NotEqual(key, Make(subjects: new[] { P01, P02 }).Key);
            Assert.NotEqual(key, Make(subjects: new[] { new EntityRef("cell", "piles/P-01") }).Key);
            Assert.NotEqual(key, Make(subjects: new EntityRef[0]).Key);
        }

        [Fact]
        public void The_key_compares_a_subjects_kind_as_exact_text()
        {
            Assert.NotEqual(Make(subjects: new[] { new EntityRef("row", "a") }).Key,
                            Make(subjects: new[] { new EntityRef("ROW", "a") }).Key);
        }

        [Theory]
        [InlineData("S|1", "k", "S", "1|k")]
        [InlineData("S", "a|b", "S", "a")]
        [InlineData("S:1", "k", "S", "1:k")]
        public void Separators_inside_a_rule_id_or_a_key_never_make_two_keys_equal(string ruleA, string keyA, string ruleB, string keyB)
        {
            Finding a = Make(ruleId: ruleA, subjects: new[] { new EntityRef("row", keyA) });
            Finding b = Make(ruleId: ruleB, subjects: new[] { new EntityRef("row", keyB) });

            Assert.NotEqual(a.Key, b.Key);
        }

        [Fact]
        public void A_rule_id_never_reads_as_a_shorter_rule_id_and_a_subject()
        {
            Finding none = Make(ruleId: "S|:row:A", subjects: new EntityRef[0]);
            Finding one = Make(ruleId: "S", subjects: new[] { new EntityRef("row", "A") });

            Assert.NotEqual(none.Key, one.Key);
        }

        [Fact]
        public void Two_subjects_never_read_as_one_whose_key_holds_the_other()
        {
            Finding two = Make(subjects: new[] { new EntityRef("row", "A"), new EntityRef("row", "B") });
            Finding one = Make(subjects: new[] { new EntityRef("row", "A|3:row1:B") });

            Assert.NotEqual(two.Key, one.Key);
        }

        [Fact]
        public void The_key_does_not_depend_on_the_culture()
        {
            string key = Make(ruleId: "i-01", subjects: new[] { new EntityRef("row", "PILES/I-1") }).Key;

            string turkish = Editing.Under.Culture("tr-TR", () => Make(ruleId: "i-01", subjects: new[] { new EntityRef("row", "piles/i-1") }).Key);

            Assert.Equal(key, turkish);
        }
    }
}
