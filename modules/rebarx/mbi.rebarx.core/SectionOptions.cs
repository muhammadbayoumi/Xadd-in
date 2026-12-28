namespace mbi.rebarx.core
{
    /// <summary>The annotation choices offered in Settings, in workbook order.</summary>
    public enum SectionProfile
    {
        /// <summary>Dimensions and bar counts, including both groups at a lap.</summary>
        Standard,
        /// <summary>Dimensions only on the section itself.</summary>
        Minimal,
        /// <summary>Dimensions, counts and leaders.</summary>
        Detailed,
        /// <summary>Each annotation and detail follows its own switch.</summary>
        Custom
    }

    /// <summary>
    /// The effective drawing choices for one project. The workbook retains the individual switches when
    /// the user picks a preset. None of these choices change the cut positions, cage geometry or bar list.
    /// </summary>
    public sealed class SectionOptions
    {
        /// <summary>A new project and an older project with no profile both start with Standard.</summary>
        public static SectionOptions Standard { get; } = new SectionOptions();

        /// <summary>Resolve a profile and its Custom switches. Blank switches start with the Standard values.</summary>
        public SectionOptions(SectionProfile profile = SectionProfile.Standard,
                              bool pileDiameter = true, bool cover = true, bool counts = true,
                              bool mainLeader = false, bool spiralLeader = false, bool ringLeader = false,
                              bool spiralDetail = true, bool spiralDiameter = true, bool pitch = true,
                              bool stock = true, bool lap = true, bool cuts = true, bool endTurns = true,
                              bool ringDetail = true, bool ringDimensions = true, bool ringText = true)
        {
            Profile = profile == SectionProfile.Custom || profile == SectionProfile.Detailed || profile == SectionProfile.Minimal
                ? profile : SectionProfile.Standard;
            bool custom = Profile == SectionProfile.Custom;
            PileDiameter = !custom || pileDiameter;
            Cover = !custom || cover;
            Counts = custom ? counts : Profile != SectionProfile.Minimal;
            MainLeader = custom ? mainLeader : Profile == SectionProfile.Detailed;
            SpiralLeader = custom ? spiralLeader : Profile == SectionProfile.Detailed;
            RingLeader = custom ? ringLeader : Profile == SectionProfile.Detailed;
            SpiralDetail = !custom || spiralDetail;
            SpiralDiameter = SpiralDetail && (!custom || spiralDiameter);
            Pitch = SpiralDetail && (!custom || pitch);
            Stock = SpiralDetail && (!custom || stock);
            Lap = SpiralDetail && (!custom || lap);
            Cuts = SpiralDetail && (!custom || cuts);
            EndTurns = SpiralDetail && (!custom || endTurns);
            RingDetail = !custom || ringDetail;
            RingDimensions = RingDetail && (!custom || ringDimensions);
            RingText = RingDetail && (!custom || ringText);
        }

        /// <summary>The active profile.</summary>
        public SectionProfile Profile { get; }
        /// <summary>Section diameter.</summary>
        public bool PileDiameter { get; }
        /// <summary>Section cover.</summary>
        public bool Cover { get; }
        /// <summary>Bar counts at centre.</summary>
        public bool Counts { get; }
        /// <summary>Main bar leader.</summary>
        public bool MainLeader { get; }
        /// <summary>Spiral leader.</summary>
        public bool SpiralLeader { get; }
        /// <summary>Ring leader.</summary>
        public bool RingLeader { get; }
        /// <summary>Spiral detail.</summary>
        public bool SpiralDetail { get; }
        /// <summary>Spiral outside diameter.</summary>
        public bool SpiralDiameter { get; }
        /// <summary>Pitch and axial rise.</summary>
        public bool Pitch { get; }
        /// <summary>Stock length and turns.</summary>
        public bool Stock { get; }
        /// <summary>Spiral lap on detail.</summary>
        public bool Lap { get; }
        /// <summary>Cuts per cage.</summary>
        public bool Cuts { get; }
        /// <summary>End turns on detail.</summary>
        public bool EndTurns { get; }
        /// <summary>Ring detail.</summary>
        public bool RingDetail { get; }
        /// <summary>Ring diameter and lap.</summary>
        public bool RingDimensions { get; }
        /// <summary>Ring count and length.</summary>
        public bool RingText { get; }
    }
}
