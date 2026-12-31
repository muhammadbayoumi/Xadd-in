using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.rebarx.core;
using static mbi.rebarx.core.PileRules;

namespace mbi.rebarx.ui.results
{
    /// <summary>Project choices for reporting issues, kept apart from the inputs to calculation.</summary>
    internal sealed class WarningChoices
    {
        // Checked against the sheet font in the project layer, outside the calculation rules.
        internal const string MissingLetters = "V-08";

        // These rules can report an omission or a value replaced by a default.
        internal static IReadOnlyList<string> AlwaysOn { get; } = Array.AsReadOnly(new[]
        {
            ValueImpossible, TypeWithoutMark, TypeMarkRepeated, UnknownType, NoZones, EmptyRingZone, EmptySpiralZone,
            NoRoom, LapTooLong, SteelGradeUnknown, ConcreteGradeUnusable, PileMarkRepeated, PileWithoutMark,
            CapWithoutName, CapNameRepeated, UnknownCap, CapTies,
        });

        // In PileRules order, also the order in the cell.
        internal static IReadOnlyList<string> Switchable { get; } = Array.AsReadOnly(new[]
        {
            TypeMarkTooLong, CageShorterThanDiameter, ProjectNameTooLong,
            ZonesDoNotCover, BundleChange, BarsContinue, TransverseAboveToe, SpiralPitchRounded, RingGapsDiffer,
            BarsOutsideZone, TransverseAtHead, CageEndRingLeftOut, ShortSizeLap, RingLongerThanStock, LapTooShort, LastBarHalfLap, LapOnLap,
            RunOverStock, ConcreteGradeAsCube, BundleLapShort, CageSplitByStock, CageOverLimit, AutomaticProjection,
            BundleStaggerShort, BundleLapsLevel, SpiralLapPastJoint, RingLapRounded, LapNotRaised, ClearSpacing,
            DetailingBarCount, DetailingLeastSteel, DetailingTopLength, DetailingTieSize, DetailingEndTurns,
            DetailingTieLap, DetailingCover, DetailingPitch, TypeWithoutPiles, PileCountDiffers, LevelsDoNotHoldCage,
            TypedCountDiffers, PileLengthsDiffer, CountedAsTyped, MissingPileLevels, CapThicknessesDiffer, BarsPassCap, MissingLetters,
        });

        internal static IReadOnlyList<string> OffByDefault { get; } = Array.AsReadOnly(new[] { LastRingGapDiffers });

        private readonly ChoiceCell _choices;

        private WarningChoices(ChoiceCell choices) => _choices = choices;

        internal static WarningChoices Of(CellValue cell) =>
            new WarningChoices(ChoiceCell.Of(cell, Switchable, OffByDefault, AlwaysOn));

        internal bool IsOn(string ruleId) => _choices.IsOn(ruleId);

        internal WarningChoices With(string ruleId, bool on) => new WarningChoices(_choices.With(ruleId, on));

        internal string Text => _choices.Text;

        private bool Hidden(Issue issue) => issue.Severity != IssueSeverity.Error && !IsOn(issue.RuleId);

        internal IEnumerable<Issue> Shown(IEnumerable<Issue> issues) => issues.Where(i => !Hidden(i));

        internal int TurnedOff(IEnumerable<Issue> issues) =>
            issues.Where(i => i.Severity == IssueSeverity.Warning && Hidden(i) && !OffByDefault.Contains(i.RuleId))
                  .Select(i => i.RuleId).Distinct().Count();
    }
}
