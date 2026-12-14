// ModuleFailureDialog.cs: which dialog a module failure shows, and which cause it names (design 2.4.4; #180 rows 37, 41, 42). PURE, so it is file-linked into UI.Tests.

namespace mbiXaddin.Core.Modules
{
    /// <summary>Which dialog a reported module failure shows: none, the failure for the session (#180 row 41), or a failed open (#180 row 42).</summary>
    public enum ModuleFailureDialogKind { None, StartFailed, OpenFailed }

    /// <summary>The cause the failure for the session names (#180 row 41): some of the module's files are missing or damaged, its files are of another version, or any other cause, which names none.</summary>
    public enum ModuleStartFailureCause { Other, FilesMissingOrDamaged, FilesOfAnotherVersion }
}
