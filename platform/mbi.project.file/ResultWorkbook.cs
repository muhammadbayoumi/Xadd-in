using System;
using System.Collections.Generic;
using mbi.platform.projects;

namespace mbi.project.file
{
    /// <summary>Writes the result sheets and printed forms of a calculation without Excel.</summary>
    public sealed class ResultWorkbook : IResultWorkbook
    {
        /// <summary>Returns a workbook with the same result layout as a project file and no project properties.</summary>
        public byte[] Write(ProjectFileResults results)
        {
            if (results == null) throw new ArgumentNullException(nameof(results));
            var sheets = new List<SheetToWrite>();
            string refusal = ProjectFileWriter.AddResults(sheets, results);
            if (refusal != null) throw new ArgumentException(refusal, nameof(results));
            return WorkbookWriter.Write(sheets, Array.Empty<KeyValuePair<string, object>>(), date1904: false);
        }
    }
}
