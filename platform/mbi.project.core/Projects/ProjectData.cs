using System;
using System.Xml;
using System.Xml.Linq;
using mbi.platform.editing;

namespace mbi.platform.projects
{
    /// <summary>Optional non-tabular product data, shared by the file and the open workbook.</summary>
    public interface IProjectData
    {
        /// <summary>The product document, null for none, or empty for an unreadable document.</summary>
        string ProjectData { get; }

        /// <summary>Raised on replacement, undo, redo or an incoming change.</summary>
        event Action DataChanged;

        /// <summary>Replace the document in one undo step.</summary>
        EditTicket ReplaceData(string description, string data);
    }

    /// <summary>Workbook access to the optional product document.</summary>
    public interface IBookData
    {
        /// <summary>Read the document, or null if absent.</summary>
        WriteResult ReadData(out string data);

        /// <summary>Replace the document or remove it for null.</summary>
        /// <param name="data">The document.</param>
        /// <param name="name">What it holds, for a refusal's words (<see cref="ProjectFormat.DataName"/>).</param>
        WriteResult WriteData(string data, string name);
    }

    /// <summary>Identity of the product document across package and host saves.</summary>
    public static class ProjectDocument
    {
        /// <summary>Namespace reserved for a project's product document.</summary>
        public const string Namespace = "urn:mbi:project";

        /// <summary>Replace duplicate workbook documents, deleting from the last one-based index first.</summary>
        public static void ReplaceDuplicates(int count, Action<int> remove, Action<string> add, string replacement)
        {
            for (int i = count; i > 0; i--) remove(i);
            if (replacement != null) add(replacement);
        }

        // Excel can reserialize a document on opening it. Keep the original text if only its spelling changed.
        internal static bool Same(string left, string right)
        {
            if (left == right) return true;
            if (string.IsNullOrEmpty(left) || string.IsNullOrEmpty(right) ||
                left.Contains("<!DOCTYPE") || right.Contains("<!DOCTYPE")) return false;
            try
            {
                return XNode.DeepEquals(XElement.Parse(left, LoadOptions.PreserveWhitespace),
                                        XElement.Parse(right, LoadOptions.PreserveWhitespace));
            }
            catch (XmlException) { return false; }
        }

        /// <summary>Reason a damaged document must not be overwritten.</summary>
        /// <param name="name">What the document holds, in the plural (<see cref="ProjectFormat.DataName"/>).</param>
        public static string Damaged(string name) => "The " + name + " in this project cannot be read, and saving would lose them. Restore a good copy first.";
    }
}
