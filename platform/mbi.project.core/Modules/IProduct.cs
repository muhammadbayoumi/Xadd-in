using System;
using System.Threading;
using System.Threading.Tasks;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.projects;
using mbi.platform.validation;

namespace mbi.platform.modules
{
    /// <summary>
    /// A product with no window: what it is, and what it makes of an open project (#1956, section 5).
    /// </summary>
    public interface IProduct
    {
        /// <summary>Its id, such as "rebarx".</summary>
        string Id { get; }

        /// <summary>Its name, as the user reads it.</summary>
        string Name { get; }

        /// <summary>The name of its icon.</summary>
        string Glyph { get; }

        /// <summary>What its calculation makes of a project, as a sentence names it: "the bar schedule". Null for a product that makes nothing.</summary>
        string ResultsName { get; }

        /// <summary>Its tables, the rows they start with, the columns that name another table's rows, and its file's version; null for a product that keeps no projects.</summary>
        ProjectFormat Format { get; }

        /// <summary>The section a table's own findings count in, such as the page that shows it; null for none.</summary>
        string SectionOf(string tableId);

        /// <summary>Its checks and calculations for one open project. A project of a file is made on a background thread.</summary>
        IProductProject Open(IProject project, IModuleLog log);
    }

    /// <summary>One open project, on any host: never a workbook, and never "the active one".</summary>
    public interface IProject
    {
        /// <summary>Its key, the same while it is open.</summary>
        string Key { get; }

        /// <summary>Its name, which a sheet's file takes too.</summary>
        string Name { get; }

        /// <summary>Its tables in memory: reading, editing, Undo, and a signal after every change.</summary>
        EditService Edits { get; }

        /// <summary>The hash its fingerprints are made with.</summary>
        IContentHasher Hasher { get; }

        /// <summary>The latest findings of its checks. The result of an older check never replaces them.</summary>
        IFindingsView Findings { get; }

        /// <summary>
        /// Runs the checks now, on the tables as they are, with no wait: as the row being typed changes, and for Check again. Every
        /// change of the tables runs them by itself.
        /// </summary>
        void Check();

        /// <summary>Why it cannot change now, or null while it can.</summary>
        string ReadOnlyReason { get; }

        /// <summary>The last calculation and its input fingerprint, or null before the first calculation.</summary>
        ProjectFileResults Results { get; }

        /// <summary>A result table as last written, such as the bar schedule.</summary>
        ReadResult ReadResults(TableSchema schema);

        /// <summary>Keeps the results worked out from the tables with this fingerprint.</summary>
        ResultSheetsWrite WriteResults(ResultSheetSet results, string inputFingerprint);
    }

    /// <summary>What a product does with one open project. It holds no window, so it runs on any thread.</summary>
    public interface IProductProject : IDisposable
    {
        /// <summary>The product's checks over a snapshot of the tables. Pure: no window, no host.</summary>
        Task<FindingSet> ValidateAsync(WorkbookSnapshot snapshot, CancellationToken cancellation);

        /// <summary>Works out the results and gives them to the project. Null, or why there is none.</summary>
        string Calculate();
    }
}
