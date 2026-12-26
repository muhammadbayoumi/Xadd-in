using System;
using System.IO;
using System.Reflection;

namespace mbi.window.web
{
    /// <summary>The page's files, embedded under their paths in the page.</summary>
    public static class PageFiles
    {
        /// <summary>
        /// Opens a path such as <c>deep/a.js</c>, or returns null when the page has no such file.
        /// The caller closes the stream.
        /// </summary>
        public static Stream Open(string path) => Open(typeof(PageFiles).Assembly, path);

        internal static Stream Open(Assembly assembly, string path)
        {
            if (path == null) throw new ArgumentNullException(nameof(path));
            return assembly.GetManifestResourceStream("page/" + path);
        }

        /// <summary>The content type for a path in the page, with unknown extensions treated as binary.</summary>
        public static string ContentType(string path)
        {
            if (path == null) throw new ArgumentNullException(nameof(path));
            if (path.EndsWith(".html", StringComparison.Ordinal)) return "text/html; charset=utf-8";
            if (path.EndsWith(".js", StringComparison.Ordinal)) return "text/javascript; charset=utf-8";
            if (path.EndsWith(".css", StringComparison.Ordinal)) return "text/css; charset=utf-8";
            return "application/octet-stream";
        }
    }
}
