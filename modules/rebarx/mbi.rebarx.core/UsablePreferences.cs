using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace mbi.rebarx.core
{
    /// <summary>
    /// The project's settings as the schedule can use them (#1839, the owner's rule: a finding warns and the drawing goes on).
    /// A setting V-01 refuses takes what a blank one takes, and the Warning gives both, the one typed and the one used. A
    /// typed number that can be worked with stays as typed, out of its range or not. A project with nothing to refuse gets the
    /// same settings back.
    /// </summary>
    internal sealed class UsablePreferences
    {
        private readonly List<Issue> _issues;

        private UsablePreferences(List<Issue> issues)
        {
            _issues = issues;
        }

        /// <summary>The settings to schedule with; each one replaced adds its V-01 to <paramref name="issues"/>.</summary>
        internal static PilePreferences Read(PileProject project, List<Issue> issues)
        {
            PilePreferences typed = project.Preferences;
            var read = new UsablePreferences(issues);
            PilePreferences used = typed.Copy();
            used.BarShapeReference = read.Option(PileTables.BarShapeReference, typed.BarShapeReference, BarShapeReference.Bs8666Of2020);
            if (!typed.RoundAsCode.HasValue)
            {
                used.RoundAsCode = PilePreferences.DefaultRoundAsCode;
                read.Refuse(PileTables.RoundAsCode, -1, 0, 1, PilePreferences.DefaultRoundAsCode ? 1 : 0, whole: true);
            }
            if (!typed.TransverseBelowHead.HasValue)
            {
                used.TransverseBelowHead = PilePreferences.DefaultTransverseBelowHead;
                read.Refuse(PileTables.TransverseBelowHead, -1, 0, 1, PilePreferences.DefaultTransverseBelowHead ? 1 : 0, whole: true);
            }
            used.StockLength = read.Stock(typed.StockLength, used.CutLengthStep);
            used.LapLongitudinal = read.Lap(PileTables.LapLongitudinal, typed.LapLongitudinal, project.Longitudinal, used);
            used.LapSpiral = read.Lap(PileTables.LapSpiral, typed.LapSpiral, project.Spiral, used);
            used.LapRing = read.Lap(PileTables.LapRing, typed.LapRing, null, used);
            used.MinClearSpacing = read.Number(PileTables.MinClearSpacing, typed.MinClearSpacing, PileScheduleBuilder.MaxMinSpacing,
                                               PilePreferences.DefaultMinClearSpacing);
            used.ProjectionUnit = read.Option(PileTables.ProjectionUnit, typed.ProjectionUnit, ProjectionUnit.BarDiameters);
            // Preserve the existing maximum physical reach (200 diameters of the largest supported bar).
            double maximum = PileScheduleBuilder.MaxProjection * (used.ProjectionUnit == ProjectionUnit.Millimetres ? PileTables.MaxBar : 1);
            // Only an empty cell opts in to development length. Invalid numbers retain the established zero fallback.
            if (!double.IsNaN(typed.Projection) && !(typed.Projection >= 0 && typed.Projection <= maximum))
            {
                read.Refuse(PileTables.Projection, typed.Projection, 0, maximum, 0,
                            millimetres: used.ProjectionUnit == ProjectionUnit.Millimetres);
                used.Projection = 0;
            }
            // While the box is off nothing uses the height, so a wrong one is told of and changes nothing (#2416).
            used.SpiralIntoCapLength = read.Blankable(PileTables.SpiralIntoCapLength, typed.SpiralIntoCapLength,
                                                      PileScheduleBuilder.MaxProjection * PileTables.MaxBar, positive: true,
                                                      unused: !typed.SpiralIntoCap);
            used.MaxLiftedCageLength = read.Blankable(PileTables.MaxLiftedCageLength, typed.MaxLiftedCageLength, PileTables.MaxCageLength);
            used.Embedment = read.Blankable(PileTables.Embedment, typed.Embedment, PileScheduleBuilder.MaxEmbedment);
            used.BarPastSizeChange = read.Option(PileTables.BarPastSizeChange, typed.BarPastSizeChange, BarPastSizeChange.Larger);
            used.AddedBarsStart = read.Option(PileTables.AddedBarsStart, typed.AddedBarsStart, AddedBarsStart.AtZoneTop);
            used.BarsPastZoneChange = read.Option(PileTables.BarsPastZoneChange, typed.BarsPastZoneChange, BarsPastZoneChange.None);
            used.BundleLapStagger = read.Option(PileTables.BundleLapStagger, typed.BundleLapStagger, BundleLapStagger.OnePointThreeLaps);
            used.LapClearSpacing = read.Option(PileTables.LapClearSpacing, typed.LapClearSpacing, LapClearSpacing.PairAsOneBar);
            used.RingDistribution = read.Option(PileTables.RingDistribution, typed.RingDistribution, RingDistribution.FromTopWithBottomRing);
            used.SpiralEndTurns = read.Option(PileTables.SpiralEndTurns, typed.SpiralEndTurns, SpiralEndTurns.OneAndAHalf);
            used.SpiralAtCageJoint = read.Option(PileTables.SpiralAtCageJoint, typed.SpiralAtCageJoint, SpiralAtCageJoint.Lap);
            used.FullStockBars = read.Option(PileTables.FullStockBars, typed.FullStockBars, FullStockBars.FromTop);
            used.DetailingReference = read.Option(PileTables.DetailingReference, typed.DetailingReference, DetailingReference.Aci318Of2025);
            used.KeyPlanPiles = read.Option(PileTables.KeyPlanPiles, typed.KeyPlanPiles, KeyPlanPiles.Type);
            // Read only when the bars that stop run a typed length: a blank one then runs none, as does one refused.
            bool runs = used.BarsPastZoneChange == BarsPastZoneChange.TypedLength;
            if (runs || !double.IsNaN(typed.BarsPastZoneChangeLength))
                used.BarsPastZoneChangeLength = read.Number(PileTables.BarsPastZoneChangeLength, typed.BarsPastZoneChangeLength,
                                                            PileScheduleBuilder.MaxBarsPastZoneChange, 0);
            return used;
        }

        /// <summary>
        /// The stock bar: out of its range or blank it is 12 m; off the step cut lengths go up to (#697), the step below it, so
        /// that no bar is scheduled longer than the bar it is cut from.
        /// </summary>
        private double Stock(double typed, int step)
        {
            const double min = PileScheduleBuilder.MinStock, max = PileScheduleBuilder.MaxStock;
            if (!(typed >= min && typed <= max))
            {
                Refuse(PileTables.StockLength, typed, min, max, PilePreferences.DefaultStockLength);
                return PilePreferences.DefaultStockLength;
            }
            double steps = typed / step;
            if (Math.Abs(steps - Math.Round(steps)) * step <= BarCutting.Tolerance) return typed;
            double used = Math.Floor(steps) * step;
            Add(PileTables.StockLength, IssueText.Pair("value", typed), IssueText.Pair("step", (long)step), IssueText.Pair(UsedKey, used));
            return used;
        }

        /// <summary>
        /// A lap: blank, or no length at all, is the code's. One over its range is kept where K-01 judges it, against the stock
        /// bar: for the main bars and the spiral. Where none of their bars can be cut by it, K-01 takes a blank's in its place,
        /// so V-01 says blank too. A ring's lap no rule judges, so one over its range is read as blank.
        /// </summary>
        /// <param name="column">The setting.</param>
        /// <param name="typed">The lap typed, in bar diameters.</param>
        /// <param name="zones">The zones whose bars take the lap; null for the rings.</param>
        /// <param name="cut">The settings that say what a stock bar can take (<see cref="PilePreferences.Cuts"/>).</param>
        private double Lap(string column, double typed, IEnumerable<PileZoneRow> zones, PilePreferences cut)
        {
            const double max = PileScheduleBuilder.MaxLap;
            if (double.IsNaN(typed) || (typed >= 0 && typed <= max)) return typed;
            bool kept = zones != null && typed > max && !double.IsInfinity(typed);
            double[] bars = kept ? zones.Select(z => z.Bar).Where(b => b > 0).ToArray() : new double[0];
            Refuse(column, typed, 0, max, kept && (bars.Length == 0 || bars.Any(b => cut.Cuts(typed * b))) ? typed : double.NaN);
            return kept ? typed : double.NaN;
        }

        /// <summary>A number from 0 that a blank leaves out.</summary>
        private double Blankable(string column, double typed, double max, bool millimetres = false, bool positive = false, bool unused = false)
        {
            if (double.IsNaN(typed) || ((positive ? typed > 0 : typed >= 0) && typed <= max)) return typed;
            Refuse(column, typed, 0, max, double.NaN, millimetres: millimetres, positive: positive, unused: unused);
            return double.NaN;
        }

        private double Number(string column, double typed, double max, double otherwise)
        {
            if (typed >= 0 && typed <= max) return typed;
            Refuse(column, typed, 0, max, otherwise);
            return otherwise;
        }

        /// <summary>An option outside its choices, 0 to the enum's last, takes its default.</summary>
        private T Option<T>(string column, T typed, T otherwise) where T : struct, Enum
        {
            int value = Convert.ToInt32(typed, CultureInfo.InvariantCulture);
            int last = Enum.GetValues(typeof(T)).Cast<T>().Max(v => Convert.ToInt32(v, CultureInfo.InvariantCulture));
            if (value >= 0 && value <= last) return typed;
            Refuse(column, value, 0, last, Convert.ToInt32(otherwise, CultureInfo.InvariantCulture), whole: true);
            return otherwise;
        }

        private void Refuse(string column, double typed, double min, double max, double used, bool whole = false, bool millimetres = false, bool positive = false, bool unused = false)
        {
            var data = new List<KeyValuePair<string, string>>
            {
                IssueText.Pair("value", typed), IssueText.Pair("min", min), IssueText.Pair("max", max),
                // What a blank takes is not always one number: a lap goes by the bar and the grades.
                unused ? IssueText.Pair(UsedKey, Unused) : double.IsNaN(used) ? IssueText.Pair(UsedKey, Blank) : IssueText.Pair(UsedKey, used),
            };
            if (positive) data.Add(IssueText.Pair("above", "true"));
            if (whole) data.Add(IssueText.Pair("whole", "true"));
            if (millimetres) data.Add(IssueText.Pair("unit", "mm"));
            Add(column, data.ToArray());
        }

        private void Add(string column, params KeyValuePair<string, string>[] data)
        {
            _issues.Add(new Issue(PileRules.ValueImpossible, IssueSeverity.Warning, new[] { new SourceRef(PileTables.Settings, 0, column) },
                                  null, new[] { IssueText.Pair("field", column) }.Concat(data)));
        }

        /// <summary>V-01's data: the value used in place of the one typed.</summary>
        internal const string UsedKey = "used";

        /// <summary><see cref="UsedKey"/> where the setting is read as blank.</summary>
        internal const string Blank = "blank";

        /// <summary><see cref="UsedKey"/> where nothing takes the setting as it stands: no bar is missing for it.</summary>
        internal const string Unused = "unused";
    }
}
