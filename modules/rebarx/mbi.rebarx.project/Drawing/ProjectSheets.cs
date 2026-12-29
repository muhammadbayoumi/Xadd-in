using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>Sheet numbers and list fits in schedule order for one calculation.</summary>
    public sealed class ProjectSheets
    {
        private readonly Dictionary<string, RebarXListsSheet> _fits = new Dictionary<string, RebarXListsSheet>(PileMarks.Comparer);
        private readonly Dictionary<string, Exception> _failures = new Dictionary<string, Exception>(PileMarks.Comparer);

        internal Exception Failure(string mark) => _failures.TryGetValue(mark, out var error) ? error : null;

        /// <summary>Count only drawings with a cage.</summary>
        public ProjectSheets(PileSchedule schedule, PileInput input)
            : this(schedule, input, RebarXListsSheet.ForProject) { }

        internal delegate RebarXListsSheet FitType(PileTypeSchedule type, PileSchedule schedule, PileInput input,
            Func<string, double> width, int first, int digits);

        internal ProjectSheets(PileSchedule schedule, PileInput input, FitType fitType)
        {
            var font = SheetFont.Read(out _);
            var width = font == null ? null : SheetFont.Width(font);
            int digits = schedule.Types.Sum(t => t.Zones.Count == 0 || PileScenes.Refusal(t) != null ? 0 : 3 + Math.Max(1, RebarXSheet3.Count(t))).ToString(CultureInfo.InvariantCulture).Length;
            foreach (var type in schedule.Types)
            {
                if (type.Zones.Count == 0 || PileScenes.Refusal(type) != null) continue;
                RebarXListsSheet fit;
                try
                {
                    fit = fitType(type, schedule, input, width, Total + 1, digits);
                }
                catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException)
                {
                    _failures.Add(type.Mark, ex);
                    continue;
                }
                _fits.Add(type.Mark, fit);
                Total = fit.Sheets;
            }
        }

        /// <summary>Number of sheets across all pile types.</summary>
        public int Total { get; }

        /// <summary>The type's sheets, or null when the type has none.</summary>
        public RebarXListsSheet this[string mark] => mark != null && _fits.TryGetValue(mark, out var fit) ? fit : null;

        internal static int ScheduleOf(PileTypeSchedule type, int first = 1) => first + 1 + RebarXSheet3.Count(type);
    }
}
