using ACadSharp;

namespace mbi.cad
{
    /// <summary>
    /// The CAD format of a drawn sheet (#1106, Q4): the DWG and DXF version the writer targets, and a new, empty
    /// drawing at that version. The files are written and read through ACadSharp, which lives in this assembly alone:
    /// mbi.platform stays free of packages (design 2.3.1, guard G7).
    /// </summary>
    public static class CadFormat
    {
        /// <summary>The DWG and DXF version the writer targets (#1106, Q4): AC1032.</summary>
        public static ACadVersion Version => ACadVersion.AC1032;

        /// <summary>A new, empty drawing at <see cref="Version"/>.</summary>
        public static CadDocument NewDocument() => new CadDocument(Version);
    }
}
