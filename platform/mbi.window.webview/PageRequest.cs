using System;
using System.IO;
using mbi.window.web;

namespace mbi.window.webview
{
    /// <summary>What the window answers when its page asks for an address: a file of the page, or 404.</summary>
    internal sealed class PageRequest
    {
        /// <summary>Where the page starts. The name .invalid belongs to nobody, so nothing is ever asked of the internet.</summary>
        public const string Start = "https://mbi-window.invalid/index.html";

        /// <summary>The page's policy, the same as in its index.html: it loads its own files and nothing else.</summary>
        public const string Policy = "default-src 'none'; script-src 'self'; style-src 'self'; img-src 'self' data:";

        private PageRequest(int status, string reason, string headers, Stream body)
        {
            Status = status;
            Reason = reason;
            Headers = headers;
            Body = body;
        }

        /// <summary>200, or 404 where the page has no such file.</summary>
        public int Status { get; }

        /// <summary>The words beside the status.</summary>
        public string Reason { get; }

        /// <summary>The headers, one to a line.</summary>
        public string Headers { get; }

        /// <summary>The file, or null.</summary>
        public Stream Body { get; }

        /// <summary>Whether an address is the page's own: the scheme, the host and the port of <see cref="Start"/>, and no user name.</summary>
        public static bool Allows(string address)
        {
            return Uri.TryCreate(address, UriKind.Absolute, out Uri uri)
                && uri.GetLeftPart(UriPartial.Authority) == new Uri(Start).GetLeftPart(UriPartial.Authority);
        }

        /// <summary>The answer for an address.</summary>
        public static PageRequest Answer(string address)
        {
            string path = Allows(address) ? new Uri(address).AbsolutePath.Substring(1) : "";
            Stream body = PageFiles.Open(path);
            if (body == null) return new PageRequest(404, "Not Found", "", null);
            return new PageRequest(200, "OK", string.Join("\r\n",
                "Content-Type: " + PageFiles.ContentType(path),
                "Content-Security-Policy: " + Policy,
                "X-Content-Type-Options: nosniff",
                "Cache-Control: no-store"), body);
        }
    }
}
