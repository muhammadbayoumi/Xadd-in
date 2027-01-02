using System;
using System.Collections.Generic;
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

        /// <summary>
        /// Puts a document in place of those a workbook has. The new one is added before the old are deleted, and taken out again if one of
        /// them stays, so a refusal never leaves the workbook without a document.
        /// </summary>
        /// <param name="old">The documents it has.</param>
        /// <param name="add">Adds the new one and gives it, or null for none.</param>
        /// <param name="delete">Deletes one.</param>
        public static void Replace<T>(IReadOnlyList<T> old, Func<T> add, Action<T> delete) where T : class
        {
            T added = add?.Invoke();
            try
            {
                foreach (T one in old) delete(one);
            }
            catch
            {
                if (added != null) delete(added);
                throw;
            }
        }

        /// <summary>The document without its XML declaration, whose encoding need not be that of the file it is written to.</summary>
        public static string WithoutDeclaration(string text)
        {
            if (text == null || !text.StartsWith("<?xml ", StringComparison.Ordinal)) return text;
            int end = text.IndexOf("?>", StringComparison.Ordinal);
            return end < 0 ? text : text.Substring(end + 2).TrimStart();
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
