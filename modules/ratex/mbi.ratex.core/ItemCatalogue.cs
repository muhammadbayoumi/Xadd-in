using System.Collections.Generic;
using System.Linq;

namespace mbi.ratex.core
{
    public sealed class DescriptionSource
    {
        public string Name { get; }
        public string Country { get; }
        public string Edition { get; }
        public string Code { get; }
        public string Description { get; }
        public DescriptionSource(string name, string country, string edition, string code, string description)
        {
            Name = name;
            Country = country;
            Edition = edition;
            Code = code;
            Description = description;
        }

        // The qualified identifier travels to the picker. Only the catalogue resolves a selection.
        public string Key(string master) => master + "@" + Name + "@" + Edition;
    }

    public sealed class MasterItem
    {
        public string Code { get; }
        public string Unit { get; }
        public string Category { get; }
        public string Aliases { get; }
        public string Measurement { get; }
        public string Includes { get; }
        public string Excludes { get; }
        public IReadOnlyList<DescriptionSource> Descriptions { get; }

        internal MasterItem(string code, string description, string unit, string category, string aliases,
            string measurement, string includes, string excludes, params DescriptionSource[] alternatives)
        {
            Code = code;
            Unit = unit;
            Category = category;
            Aliases = aliases;
            Measurement = measurement;
            Includes = includes;
            Excludes = excludes;
            Descriptions = new[] { new DescriptionSource("RateX", "", "", code, description) }.Concat(alternatives).ToArray();
        }
    }

    // Illustrative catalogue only. The edition and country describe the specification, never the price.
    public static class ExampleCatalogue
    {
        private static DescriptionSource Egypt(string code, string text) => new DescriptionSource("Egypt", "Egypt", "2026", code, text);
        private static DescriptionSource Saudi(string code, string text) => new DescriptionSource("Saudi Arabia", "Saudi Arabia", "2025", code, text);
        private static DescriptionSource Emirates(string code, string text) => new DescriptionSource("UAE", "UAE", "2026", code, text);
        private static DescriptionSource International(string code, string text) => new DescriptionSource("International", "", "2024", code, text);
        private static DescriptionSource Company(string code, string text) => new DescriptionSource("Company library", "", "2026", code, text);

        public static IReadOnlyList<MasterItem> Items { get; } = new[] {
            new MasterItem("EXC-0001", "الحفر الميكانيكي في تربة عادية شامل التحميل", "m³", "Roads/Earthworks/Excavation",
                "Mechanical excavation in common soil|Excavation|حفر|حفريات|حفر بالبوكلين|حفر ميكانيكي|حفر بالحفار|digging|excavator|حفر وتحميل|حفر بالباكلودر",
                "In situ", "Excavation, loading", "Haulage, disposal",
                Egypt("2-1-1", "الحفر في تربة عادية باستخدام المعدات الميكانيكية شاملاً التحميل"),
                Saudi("203.01", "حفر التربة العادية وتحميل ناتج الحفر"),
                Emirates("EW-102", "Excavation in common material including loading"),
                International("E-210", "Mechanical excavation and loading in ordinary soil"),
                Company("CIV-001", "حفر ميكانيكي وتحميل بدون نقل")),
            new MasterItem("EXC-0002", "حفر في تربة عادية بدون تحميل", "m³", "Roads/Earthworks/Excavation",
                "excavation only|حفريات بدون تحميل|حفر فقط",
                "In situ", "Excavation", "Loading, haulage, disposal",
                Egypt("2-1-2", "حفر تربة عادية فقط دون تحميل"),
                International("E-211", "Common excavation excluding loading")),
            new MasterItem("EXC-0003", "حفر وتحميل ونقل ناتج الحفر", "m³", "Roads/Earthworks/Excavation",
                "excavation haulage transport|حفريات ونقل|حفر ونقل",
                "In situ", "Excavation, loading, haulage", "Disposal fees",
                Egypt("2-1-3", "حفر وتحميل ونقل ناتج الحفر"),
                Saudi("203.04", "حفر التربة مع التحميل والنقل"),
                Emirates("EW-103", "Excavation with loading and haulage")),
            new MasterItem("EXC-0005", "الحفر في تربة صخرية", "m³", "Roads/Earthworks/Excavation",
                "rock excavation|حفر صخر|حفريات صخرية",
                "In situ", "Breaking rock, excavation", "Loading, haulage, disposal",
                Saudi("203.02", "حفر التربة الصخرية"),
                International("E-212", "Rock excavation")),
            new MasterItem("FIL-0001", "ردم ودمك على طبقات", "m³", "Roads/Earthworks/Embankment",
                "fill and compaction|backfill|ردميات|ردم",
                "Compacted volume", "Spreading, watering, compaction", "Removal of unsuitable soil",
                Egypt("2-2-1", "الردم على طبقات مع الدمك"),
                Saudi("204.01", "ردم التربة ودمكها"),
                Company("CIV-002", "Fill and compaction")),
            new MasterItem("BAS-0001", "طبقة أساس من الركام", "m³", "Roads/Pavement/Base course",
                "base course|aggregate|سن|اساس",
                "Compacted volume", "Supply, grading, compaction", "Prime coat",
                Egypt("3-1-1", "طبقة أساس من السن"),
                International("B-101", "Aggregate base course")),
            new MasterItem("PRI-0001", "رش طبقة التشريب البيتومينية", "m²", "Roads/Pavement/Surfacing",
                "bitumen prime coat|بيتومين|رش",
                "Treated area", "Surface cleaning, spraying", "Asphalt surfacing",
                Saudi("401.01", "رش طبقة التشريب"),
                Emirates("BC-01", "Bituminous prime coat")),
            new MasterItem("ASP-0001", "طبقة أسفلتية سطحية", "m²", "Roads/Pavement/Surfacing",
                "asphalt wearing course|اسفلت|سفلتة",
                "Finished area", "Hot mix, paving, compaction", "Prime and tack coats",
                Egypt("4-2-1", "طبقة سطحية من الخلطة الأسفلتية"),
                Company("CIV-004", "Asphalt wearing course")),
            new MasterItem("CON-0001", "خرسانة عادية للأساسات", "m³", "Buildings/Concrete",
                "plain concrete|خرسانات|خرسانة",
                "Placed volume", "Concrete supply and placing", "Formwork, reinforcement",
                Egypt("5-1-1", "توريد وصب خرسانة عادية للأساسات"),
                Company("CIV-011", "Plain concrete for foundations")),
            new MasterItem("PIP-0001", "توريد وتركيب مواسير صرف", "m", "Infrastructure/Pipelines",
                "pipes drainage sewer|انابيب|مواسير",
                "Installed length", "Pipe supply, laying, jointing", "Trenching, backfill",
                Emirates("DR-010", "Supply and install drainage pipes"),
                International("P-101", "Drainage pipe installation including supply"))
        };
    }
}
