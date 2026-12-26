using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml;
using System.Xml.Linq;

namespace mbi.project.file
{
    /// <summary>A file that is not read, with the reason for the user. It never leaves this assembly.</summary>
    internal sealed class FileRefusedException : Exception
    {
        internal FileRefusedException(FileOutcome outcome, string reason) : base(reason) => Outcome = outcome;

        internal FileOutcome Outcome { get; }

        internal static FileRefusedException Damaged(string what) =>
            new FileRefusedException(FileOutcome.Damaged, "The file is damaged: " + what + ". Excel may be able to repair it: open it there and save it.");
    }

    /// <summary>
    /// The parts of a workbook's zip file, each read within a limit and with no document type, since a file can come from outside.
    /// Names are matched as the format says: ignoring case, and by an element's local name, so that a Strict file reads as a
    /// Transitional one does.
    /// </summary>
    internal sealed class WorkbookPackage : IDisposable
    {
        // The limits are this design's own (#1956). The largest of RebarX's 21 cases unpacks to 57 KB, all its parts
        // together. Excel may be 32-bit, so a sheet and the shared strings, which can grow, are read element by element.
        internal const long WholePartLimit = 8L * 1024 * 1024;
        internal const long StreamedPartLimit = 256L * 1024 * 1024;

        private static readonly XmlReaderSettings Settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, CloseInput = true };

        private readonly ZipArchive _zip;
        private readonly Dictionary<string, ZipArchiveEntry> _parts = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);

        private readonly long _wholeLimit, _streamedLimit;

        internal WorkbookPackage(Stream stream, long wholeLimit = WholePartLimit, long streamedLimit = StreamedPartLimit)
        {
            _wholeLimit = wholeLimit;
            _streamedLimit = streamedLimit;
            _zip = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
            foreach (ZipArchiveEntry entry in _zip.Entries)
            {
                string name = Unescaped(entry.FullName.Replace('\\', '/').TrimStart('/'));
                if (!_parts.ContainsKey(name)) _parts.Add(name, entry);
            }
        }

        /// <summary>The part read last, for the reason when it turns out to be broken.</summary>
        internal string Current { get; private set; }

        public void Dispose() => _zip.Dispose();

        /// <summary>A small part, whole.</summary>
        internal XElement Load(string part)
        {
            using (XmlReader reader = Open(part, _wholeLimit)) return XDocument.Load(reader).Root;
        }

        /// <summary>The elements of this name straight under the part's first element named <paramref name="parent"/>, one at a time.</summary>
        internal IEnumerable<XElement> Stream(string part, string parent, string name)
        {
            using (XmlReader reader = Open(part, _streamedLimit))
            {
                int depth = -1;
                reader.Read();
                while (!reader.EOF)
                {
                    bool element = reader.NodeType == XmlNodeType.Element;
                    if (depth < 0)
                    {
                        if (element && reader.LocalName == parent)
                        {
                            if (reader.IsEmptyElement) yield break;
                            depth = reader.Depth;
                        }
                    }
                    else if (reader.Depth == depth)
                    {
                        yield break;
                    }
                    else if (element && reader.Depth == depth + 1 && reader.LocalName == name)
                    {
                        // It leaves the reader on what follows the element.
                        yield return (XElement)XNode.ReadFrom(reader);
                        continue;
                    }
                    reader.Read();
                }
            }
        }

        /// <summary>What a part links to inside the file, by the last word of each link's type. The package's own links are those of an empty name.</summary>
        internal IReadOnlyList<(string Id, string Type, string Target)> Links(string part)
        {
            int slash = part.LastIndexOf('/');
            string links = part.Substring(0, slash + 1) + "_rels/" + part.Substring(slash + 1) + ".rels";
            if (!_parts.ContainsKey(links)) return new (string, string, string)[0];
            return Children(Load(links), "Relationship").Where(r => Attribute(r, "TargetMode") != "External" && Attribute(r, "Target") != null)
                .Select(r => (Attribute(r, "Id"), (Attribute(r, "Type") ?? "").Split('/').Last(), Resolve(part, Attribute(r, "Target")))).ToList();
        }

        internal static IEnumerable<XElement> Children(XElement parent, string name) =>
            parent == null ? Enumerable.Empty<XElement>() : parent.Elements().Where(e => e.Name.LocalName == name);

        internal static XElement Child(XElement parent, string name) => Children(parent, name).FirstOrDefault();

        /// <summary>An attribute with no prefix, or null.</summary>
        internal static string Attribute(XElement element, string name) => element.Attribute(name)?.Value;

        private XmlReader Open(string part, long limit)
        {
            Current = part;
            ZipArchiveEntry entry;
            if (!_parts.TryGetValue(part, out entry)) throw FileRefusedException.Damaged("its part '" + part + "' is missing");
            return XmlReader.Create(new LimitedStream(entry.Open(), limit, part), Settings);
        }

        private static string Resolve(string from, string target)
        {
            if (target.StartsWith("/", StringComparison.Ordinal)) return Unescaped(target.Substring(1));
            List<string> path = from.Split('/').ToList();
            path.RemoveAt(path.Count - 1);
            foreach (string step in target.Split('/'))
            {
                if (step == ".") continue;
                if (step != "..") path.Add(step);
                else if (path.Count > 0) path.RemoveAt(path.Count - 1);
                else throw FileRefusedException.Damaged("its part '" + from + "' links outside the file");
            }
            return Unescaped(string.Join("/", path));
        }

        private static string Unescaped(string name) => name.IndexOf('%') < 0 ? name : Uri.UnescapeDataString(name);

        // Counts what a part unpacks to, since the size a zip file states can be false.
        private sealed class LimitedStream : Stream
        {
            private readonly Stream _inner;
            private readonly string _part;
            private long _left;

            internal LimitedStream(Stream inner, long limit, string part)
            {
                _inner = inner;
                _left = limit;
                _part = part;
            }

            public override bool CanRead => true;

            public override bool CanSeek => false;

            public override bool CanWrite => false;

            public override long Length => throw new NotSupportedException();

            public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

            public override int Read(byte[] buffer, int offset, int count)
            {
                int read = _inner.Read(buffer, offset, count);
                _left -= read;
                if (_left < 0) throw new FileRefusedException(FileOutcome.TooLarge, "The file is too large to be a project: its part '" + _part + "' does not fit.");
                return read;
            }

            public override void Flush() { }

            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

            public override void SetLength(long value) => throw new NotSupportedException();

            public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

            protected override void Dispose(bool disposing)
            {
                if (disposing) _inner.Dispose();
                base.Dispose(disposing);
            }
        }
    }
}
