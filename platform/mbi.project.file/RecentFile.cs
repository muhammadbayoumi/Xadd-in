using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;
using mbi.platform.modules;
using mbi.platform.projects;

namespace mbi.project.file
{
    /// <summary>Keeps a user's list of recently used project files on the disk as UTF-8 XML.</summary>
    public sealed class RecentFile : IRecentFile
    {
        private const int MaxBytes = 1024 * 1024;
        private const string UnreadableWarning = "The list of recent projects could not be read, so it begins anew.";

        private static readonly int[] Pauses = { 50, 100, 200, 400, 750 };
        private static readonly XmlReaderSettings ReadSettings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, CloseInput = true };
        private static readonly XmlWriterSettings WriteSettings = new XmlWriterSettings { Encoding = new UTF8Encoding(false) };

        private readonly string _folder;
        private readonly string _list;
        private readonly string _lock;
        private readonly string _fresh;
        private readonly string _old;
        private readonly IModuleLog _log;
        private readonly IProjectDisk _disk;

        // One change of this object at a time. Many at once, such as of all the open workbooks, would use up each other's tries at the lock.
        private readonly SemaphoreSlim _turn = new SemaphoreSlim(1, 1);

        /// <summary>The list in this folder, which is made at the first change.</summary>
        /// <param name="folder">The add-in's own local folder for the list, with its whole path.</param>
        /// <param name="log">Where an unreadable list or a failed disk call is recorded.</param>
        /// <exception cref="ArgumentException"><paramref name="folder"/> is no whole path.</exception>
        /// <exception cref="ArgumentNullException"><paramref name="log"/> is null.</exception>
        public RecentFile(string folder, IModuleLog log) : this(folder, log, WindowsDisk.Instance) { }

        // Tests can supply a disk that fails on demand.
        internal RecentFile(string folder, IModuleLog log, IProjectDisk disk)
        {
            if (string.IsNullOrWhiteSpace(folder) || !Path.IsPathRooted(folder)) throw new ArgumentException("A folder with its whole path.", nameof(folder));
            _folder = folder;
            _list = Path.Combine(folder, "recent.xml");
            _lock = Path.Combine(folder, "recent.lock");
            _fresh = Path.Combine(folder, "recent.new");
            _old = Path.Combine(folder, "recent.old");
            _log = log ?? throw new ArgumentNullException(nameof(log));
            _disk = disk ?? throw new ArgumentNullException(nameof(disk));
        }

        /// <inheritdoc/>
        public Task<IReadOnlyList<RecentProject>> ReadAsync() => Task.Run(() => ReadCoreAsync());

        /// <inheritdoc/>
        public Task<IReadOnlyList<RecentProject>> ChangeAsync(Func<IReadOnlyList<RecentProject>, IReadOnlyList<RecentProject>> change)
        {
            if (change == null) throw new ArgumentNullException(nameof(change));
            return Task.Run(async () =>
            {
                await _turn.WaitAsync().ConfigureAwait(false);
                try { return await ChangeCoreAsync(change).ConfigureAwait(false); }
                finally { _turn.Release(); }
            });
        }

        private async Task<IReadOnlyList<RecentProject>> ReadCoreAsync()
        {
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    bool corrupt;
                    IReadOnlyList<RecentProject> list = ReadList(out corrupt);
                    if (corrupt) _log.Warning(UnreadableWarning);
                    return list;
                }
                catch (Exception error) when (DiskErrors.IsOfTheDisk(error))
                {
                    if (attempt == Pauses.Length)
                    {
                        _log.Warning("The list of recent projects could not be read: " + error.GetType().Name);
                        return null;
                    }
                }
                await _disk.Pause(Pauses[attempt]).ConfigureAwait(false);
            }
        }

        private async Task<IReadOnlyList<RecentProject>> ChangeCoreAsync(Func<IReadOnlyList<RecentProject>, IReadOnlyList<RecentProject>> change)
        {
            for (int attempt = 0; ; attempt++)
            {
                bool inChange = false;
                try
                {
                    Directory.CreateDirectory(_folder);
                    bool corrupt;
                    IReadOnlyList<RecentProject> kept;
                    using (new FileStream(_lock, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
                    {
                        IReadOnlyList<RecentProject> current = ReadList(out corrupt);
                        inChange = true;
                        IReadOnlyList<RecentProject> next = change(current) ?? throw new InvalidOperationException("The change gave no list.");
                        inChange = false;
                        kept = next.Where(CanWrite).ToList().AsReadOnly();
                        Write(kept);
                    }
                    if (corrupt) _log.Warning(UnreadableWarning);
                    return kept;
                }
                catch (Exception error) when (!inChange && DiskErrors.IsOfTheDisk(error))
                {
                    if (attempt == Pauses.Length)
                    {
                        _log.Warning("The list of recent projects could not be saved: " + error.GetType().Name);
                        return null;
                    }
                }
                await _disk.Pause(Pauses[attempt]).ConfigureAwait(false);
            }
        }

        private IReadOnlyList<RecentProject> ReadList(out bool corrupt)
        {
            corrupt = false;
            byte[] bytes = null;
            bool isFound = false;

            // While another program puts a new list in place, and after one that stopped half way, the list has the backup's name for a moment.
            // So both names are looked at, a few times.
            for (int look = 0; look < 10 && !isFound; look++)
            {
                string path = look % 2 == 0 ? _list : _old;
                if (!_disk.Exists(path)) continue;
                try
                {
                    bytes = _disk.Read(path, MaxBytes);
                    isFound = true;
                }
                catch (Exception error) when (error is FileNotFoundException || error is DirectoryNotFoundException) { }
            }
            if (!isFound) return Array.Empty<RecentProject>();
            if (bytes == null)
            {
                corrupt = true;
                return Array.Empty<RecentProject>();
            }
            IReadOnlyList<RecentProject> parsed = Parse(bytes);
            if (parsed != null) return parsed;
            corrupt = true;
            return Array.Empty<RecentProject>();
        }

        private void Write(IReadOnlyList<RecentProject> rows)
        {
            byte[] bytes = Serialize(rows);
            try
            {
                if (_disk.Exists(_fresh)) _disk.Delete(_fresh);
                _disk.WriteNew(_fresh, bytes, () => { });
                if (_disk.Exists(_list)) _disk.Replace(_fresh, _list, _old);
                else _disk.Move(_fresh, _list);
            }
            catch (Exception error) when (DiskErrors.IsOfTheDisk(error))
            {
                TryDelete(_fresh);
                throw;
            }
            TryDelete(_old);
        }

        private void TryDelete(string path)
        {
            try
            {
                if (_disk.Exists(path)) _disk.Delete(path);
            }
            catch (Exception error) when (DiskErrors.IsOfTheDisk(error))
            {
            }
        }

        private static IReadOnlyList<RecentProject> Parse(byte[] bytes)
        {
            XDocument document;
            try
            {
                using (var stream = new MemoryStream(bytes, false))
                using (XmlReader reader = XmlReader.Create(stream, ReadSettings))
                    document = XDocument.Load(reader);
            }
            catch (Exception error) when (error is XmlException || error is DecoderFallbackException)
            {
                return null;
            }

            XElement root = document.Root;
            if (root == null || root.Name != "recent") return null;

            var rows = new List<RecentProject>();
            foreach (XElement item in root.Elements("project"))
            {
                string product = (string)item.Attribute("product");
                string path = (string)item.Attribute("path");
                string used = (string)item.Attribute("used");
                DateTimeOffset usedAt;
                if (string.IsNullOrWhiteSpace(product)
                    || string.IsNullOrWhiteSpace(path)
                    || string.IsNullOrWhiteSpace(used)
                    || !DateTimeOffset.TryParse(used, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out usedAt))
                    continue;
                rows.Add(new RecentProject(product, path, usedAt));
            }
            return rows.AsReadOnly();
        }

        private static byte[] Serialize(IReadOnlyList<RecentProject> rows)
        {
            using (var buffer = new MemoryStream())
            {
                using (XmlWriter writer = XmlWriter.Create(buffer, WriteSettings))
                {
                    writer.WriteStartDocument();
                    writer.WriteStartElement("recent");
                    foreach (RecentProject row in rows)
                    {
                        writer.WriteStartElement("project");
                        writer.WriteAttributeString("product", row.Product);
                        writer.WriteAttributeString("path", row.Path);
                        writer.WriteAttributeString("used", row.UsedAt.ToString("o", CultureInfo.InvariantCulture));
                        writer.WriteEndElement();
                    }
                    writer.WriteEndElement();
                    writer.WriteEndDocument();
                }
                return buffer.ToArray();
            }
        }

        private static bool CanWrite(RecentProject row) => row != null && IsXmlText(row.Product) && IsXmlText(row.Path);

        private static bool IsXmlText(string text)
        {
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (char.IsHighSurrogate(c))
                {
                    if (i + 1 >= text.Length || !char.IsLowSurrogate(text[i + 1])) return false;
                    i++;
                    continue;
                }
                if (!XmlConvert.IsXmlChar(c)) return false;
            }
            return true;
        }
    }
}
