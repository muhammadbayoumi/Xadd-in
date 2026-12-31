using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.rebarx.core;
using mbi.rebarx.ui.results;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>The bar schedule and summary on their own sheet after the type's details and sections.</summary>
    public static class RebarXScheduleSheet
    {
        /// <summary>The schedule follows the elevation and any separate sections sheet for a single type.</summary>
        public static int NumberOf(SheetSize size, PileTypeSchedule type) => ProjectSheets.ScheduleOf(size, type);

        /// <summary>Places the schedule in the room left of the type's usual blocks column.</summary>
        public static Sheet Of(SheetSize size, PileTypeSchedule type, TitleBlock titleBlock, IReadOnlyList<string> notes, IReadOnlyList<Party> parties,
                               IReadOnlyList<Revision> revisions, IReadOnlyList<Reference> references, IReadOnlyList<KeyPlanPile> keyPlan,
                               int sheets, string version, Action<IReadOnlyList<string>> leftOut, Func<string, double> projectWidth = null, int first = 1, Action<SheetColumnLayout> column = null)
        {
            if (leftOut == null) throw new ArgumentNullException(nameof(leftOut));
            if (type == null) throw new ArgumentNullException(nameof(type));
            if (titleBlock == null) throw new ArgumentNullException(nameof(titleBlock));
            if (notes == null) throw new ArgumentNullException(nameof(notes));
            if (parties == null) throw new ArgumentNullException(nameof(parties));
            if (revisions == null) throw new ArgumentNullException(nameof(revisions));
            if (references == null) throw new ArgumentNullException(nameof(references));
            RebarXSheet2.NoNullItem(parties, nameof(parties));
            RebarXSheet2.NoNullItem(revisions, nameof(revisions));
            RebarXSheet2.NoNullItem(references, nameof(references));
            if (keyPlan != null) RebarXSheet2.NoNullItem(keyPlan, nameof(keyPlan));
            int number = ProjectSheets.ScheduleOf(size, type, first);
            if (sheets < number)
                throw new ArgumentOutOfRangeException(nameof(sheets), sheets,
                    "The schedule sheet is one of " + number.ToString(CultureInfo.InvariantCulture) + " sheets or more.");
            if (string.IsNullOrWhiteSpace(version)) throw new ArgumentException("The version is null, empty or white space.", nameof(version));
            if (PileScenes.Stops(type)) throw new ArgumentException("The pile type is not drawn: its drawing stops.", nameof(type));

            var heading = new RebarXSheet2.SheetTitle("BAR SCHEDULE AND SUMMARY", number);
            var paper = RebarXSheet2.Paper(type, heading, titleBlock, notes, parties, revisions, references, keyPlan,
                                           sheets, version, size, projectWidth, Array.Empty<Scene>(), leftOut, column);
            string pages = BarScheduleForm.References(type, titleBlock, revisions, number);
            var layers = paper.Layers.Concat(ScheduleScene.Layers(type, RebarXSheet3.Room(size), pages, projectWidth)).ToList();
            var scene = new Scene(paper.LocalOrigin, layers, 1, version);
            return RebarXPrint.Sheet(size, new[] { Viewport.PaperSpace(RebarXSheet2.PaperId, scene, size) });
        }
    }
}
