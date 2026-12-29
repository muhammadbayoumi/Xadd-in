using System;
using System.Collections.Generic;
using System.Globalization;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>Sheet numbers and list fits in schedule order for one calculation.</summary>
    public sealed class ProjectSheets
    {
        private readonly Dictionary<string, RebarXListsSheet> _fits = new Dictionary<string, RebarXListsSheet>(PileMarks.Comparer);
        private readonly Dictionary<string, Exception> _failures = new Dictionary<string, Exception>(PileMarks.Comparer);

        internal Exception Failure(string mark) => _failures.TryGetValue(mark, out var error) ? error : null;

        /// <summary>Count only drawings with a cage. Each can take at most four sheets.</summary>
        public ProjectSheets(PileSchedule schedule, PileInput input)
            : this(schedule, input, RebarXListsSheet.ForProject) { }

        internal delegate RebarXListsSheet FitType(PileTypeSchedule type, PileSchedule schedule, PileInput input,
            Func<string, double> width, int first, int digits);

        internal ProjectSheets(PileSchedule schedule, PileInput input, FitType fitType)
        {
            var font = SheetFont.Read(out _);
            var width = font == null ? null : SheetFont.Width(font);
            int digits = (4 * schedule.Types.Count).ToString(CultureInfo.InvariantCulture).Length;
            foreach (var type in schedule.Types)
            {
                if (type.Zones.Count == 0 || PileScenes.Refusal(type) != null) continue;
                RebarXListsSheet fit;
                try
                {
                    fit = fitType(type, schedule, input, width, TypeSheets + 1, digits);
                }
                catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException)
                {
                    _failures.Add(type.Mark, ex);
                    continue;
                }
                _fits.Add(type.Mark, fit);
                TypeSheets = fit.Sheets;
            }
            Spirals = new SpiralDetailSheet.Schedule(schedule, this);
        }

        internal int TypeSheets { get; }
        internal SpiralDetailSheet.Schedule Spirals { get; private set; }

        // Some layouts are refused only when composed. One short notice replaces all their zones.
        internal void ExcludeRefused(PileSchedule schedule, IReadOnlyDictionary<string, string> refused)
        {
            if (Spirals.Pages > 0 && refused.Count > 0)
                Spirals = new SpiralDetailSheet.Schedule(schedule, this, refused);
        }

        /// <summary>Number of sheets across all pile types, including the shared spiral detail.</summary>
        public int Total => TypeSheets + Spirals.Pages;

        /// <summary>The type's sheets, or null when the type has none.</summary>
        public RebarXListsSheet this[string mark] => mark != null && _fits.TryGetValue(mark, out var fit) ? fit : null;

        internal static int ScheduleOf(PileTypeSchedule type, int first = 1) => first + (RebarXSheet3.Needed(type) ? 2 : 1);
    }
}
