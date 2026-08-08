using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using mbiXaddin.Core.UI;
using Xunit;

namespace UI.Tests
{
    /// <summary>
    /// Guards the label vocabulary the four state-carrying buttons share a ribbon group with.
    ///
    /// The rule is NOT "no two buttons may use the same word". StateIcons are scoped per control in
    /// icons_map.json, so two controls can carry the same key without competing for an entry, and
    /// "Offline" genuinely means the same thing on the Data button and the Licence button — repeating it
    /// is consistency, not collision.
    ///
    /// The rule is: the same phrase must not mean two DIFFERENT things on two buttons the user can see
    /// at once. "Up to Date" broke it — on btnCheckUpdates it meant the add-in binary was server-verified
    /// as current, and on splitbtnData it meant the rows were unchanged and not yet due a re-check. The
    /// codebase already states the rule where it is honoured (IconLabels reads "Latest Icon Set" with a
    /// comment saying the Update button owns "Up to Date"); a comment cannot enforce it, so the shared
    /// phrases live in an allow-list here and anything new has to be justified into it.
    /// </summary>
    public class LabelVocabularyTests
    {
        private static IEnumerable<(string Class, string Field, string Value)> LabelsOf(System.Type t)
            => t.GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(f => f.IsLiteral && f.FieldType == typeof(string))
                .Select(f => (t.Name, f.Name, (string)f.GetRawConstantValue()));

        private static readonly System.Type[] LabelClasses =
        {
            typeof(DataLabels), typeof(UpdateLabels), typeof(IconLabels), typeof(LicenseLabels),
        };

        /// <summary>
        /// Phrases deliberately shared across buttons, because they mean the SAME thing on each. Every
        /// entry is a decision; adding one is how you record that you made it.
        /// </summary>
        private static readonly HashSet<string> SharedOnPurpose =
            new HashSet<string>(System.StringComparer.OrdinalIgnoreCase)
            {
                // Same fact, same word, whichever lane observed it.
                "Offline",
            };

        [Fact]
        public void No_unreviewed_phrase_is_shared_between_buttons()
        {
            var clashes = LabelClasses.SelectMany(LabelsOf)
                .GroupBy(x => x.Value, System.StringComparer.OrdinalIgnoreCase)
                .Where(g => g.Select(x => x.Class).Distinct().Count() > 1)
                .Where(g => !SharedOnPurpose.Contains(g.Key))
                .Select(g => $"\"{g.Key}\" is used by " + string.Join(" and ", g.Select(x => $"{x.Class}.{x.Field}")))
                .ToList();

            Assert.True(clashes.Count == 0,
                "Two buttons the user can see at once claim the same phrase. If it means the SAME thing " +
                "on both, add it to SharedOnPurpose with a reason; if it means different things, rename " +
                "one — that is the defect this guard exists for:\n  " + string.Join("\n  ", clashes));
        }

        [Fact]
        public void No_label_is_blank()
        {
            // A blank label is a button with no caption and no icon key — it would fail silently in both
            // places at once.
            foreach (var (cls, field, value) in LabelClasses.SelectMany(LabelsOf))
                Assert.False(string.IsNullOrWhiteSpace(value), $"{cls}.{field} is blank.");
        }

        [Fact]
        public void The_update_button_still_owns_Up_to_Date()
        {
            // Pins the resolution, not just the absence of a clash: if someone later renames the Update
            // one instead, this says which button the phrase belongs to. IconLabels already defers to it
            // by reading "Latest Icon Set"; the Data button now defers too.
            Assert.Equal("Up to Date", UpdateLabels.UpToDate);
            Assert.NotEqual("Up to Date", DataLabels.NotDue);
            Assert.NotEqual("Up to Date", IconLabels.UpToDate);
        }
    }
}
