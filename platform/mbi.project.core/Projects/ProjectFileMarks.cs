namespace mbi.platform.projects
{
    /// <summary>The names of a project's own marks in its file, which are custom properties of the workbook. A spreadsheet program that has the file open keeps them there too.</summary>
    public static class ProjectFileMarks
    {
        /// <summary>The version of the file's form, a whole number.</summary>
        public static string Version(ProjectFormat format) => format.Product + ".FileFormat";

        /// <summary>The questions that are still open, as text (<see cref="ProjectFileContent.OpenQuestions"/>).</summary>
        public static string Questions(ProjectFormat format) => format.Product + ".OpenQuestions";
    }
}
