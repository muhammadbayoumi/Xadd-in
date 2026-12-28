namespace mbi.rebarx.core
{
    /// <summary>Annotation choices for the pile elevation, in Settings order.</summary>
    public enum ElevationProfile
    {
        /// <summary>Spiral and ring callouts. The main bars are detailed on the left.</summary>
        Standard,
        /// <summary>Keep levels, dimensions, laps and cover without bar callouts.</summary>
        Minimal,
        /// <summary>Include main bar and bundle callouts as well.</summary>
        Detailed,
        /// <summary>Use the saved annotation switches.</summary>
        Custom
    }

    /// <summary>How to label the rings on an elevation when their callouts are shown.</summary>
    public enum RingLabelMode
    {
        /// <summary>B. Give consecutive matching zones a common label.</summary>
        Grouped,
        /// <summary>A. Label each zone separately.</summary>
        PerZone,
        /// <summary>C. Refer to a table of ring zones.</summary>
        Table
    }

    /// <summary>Elevation annotations only. The profile and ring label mode do not change the steel.</summary>
    public sealed class ElevationOptions
    {
        /// <summary>Defaults for new projects and workbooks without elevation settings.</summary>
        public static ElevationOptions Standard { get; } = new ElevationOptions();

        /// <summary>Resolve the profile and its switches independently of the ring label mode.</summary>
        public ElevationOptions(ElevationProfile profile = ElevationProfile.Standard, RingLabelMode ringLabels = RingLabelMode.Grouped,
                                bool mainLeader = false, bool bundles = false, bool spiralLeader = true, bool ringLeader = true)
        {
            Profile = profile == ElevationProfile.Minimal || profile == ElevationProfile.Detailed || profile == ElevationProfile.Custom
                ? profile : ElevationProfile.Standard;
            RingLabels = ringLabels == RingLabelMode.PerZone || ringLabels == RingLabelMode.Table ? ringLabels : RingLabelMode.Grouped;
            bool custom = Profile == ElevationProfile.Custom;
            MainLeader = custom ? mainLeader : Profile == ElevationProfile.Detailed;
            Bundles = custom ? bundles : Profile == ElevationProfile.Detailed;
            SpiralLeader = custom ? spiralLeader : Profile != ElevationProfile.Minimal;
            RingLeader = custom ? ringLeader : Profile != ElevationProfile.Minimal;
        }

        /// <summary>The active elevation preset or Custom.</summary>
        public ElevationProfile Profile { get; }
        /// <summary>The ring label convention, retained even while ring labels are hidden.</summary>
        public RingLabelMode RingLabels { get; }
        /// <summary>Repeat main bar marks and quantities on the right.</summary>
        public bool MainLeader { get; }
        /// <summary>Show bundle counts on the right.</summary>
        public bool Bundles { get; }
        /// <summary>Show spiral callouts.</summary>
        public bool SpiralLeader { get; }
        /// <summary>Show ring callouts or the ring table.</summary>
        public bool RingLeader { get; }
    }
}
