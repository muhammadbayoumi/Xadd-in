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

        private readonly HashSet<string> _off;
        private readonly IReadOnlyList<string> _unknown;

        private WarningChoices(HashSet<string> off, IReadOnlyList<string> unknown)
        {
            _off = off;
            _unknown = unknown;
        }

        internal static WarningChoices Of(CellValue cell)
        {
            var off = new HashSet<string>(OffByDefault, StringComparer.OrdinalIgnoreCase);
            var unknown = new List<string>();
            if (cell.Kind == CellKind.Text)
            {
                foreach (string entry in cell.Text.Split(','))
                {
                    string[] words = entry.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                    if (words.Length == 0) continue;
                    if (words.Length == 2 && (words[1].Equals("on", StringComparison.OrdinalIgnoreCase)
                                            || words[1].Equals("off", StringComparison.OrdinalIgnoreCase)))
                    {
                        if (AlwaysOn.Contains(words[0], off.Comparer)) continue;
                        if (Switchable.Contains(words[0], off.Comparer) || OffByDefault.Contains(words[0], off.Comparer))
                        {
                            if (words[1].Equals("on", StringComparison.OrdinalIgnoreCase)) off.Remove(words[0]);
                            else off.Add(words[0]);
                            continue;
                        }
                    }
                    unknown.Add(entry.Trim());
                }
            }
            return new WarningChoices(off, unknown);
        }

        internal bool IsOn(string ruleId) => !_off.Contains(ruleId);

        internal WarningChoices With(string ruleId, bool on)
        {
            if (!Switchable.Contains(ruleId, _off.Comparer) && !OffByDefault.Contains(ruleId, _off.Comparer))
                throw new ArgumentException("This rule cannot be switched.", nameof(ruleId));
            var off = new HashSet<string>(_off, _off.Comparer);
            if (on) off.Remove(ruleId);
            else off.Add(ruleId);
            return new WarningChoices(off, _unknown);
        }

        internal string Text => string.Join(", ", Switchable.Where(_off.Contains).Select(id => id + " off")
            .Concat(OffByDefault.Where(IsOn).Select(id => id + " on")).Concat(_unknown));

        private bool Hidden(Issue issue) => issue.Severity != IssueSeverity.Error && _off.Contains(issue.RuleId);

        internal IEnumerable<Issue> Shown(IEnumerable<Issue> issues) => issues.Where(i => !Hidden(i));

        internal int TurnedOff(IEnumerable<Issue> issues) =>
            issues.Where(i => i.Severity == IssueSeverity.Warning && Hidden(i) && !OffByDefault.Contains(i.RuleId))
                  .Select(i => i.RuleId).Distinct().Count();
    }
}
