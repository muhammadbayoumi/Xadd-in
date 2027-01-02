using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using mbi.platform.projects;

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
        private readonly Dictionary<string, (ZipArchiveEntry Entry, uint Checksum)> _parts = new Dictionary<string, (ZipArchiveEntry, uint)>(StringComparer.OrdinalIgnoreCase);

        private readonly long _wholeLimit, _streamedLimit;

        internal WorkbookPackage(byte[] file, long wholeLimit = WholePartLimit, long streamedLimit = StreamedPartLimit)
        {
            _wholeLimit = wholeLimit;
            _streamedLimit = streamedLimit;
            _zip = new ZipArchive(new MemoryStream(file, false), ZipArchiveMode.Read);
            uint[] checksums = Checksums(file, _zip.Entries.Count);
            for (int i = 0; i < checksums.Length; i++)
            {
                string name = Unescaped(_zip.Entries[i].FullName.Replace('\\', '/').TrimStart('/'));
                if (!_parts.ContainsKey(name)) _parts.Add(name, (_zip.Entries[i], checksums[i]));
            }
        }

        /// <summary>The part read last, for the reason when it turns out to be broken.</summary>
        internal string Current { get; private set; }

        public void Dispose() => _zip.Dispose();

        /// <summary>A small part, whole.</summary>
        internal XElement Load(string part)
        {
            PartStream stream;
            using (XmlReader reader = Open(part, _wholeLimit, out stream))
            {
                XElement root = XDocument.Load(reader).Root;
                stream.Finish();
                return root;
            }
        }

        /// <summary>The elements of this name straight under the part's first element named <paramref name="parent"/>, one at a time.</summary>
        internal IEnumerable<XElement> Stream(string part, string parent, string name)
        {
            PartStream stream;
            using (XmlReader reader = Open(part, _streamedLimit, out stream))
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
                            if (reader.IsEmptyElement) break;
                            depth = reader.Depth;
                        }
                    }
                    else if (reader.Depth == depth)
                    {
                        break;
                    }
                    else if (element && reader.Depth == depth + 1 && reader.LocalName == name)
                    {
                        // It leaves the reader on what follows the element.
                        yield return (XElement)XNode.ReadFrom(reader);
                        continue;
                    }
                    reader.Read();
                }
                stream.Finish();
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

        // Preserve unknown versions verbatim. Null means another program's part, whatever its state. Empty means ours, unsafe to overwrite.
        internal string ProductData(string part)
        {
            using (var bytes = new MemoryStream())
            {
                try
                {
                    if (_parts.TryGetValue(part, out var found))
                    {
                        using (var stream = new PartStream(found.Entry.Open(), _streamedLimit, found.Checksum, part))
                        {
                            stream.CopyTo(bytes);
                            stream.Finish();
                        }
                        bytes.Position = 0;
                        using (var reader = new StreamReader(bytes, new UTF8Encoding(false, true), true, 4096, true))
                        {
                            string text = reader.ReadToEnd();
                            return IsProjectData(text) ? ProjectDocument.WithoutDeclaration(text) : null;
                        }
                    }
                }
                catch (Exception e) when (IsDamage(e)) { }
                return Names(bytes) || SaysOurs(part) ? string.Empty : null;
            }
        }

        private static bool IsDamage(Exception e) => e is FileRefusedException || e is InvalidDataException || e is IOException ||
                                                     e is XmlException || e is DecoderFallbackException;

        // Our namespace is ASCII, so it is found in what could be read, in UTF-16 too once its zeros are out.
        private static bool Names(MemoryStream bytes)
        {
            string wanted = ProjectDocument.Namespace;
            int at = 0;
            bytes.Position = 0;
            for (int b = bytes.ReadByte(); b >= 0 && at < wanted.Length; b = bytes.ReadByte())
                if (b != 0) at = b == wanted[at] ? at + 1 : b == wanted[0] ? 1 : 0;
            return at == wanted.Length;
        }

        // Excel writes each part's namespaces beside it, in its itemProps.
        private bool SaysOurs(string part)
        {
            try
            {
                return Links(part).Where(l => l.Type == "customXmlProps").Any(l => Load(l.Target).Descendants()
                    .Any(e => e.Name.LocalName == "schemaRef" && e.Attributes().Any(a => a.Name.LocalName == "uri" && a.Value == ProjectDocument.Namespace)));
            }
            catch (Exception e) when (IsDamage(e)) { return false; }
        }

        internal static bool CanWrite(string text)
        {
            try { return IsProjectData(text); }
            catch (XmlException) { return false; }
        }

        private static bool IsProjectData(string text)
        {
            using (var xml = XmlReader.Create(new StringReader(text), Settings))
            {
                xml.MoveToContent();
                bool ours = xml.NamespaceURI == ProjectDocument.Namespace;
                while (xml.Read()) { }
                return ours;
            }
        }

        private XmlReader Open(string part, long limit, out PartStream stream)
        {
            Current = part;
            (ZipArchiveEntry Entry, uint Checksum) found;
            if (!_parts.TryGetValue(part, out found)) throw FileRefusedException.Damaged("its part '" + part + "' is missing");
            stream = new PartStream(found.Entry.Open(), limit, found.Checksum, part);
            return XmlReader.Create(stream, Settings);
        }

        // The checksum of each part, from the zip file's directory, in its order, which is ZipArchive's too. .NET reads a part whose
        // checksum is wrong and says nothing, and .NET Framework does not give the checksum either. A part's name stands in the directory and
        // again before the part. Where the two differ the file is damaged, and its part would only seem to be missing.
        private static uint[] Checksums(byte[] file, int count)
        {
            const uint EndRecord = 0x06054B50, LargeLocator = 0x07064B50, Entry = 0x02014B50, Large = 0xFFFFFFFF;
            int end = file.Length - 22;
            while (BitConverter.ToUInt32(file, end) != EndRecord) end--;
            long at = BitConverter.ToUInt32(file, end + 16);
            // A file written in the large form says where its directory is in a record of its own.
            if (end >= 20 && BitConverter.ToUInt32(file, end - 20) == LargeLocator) at = BitConverter.ToInt64(file, checked((int)BitConverter.ToInt64(file, end - 12)) + 48);

            var checksums = new uint[count];
            for (int i = 0; i < count; i++)
            {
                int entry = checked((int)at);
                if (BitConverter.ToUInt32(file, entry) != Entry) throw new InvalidDataException();
                checksums[i] = BitConverter.ToUInt32(file, entry + 16);
                int name = BitConverter.ToUInt16(file, entry + 28);
                uint part = BitConverter.ToUInt32(file, entry + 42);
                if (part != Large && (BitConverter.ToUInt16(file, checked((int)part) + 26) != name || !new ArraySegment<byte>(file, entry + 46, name).SequenceEqual(new ArraySegment<byte>(file, (int)part + 30, name))))
                    throw FileRefusedException.Damaged("the name of one of its parts is not as it was saved");
                at += 46 + name + BitConverter.ToUInt16(file, entry + 30) + BitConverter.ToUInt16(file, entry + 32);
            }
            return checksums;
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

        // A part as it unpacks: counted, since the size a zip file states can be false, and summed, to know it for what was saved.
        private sealed class PartStream : Stream
        {
            private static readonly uint[] Table = Enumerable.Range(0, 256).Select(n =>
            {
                uint sum = (uint)n;
                for (int bit = 0; bit < 8; bit++) sum = (sum & 1) == 0 ? sum >> 1 : 0xEDB88320 ^ (sum >> 1);
                return sum;
            }).ToArray();

            private readonly Stream _inner;
            private readonly string _part;
            private readonly uint _expected;
            private long _left;
            private uint _sum = uint.MaxValue;

            internal PartStream(Stream inner, long limit, uint expected, string part)
            {
                _inner = inner;
                _left = limit;
                _expected = expected;
                _part = part;
            }

            /// <summary>Reads what is left of the part, and refuses the file when the whole of it is not what was saved.</summary>
            internal void Finish()
            {
                var rest = new byte[4096];
                while (Read(rest, 0, rest.Length) > 0) { }
                if (~_sum != _expected) throw FileRefusedException.Damaged("its part '" + _part + "' is not as it was saved");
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
                for (int i = offset; i < offset + read; i++) _sum = Table[(_sum ^ buffer[i]) & 0xFF] ^ (_sum >> 8);
                if (_left < 0) throw new FileRefusedException(FileOutcome.TooLarge, "The file is too large to be a project: its part '" + _part + "' is past the limit. Keep the project in a workbook of its own.");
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
