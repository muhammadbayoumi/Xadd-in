using System;

namespace mbi.platform.projects
{
    /// <summary>Writes a workbook of results and printed forms without the project's input tables.</summary>
    public interface IResultWorkbook
    {
        /// <summary>Returns the .xlsx bytes, with result sheets first and printed forms after them.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="results"/> is null.</exception>
        /// <exception cref="ArgumentException">The sheets cannot be written together.</exception>
        byte[] Write(ProjectFileResults results);
    }
}
