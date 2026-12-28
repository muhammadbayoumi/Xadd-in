using System.Collections.Generic;
using mbi.rebarx.core;

namespace mbi.rebarx.ui
{
    /// <summary>
    /// A drawing switch in Settings. Creation, blank cells and the record page use the same defaults
    /// and the same column order. A preset never writes over the project's saved Custom switches.
    /// </summary>
    internal sealed class SectionSwitch
    {
        private SectionSwitch(string key, string header, bool start)
        {
            Key = key;
            Header = header;
            Start = start;
        }

        internal string Key { get; }
        internal string Header { get; }
        internal bool Start { get; }

        private static readonly SectionOptions Defaults = SectionOptions.Standard;
        internal static readonly SectionSwitch PileDiameter = new SectionSwitch(PileTables.SectionPileDiameter, "Section diameter", Defaults.PileDiameter);
        internal static readonly SectionSwitch Cover = new SectionSwitch(PileTables.SectionCover, "Section cover", Defaults.Cover);
        internal static readonly SectionSwitch Counts = new SectionSwitch(PileTables.SectionCounts, "Bar counts at centre", Defaults.Counts);
        internal static readonly SectionSwitch MainLeader = new SectionSwitch(PileTables.SectionMainLeader, "Main bar leader", Defaults.MainLeader);
        internal static readonly SectionSwitch SpiralLeader = new SectionSwitch(PileTables.SectionSpiralLeader, "Spiral leader", Defaults.SpiralLeader);
        internal static readonly SectionSwitch RingLeader = new SectionSwitch(PileTables.SectionRingLeader, "Ring leader", Defaults.RingLeader);
        internal static readonly SectionSwitch SpiralDetail = new SectionSwitch(PileTables.SectionSpiralDetail, "Spiral detail", Defaults.SpiralDetail);
        internal static readonly SectionSwitch SpiralDiameter = new SectionSwitch(PileTables.SectionSpiralDiameter, "Spiral outside diameter", Defaults.SpiralDiameter);
        internal static readonly SectionSwitch Pitch = new SectionSwitch(PileTables.SectionPitch, "Pitch and axial rise", Defaults.Pitch);
        internal static readonly SectionSwitch Stock = new SectionSwitch(PileTables.SectionStock, "Stock length and turns", Defaults.Stock);
        internal static readonly SectionSwitch Lap = new SectionSwitch(PileTables.SectionLap, "Spiral lap on detail", Defaults.Lap);
        internal static readonly SectionSwitch Cuts = new SectionSwitch(PileTables.SectionCuts, "Cuts per cage", Defaults.Cuts);
        internal static readonly SectionSwitch EndTurns = new SectionSwitch(PileTables.SectionEndTurns, "End turns on detail", Defaults.EndTurns);
        internal static readonly SectionSwitch RingDetail = new SectionSwitch(PileTables.SectionRingDetail, "Ring detail", Defaults.RingDetail);
        internal static readonly SectionSwitch RingDimensions = new SectionSwitch(PileTables.SectionRingDimensions, "Ring diameter and lap length", Defaults.RingDimensions);
        internal static readonly SectionSwitch RingText = new SectionSwitch(PileTables.SectionRingText, "Ring count and length", Defaults.RingText);

        internal static IReadOnlyList<SectionSwitch> All { get; } = new[]
        {
            PileDiameter, Cover, Counts, MainLeader, SpiralLeader, RingLeader,
            SpiralDetail, SpiralDiameter, Pitch, Stock, Lap, Cuts, EndTurns,
            RingDetail, RingDimensions, RingText
        };
    }
}
