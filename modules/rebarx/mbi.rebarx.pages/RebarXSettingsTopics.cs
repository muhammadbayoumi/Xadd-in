using System.Collections.Generic;
using System.Linq;
using mbi.platform.window;
using mbi.rebarx.ui;
using mbi.window.pages;
using static mbi.rebarx.core.PileTables;
using static mbi.rebarx.ui.RebarXSettings;

namespace mbi.rebarx.pages
{
    /// <summary>The settings index in display order, with the sections' original rows and sources.</summary>
    internal static class RebarXSettingsTopics
    {
        internal static IReadOnlyList<RecordTopic> Of() => Of(null);

        // The workbook and the settings editor share a stable column key.
        internal static string DisplayName(string header) => header == "Cover" ? "Side cover" :
            header == "Stagger of the laps in a bundle" ? "Bundle lap stagger" : header;

        internal static IReadOnlyList<RecordTopic> Of(RebarXRead read)
        {
            const string setup = "Project setup";
            const string design = "Design";
            const string detailing = "Detailing & fabrication";
            const string sheet = "Drawing sheet";

            var rows = Sections.SelectMany(section => section.Rows).ToDictionary(row => row.Header ?? row.Label);
            var topics = new List<RecordTopic>();

            RecordRow Column(string column) => RebarXTables.IsLeftOut(Settings, column)
                ? null : rows[RebarXTables.HeaderOf(Settings, column)];

            void Add(string group, string id, string title, string path, params RecordRow[] ordered)
            {
                var settings = ordered.Where(row => row != null)
                    .Select(row => new RecordSetting(row, RebarXSettingsBlanks.Of(row.Header),
                        id == "head" ? RebarXHead.DisplayName(row.Header) : DisplayName(row.Header))).ToArray();
                if (settings.Length > 0)
                    topics.Add(new RecordTopic(id, group, title, new[] { "path " + path }, settings,
                        id == "cover" ? RebarXCover.For(settings) : null,
                        id == "laps" ? RebarXLaps.For(settings) : null,
                        id == "head" ? RebarXHead.For(settings) : null));
            }

            Add(setup, "codes", "Codes & standards",
                "M12 6Q8 3 2 5v14q6-2 10 1 4-3 10-1V5Q16 3 12 6v14",
                Column(DetailingReference), Column(BarShapeReference), Column(RoundAsCode));
            Add(setup, "materials", "Materials & sizes",
                "M3 16 16 3l5 5L8 21z M7 12l3 3m0-6 2 2m1-5 3 3",
                Column(ConcreteGrade), Column(SteelGrade), Column(RebarXTables.BarSizes), Column(MaxAggregateSize),
                rows[DensityLabel], rows[MassLabel]);
            topics.Add(RebarXWarningsTopic.Of());

            Add(design, "cover", "Cover & spacing",
                "M21.5 12a9.5 9.5 0 1 1-19 0 9.5 9.5 0 1 1 19 0 M17.4 12a5.4 5.4 0 1 1-10.8 0 5.4 5.4 0 1 1 10.8 0 M12 2.5v4.1m0 10.8v4.1",
                RebarXCover.Columns.Select(Column).ToArray());
            Add(design, "laps", "Laps & bundles",
                "M3 8h13m-8 8h13M8 4v16M16 4v16",
                RebarXLaps.Columns.Select(Column).Concat(new[] { rows[MinimumLapLabel] }).ToArray());
            Add(design, "head", "Pile head",
                "M2 4h20v6H2zM7 10v11m10-11v11M10 7v14m4-14v14M7 15h10",
                RebarXHead.Columns.Select(Column).ToArray());
            Add(design, "concrete", "Concrete & testing",
                "M9 5h12M9 12h12M9 19h12M2 5l1.5 1.5L6 3.5M2 12l1.5 1.5L6 10.5M2 19l1.5 1.5L6 17.5",
                Column(Slump), Column(ConcreteMethod), Column(ConcreteTests), Column(OverCasting),
                Column(PositionTolerance), Column(VerticalityTolerance), Column(CslTubeDiameter), Column(CslAboveCutOff));

            Add(detailing, "zones", "Zone changes",
                "M6 2v20m12-20v20M3 6h18M3 17h18M3 11.5h4m3 0h4m3 0h4",
                Column(BarPastSizeChange), Column(AddedBarsStart), Column(BarsPastZoneChange), Column(BarsPastZoneChangeLength));
            Add(detailing, "ties", "Spirals & rings",
                "M6 3v18M18 3v18M4 5l16-2L4 10l16-2L4 15l16-2L4 20l16-2",
                Column(SpiralEndTurns), Column(RingDistribution), Column(SpacerFewest), Column(SpacerSpacing));
            Add(detailing, "joints", "Cage joints",
                "M6 2v12m12-4v12M2 8h12m-4 8h12",
                Column(SpiralAtCageJoint), Column(MaxLiftedCageLength));
            Add(detailing, "stock", "Stock & cutting",
                "M5 3v18m14-18v18M3 5h18M3 10h18M3 15h18M3 20h18",
                Column(StockLength), Column(FullStockBars));

            Add(sheet, "title", "Title block",
                "M2.5 4h19v16h-19zM2.5 15h19m-8 0v5M6 8h7",
                Column(RebarXTables.ProjectName), RecordRow.Column(RebarXTables.LegalOwnerSpec.Header, null),
                Column(RebarXTables.DrawnBy), Column(RebarXTables.CheckedBy), Column(RebarXTables.ApprovedBy));
            Add(sheet, "notes", "Key plan & notes",
                "M3 3h18v13l-5 5H3zM16 21v-5h5M7 8h10M7 12h6",
                Column(KeyPlanPiles), Column(CageSections), Column(LapSections), Column(ZoneLengths), Column(VaryingLevels),
                Column(TestPileTitle), Column(SettingOutPiles), Column(CoordinateGrid), Column(RebarXTables.Notes));

            topics.Add(RebarXNotesTopic.Of(read));
            return topics.AsReadOnly();
        }
    }
}
