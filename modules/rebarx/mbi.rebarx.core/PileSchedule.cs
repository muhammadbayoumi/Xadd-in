using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace mbi.rebarx.core
{
    /// <summary>The bar schedule of every pile type, and the issues found on the way.</summary>
    public sealed class PileSchedule
    {
        internal PileSchedule(PilePreferences preferences, IEnumerable<PileTypeSchedule> types, IEnumerable<SchedulePile> piles, IEnumerable<Issue> issues,
                              KeyPlanPiles? keyPlanPiles, CheckedInputs inputs)
        {
            Preferences = preferences;
            Inputs = inputs;
            KeyPlanPiles = keyPlanPiles;
            Types = new ReadOnlyCollection<PileTypeSchedule>(types.ToList());
            Piles = new ReadOnlyCollection<SchedulePile>(piles.ToList());
            Issues = new ReadOnlyCollection<Issue>(issues.ToList());
            double total = 0;
            foreach (PileTypeSchedule type in Types)
                total += type.KgTotal;
            KgTotal = total;
        }

        /// <summary>
        /// The settings the schedule was made with: as typed, but for a value that could not be used, which is the one V-01 says
        /// was taken in its place (#1839). What prints a setting beside the bars reads it here (<see cref="SheetNotes"/>).
        /// </summary>
        public PilePreferences Preferences { get; }

        /// <summary>The pile types that could be scheduled, in table order, with their bars.</summary>
        public IReadOnlyList<PileTypeSchedule> Types { get; }

        /// <summary>The piles as read, in table order, for the coordinates table, each with the type it belongs to.</summary>
        public IReadOnlyList<SchedulePile> Piles { get; }

        /// <summary>Every issue, Errors, Warnings and Infos.</summary>
        public IReadOnlyList<Issue> Issues { get; }

        /// <summary>The steel in every pile, kg, from the bars computed.</summary>
        public double KgTotal { get; }

        /// <summary>Which piles the key plans show; null when an Error blocks the key plan (<see cref="OutputKind.KeyPlan"/>).</summary>
        public KeyPlanPiles? KeyPlanPiles { get; }

        /// <summary>Settings' values that the tubes, the spacers, the levels and the sheets take (#1132), as V-01 left them.</summary>
        public CheckedInputs Inputs { get; }

        /// <summary>
        /// The piles the drawing sheet's key plan shows beside a type's cage (#736), in the piles table's order, each with
        /// whether it is one of the type's own, drawn filled, or another, drawn open; null when an Error blocks the key plan.
        /// A pile without both its coordinates, given and finite, has no place on a plan, and is left off it.
        /// </summary>
        /// <param name="type">One of <see cref="Types"/>.</param>
        public IReadOnlyList<KeyPlanPile> KeyPlan(PileTypeSchedule type)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            if (KeyPlanPiles == null) return null;
            var plan = new List<KeyPlanPile>();
            foreach (SchedulePile pile in Piles)
            {
                if (!pile.Row.HasCoordinates) continue;
                bool own = pile.TypeMark == type.Mark;
                bool shown = KeyPlanPiles == mbi.rebarx.core.KeyPlanPiles.Project
                             || (KeyPlanPiles == mbi.rebarx.core.KeyPlanPiles.Type && own)
                             || (KeyPlanPiles == mbi.rebarx.core.KeyPlanPiles.ChosenPiles && pile.Row.OnKeyPlan == OnKeyPlan.Yes);
                if (shown) plan.Add(new KeyPlanPile(pile, own));
            }
            return new ReadOnlyCollection<KeyPlanPile>(plan);
        }

        /// <summary>
        /// True when no Error was found and nothing was left out: every bar of every pile type is in the schedule.
        /// </summary>
        public bool IsComplete
        {
            get { return !Issues.Any(LeavesOut); }
        }

        /// <summary>
        /// Whether something typed is not in the schedule for this issue (#1839): an Error; bars or a drawing left out; a row
        /// left out, or a ring with no room; or a value with nothing used in its place.
        /// </summary>
        private static bool LeavesOut(Issue issue)
        {
            if (issue.Severity == IssueSeverity.Error || issue.Blocks.Count > 0) return true;
            switch (issue.RuleId)
            {
                case PileRules.TypeWithoutMark:
                case PileRules.TypeMarkRepeated:
                case PileRules.UnknownType:
                case PileRules.NoRoom: return true;
                case PileRules.ValueImpossible: return !issue.Data.ContainsKey(UsablePreferences.UsedKey);
                default: return false;
            }
        }

        /// <summary>Builds the schedule. Data problems come back as <see cref="Issues"/>, never as exceptions.</summary>
        /// <param name="project">The tables as read.</param>
        public static PileSchedule Build(PileProject project)
        {
            if (project == null) throw new ArgumentNullException(nameof(project));
            return new PileScheduleBuilder(project).Build();
        }
    }

    /// <summary>
    /// #1132's Settings values that V-01 checks, each as a calculator may take it: as typed, or its default when blank, or
    /// null when V-01 refused it, so no calculator works from a refused value.
    /// </summary>
    public sealed class CheckedInputs
    {
        internal CheckedInputs(double? cslTubeDiameter, double? cslAboveCutOff, int? spacerFewest, double? spacerSpacing,
                               double? overCasting, double? positionTolerance, double? verticalityTolerance,
                               TestPileTitle? testPileTitle, SettingOutPiles? settingOutPiles, CoordinateGrid? coordinateGrid,
                               ZoneLengths? zoneLengths, VaryingLevels? varyingLevels)
        {
            CslTubeDiameter = cslTubeDiameter;
            CslAboveCutOff = cslAboveCutOff;
            SpacerFewest = spacerFewest;
            SpacerSpacing = spacerSpacing;
            OverCasting = overCasting;
            PositionTolerance = positionTolerance;
            VerticalityTolerance = verticalityTolerance;
            TestPileTitle = testPileTitle;
            SettingOutPiles = settingOutPiles;
            CoordinateGrid = coordinateGrid;
            ZoneLengths = zoneLengths;
            VaryingLevels = varyingLevels;
        }

        /// <summary>The CSL tubes' outside diameter, mm; null when refused.</summary>
        public double? CslTubeDiameter { get; }

        /// <summary>How far the CSL tubes run above the cut-off, mm; null when refused.</summary>
        public double? CslAboveCutOff { get; }

        /// <summary>The fewest spacers a level takes; null when refused.</summary>
        public int? SpacerFewest { get; }

        /// <summary>The most that two levels of spacers stand apart, mm; null when refused.</summary>
        public double? SpacerSpacing { get; }

        /// <summary>The concrete cast above the cut-off, mm; null when refused.</summary>
        public double? OverCasting { get; }

        /// <summary>The position tolerance, mm; null when refused.</summary>
        public double? PositionTolerance { get; }

        /// <summary>The verticality tolerance, the N of 1:N; null when refused.</summary>
        public double? VerticalityTolerance { get; }

        /// <summary>How a test pile type's sheet is titled; null when refused.</summary>
        public TestPileTitle? TestPileTitle { get; }

        /// <summary>Which piles the setting-out table lists; null when refused.</summary>
        public SettingOutPiles? SettingOutPiles { get; }

        /// <summary>The grid the setting-out table's E and N are on; null when refused.</summary>
        public CoordinateGrid? CoordinateGrid { get; }

        /// <summary>Where a zone's length stands on the drawing; null when refused.</summary>
        public ZoneLengths? ZoneLengths { get; }

        /// <summary>How levels are written where the piles' cut-offs differ (#1739).</summary>
        public VaryingLevels? VaryingLevels { get; }
    }

    /// <summary>One pile on a type's key plan (<see cref="PileSchedule.KeyPlan"/>).</summary>
    public sealed class KeyPlanPile
    {
        internal KeyPlanPile(SchedulePile pile, bool ownType)
        {
            Pile = pile;
            OwnType = ownType;
        }

        /// <summary>The pile, with its coordinates.</summary>
        public SchedulePile Pile { get; }

        /// <summary>True when the pile is one of the plan's type, drawn filled; false for another type's, drawn open.</summary>
        public bool OwnType { get; }
    }

    /// <summary>One pile as read, for the shop drawing, and the pile type it belongs to.</summary>
    public sealed class SchedulePile
    {
        internal SchedulePile(PileRow row, string typeMark)
        {
            Row = row;
            TypeMark = typeMark;
        }

        /// <summary>The pile's row as read, with its coordinates and levels.</summary>
        public PileRow Row { get; }

        /// <summary>
        /// The mark of the pile type in <see cref="PileSchedule.Types"/> the pile names, as the types table writes it; null
        /// when its type does not exist (V-04), shares its mark with another type (V-03), or has a mark too long (V-05). Its
        /// own mark plays no part (P-01, P-02). Each pile of a scheduled type is one of its <see cref="PileTypeSchedule.Piles"/>.
        /// </summary>
        public string TypeMark { get; }
    }
}
