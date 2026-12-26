using System;
using System.Linq;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.validation;
using Xunit;
using static Platform.Tests.TableEntitiesTests;

namespace Platform.Tests.Validation
{
    /// <summary>
    /// FindingsDiff (#842, SH-3 s2; design-shell.md 7.5 "Output"): the next run's set compared with the previous one by
    /// key, after the previous set's subjects follow their rows' new keys, so the views keep what the user selected,
    /// typed or focused.
    /// </summary>
    public class FindingsDiffTests
    {
        private static readonly EntityRef RowA = TableEntities.Row("piles", "A");
        private static readonly EntityRef RowB = TableEntities.Row("piles", "B");
        private static readonly EntityRef RowC = TableEntities.Row("piles", "C");
        private static readonly EntityRef CellA = TableEntities.Cell("piles", "A", "Length");

        private static Finding F(string ruleId, params EntityRef[] subjects)
            => new Finding(ruleId, Severity.Warning, "Title " + ruleId, null, "piles", subjects, null, null);

        private static FindingSet Set(params Finding[] findings) => new FindingSet(findings, 0, "fp");

        private static ModelChange Change(params KeyChange[] rekeyed)
            => new ModelChange(ChangeOrigin.Manual, new[] { "piles" }, rekeyed);

        [Fact]
        public void Findings_are_added_removed_or_kept_by_key()
        {
            Finding oldShort = F("S-01", RowA), oldGone = F("S-02", RowB);
            Finding newShort = F("S-01", RowA), newCome = F("S-03", RowC);
            FindingSet previous = Set(oldShort, oldGone), current = Set(newCome, newShort);

            FindingsChanged diff = FindingsDiff.Compare(previous, current, null);

            Assert.Same(previous, diff.Previous);
            Assert.Same(current, diff.Current);
            Assert.Equal(new[] { newCome }, diff.Added);
            Assert.Equal(new[] { oldGone }, diff.Removed);
            KeptFinding kept = Assert.Single(diff.Kept);
            Assert.Same(oldShort, kept.Previous);
            Assert.Same(newShort, kept.Current);
        }

        [Fact]
        public void Each_list_keeps_its_own_sets_order()
        {
            Finding a = F("A", RowA), b = F("B", RowA), c = F("C", RowA), d = F("D", RowA);
            FindingSet previous = Set(d, c, b, a), current = Set(a, b, F("X", RowA), F("Y", RowA));

            FindingsChanged diff = FindingsDiff.Compare(previous, current, new ModelChange[0]);

            Assert.Equal(new[] { "D", "C" }, diff.Removed.Select(f => f.RuleId));
            Assert.Equal(new[] { "X", "Y" }, diff.Added.Select(f => f.RuleId));
            Assert.Equal(new[] { "A", "B" }, diff.Kept.Select(k => k.Current.RuleId));
        }

        [Fact]
        public void A_finding_whose_row_was_rekeyed_is_kept_not_removed_and_added()
        {
            Finding before = F("S-01", RowA, TableEntities.Row("piles", "Z")), after = F("S-01", RowB, TableEntities.Row("piles", "Z"));

            FindingsChanged diff = FindingsDiff.Compare(Set(before), Set(after), new[] { Change(Rekey("piles", "A", "B")) });

            Assert.Empty(diff.Added);
            Assert.Empty(diff.Removed);
            KeptFinding kept = Assert.Single(diff.Kept);
            Assert.Same(before, kept.Previous);
            Assert.Same(after, kept.Current);
        }

        [Fact]
        public void A_finding_on_a_cell_follows_its_rows_new_key()
        {
            Finding before = F("table.not-a-number", CellA);
            Finding after = F("table.not-a-number", TableEntities.Cell("piles", "B", "length"));

            FindingsChanged diff = FindingsDiff.Compare(Set(before), Set(after), new[] { Change(Rekey("piles", "a", "B")) });

            Assert.Same(before, Assert.Single(diff.Kept).Previous);
        }

        [Fact]
        public void Without_the_rekey_the_same_finding_is_removed_and_added()
        {
            FindingsChanged diff = FindingsDiff.Compare(Set(F("S-01", RowA)), Set(F("S-01", RowB)), null);

            Assert.Single(diff.Removed);
            Assert.Single(diff.Added);
            Assert.Empty(diff.Kept);
        }

        [Fact]
        public void A_swap_of_two_keys_in_one_change_applies_at_once()
        {
            Finding onA = F("S-01", RowA), onB = F("S-02", RowB);
            Finding nowOnB = F("S-01", RowB), nowOnA = F("S-02", RowA);

            FindingsChanged diff = FindingsDiff.Compare(Set(onA, onB), Set(nowOnB, nowOnA),
                                                         new[] { Change(Rekey("piles", "A", "B", 5), Rekey("piles", "B", "A", 6)) });

            Assert.Empty(diff.Added);
            Assert.Empty(diff.Removed);
            Assert.Same(onA, diff.Kept.Single(k => k.Current == nowOnB).Previous);
            Assert.Same(onB, diff.Kept.Single(k => k.Current == nowOnA).Previous);
        }

        [Fact]
        public void Changes_apply_in_order_one_after_another()
        {
            Finding before = F("S-01", RowA), after = F("S-01", RowC);

            FindingsChanged diff = FindingsDiff.Compare(Set(before), Set(after),
                                                         new[] { Change(Rekey("piles", "A", "B")), Change(Rekey("piles", "B", "C")) });

            Assert.Same(before, Assert.Single(diff.Kept).Previous);
        }

        [Fact]
        public void A_window_rekey_then_a_hand_rekey_in_one_change_end_at_the_last_key()
        {
            // EditService.ReadAgain puts the window's 2 to 9 and the user's 9 to 7 in one change (#843 MUST-1).
            Finding before = F("S-01", TableEntities.Row("piles", "2")), after = F("S-01", TableEntities.Row("piles", "7"));

            FindingsChanged diff = FindingsDiff.Compare(Set(before), Set(after),
                                                         new[] { Change(Rekey("piles", "2", "9", 5, 1), Rekey("piles", "9", "7", 5, 2)) });

            Assert.Same(before, Assert.Single(diff.Kept).Previous);
        }

        [Fact]
        public void A_rekey_in_another_table_moves_nothing()
        {
            Finding before = F("S-01", RowA);

            FindingsChanged diff = FindingsDiff.Compare(Set(before), Set(F("S-01", RowA)), new[] { Change(Rekey("caps", "A", "B")) });

            Assert.Same(before, Assert.Single(diff.Kept).Previous);
        }

        [Fact]
        public void Two_subjects_that_meet_after_a_rekey_count_once()
        {
            // Row A takes row B's key while B keeps it, so the finding names one row twice; it is the finding on B.
            Finding before = F("S-01", RowA, RowB), after = F("S-01", RowB);

            FindingsChanged diff = FindingsDiff.Compare(Set(before), Set(after), new[] { Change(Rekey("piles", "A", "B")) });

            Assert.Same(before, Assert.Single(diff.Kept).Previous);
        }

        [Fact]
        public void When_two_previous_findings_meet_after_a_rekey_the_first_is_kept_and_the_other_removed()
        {
            Finding onA = F("S-01", RowA), onB = F("S-01", RowB), now = F("S-01", RowB);

            FindingsChanged diff = FindingsDiff.Compare(Set(onA, onB), Set(now), new[] { Change(Rekey("piles", "A", "B")) });

            Assert.Same(onA, Assert.Single(diff.Kept).Previous);
            Assert.Equal(new[] { onB }, diff.Removed);
            Assert.Empty(diff.Added);
        }

        [Fact]
        public void A_kept_finding_may_have_new_words_and_severity()
        {
            Finding before = F("S-01", RowA);
            var after = new Finding("S-01", Severity.Error, "Other words", "more", "other", new[] { RowA }, null, null);

            FindingsChanged diff = FindingsDiff.Compare(Set(before), Set(after), null);

            Assert.Same(after, Assert.Single(diff.Kept).Current);
        }

        [Fact]
        public void A_finding_with_no_subject_is_matched_by_its_rule()
        {
            Finding before = F("project.empty"), after = F("project.empty");

            FindingsChanged diff = FindingsDiff.Compare(Set(before), Set(after), new[] { Change(Rekey("piles", "A", "B")) });

            Assert.Same(before, Assert.Single(diff.Kept).Previous);
        }

        [Fact]
        public void The_first_diff_compares_with_the_empty_set()
        {
            Finding first = F("S-01", RowA);

            FindingsChanged diff = FindingsDiff.Compare(FindingSet.Empty, Set(first), null);

            Assert.Equal(new[] { first }, diff.Added);
            Assert.Empty(diff.Removed);
            Assert.Empty(diff.Kept);
        }

        [Fact]
        public void A_diff_needs_both_sets()
        {
            Assert.Throws<ArgumentNullException>(() => FindingsDiff.Compare(null, FindingSet.Empty, null));
            Assert.Throws<ArgumentNullException>(() => FindingsDiff.Compare(FindingSet.Empty, null, null));
        }

        [Fact]
        public void A_null_change_in_the_list_is_refused()
        {
            Assert.Throws<ArgumentException>(() => FindingsDiff.Compare(FindingSet.Empty, FindingSet.Empty, new ModelChange[] { null }));
        }

        [Fact]
        public void The_lists_are_read_only()
        {
            FindingsChanged diff = FindingsDiff.Compare(Set(F("S-01", RowA)), Set(F("S-02", RowA)), null);

            Assert.IsNotType<System.Collections.Generic.List<Finding>>(diff.Added);
            Assert.IsNotType<System.Collections.Generic.List<Finding>>(diff.Removed);
            Assert.IsNotType<System.Collections.Generic.List<KeptFinding>>(diff.Kept);
        }
    }
}
