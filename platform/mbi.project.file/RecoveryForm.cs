using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using mbi.platform.editing;
using mbi.platform.projects;

namespace mbi.project.file
{
    /// <summary>
    /// How a copy of unsaved work stands in its file (#1956, section 4.4). It is no .xlsx: that form refuses a text over 32,767 characters and gives
    /// blank and repeated headers other names, and a copy keeps every cell as it is, or it would be missing just when it is needed. The file begins
    /// with a mark, the form's version and the hash of the rest, so one that was written in part, or by a newer version, is told from a whole one.
    /// </summary>
    internal static class RecoveryForm
    {
        private const int Version = 2, HashLength = 32;
        private static readonly byte[] Mark = Encoding.ASCII.GetBytes("mbi copy");

        internal static byte[] Write(RecoveryCopy copy)
        {
            bool hasData = copy.Content.ProjectData != null || copy.Version?.Content.ProjectData != null;
            byte[] body;
            using (var memory = new MemoryStream())
            {
                using (var zip = new GZipStream(memory, CompressionLevel.Fastest, true))
                using (var to = new Writer(new BufferedStream(zip, 65536))) to.Copy(copy, hasData);
                body = memory.ToArray();
            }
            using (var file = new MemoryStream())
            using (var sha = SHA256.Create())
            {
                file.Write(Mark, 0, Mark.Length);
                file.Write(BitConverter.GetBytes(hasData ? Version : 1), 0, 4);
                file.Write(sha.ComputeHash(body), 0, HashLength);
                file.Write(body, 0, body.Length);
                return file.ToArray();
            }
        }

        /// <summary>What stands after a copy that was let go while another program held it: there is none any more.</summary>
        internal static readonly byte[] Gone = Encoding.ASCII.GetBytes("mbi gone");

        /// <summary>Whether it says that the copies before it were let go.</summary>
        internal static bool IsGone(byte[] file) => file.SequenceEqual(Gone);

        /// <summary>Whether a newer version than this one wrote these bytes.</summary>
        internal static bool IsNewer(byte[] file) => file.Length >= Mark.Length + 4 && file.Take(Mark.Length).SequenceEqual(Mark) && BitConverter.ToInt32(file, Mark.Length) > Version;

        /// <summary>The copy, or null where the bytes are none this version can read.</summary>
        internal static RecoveryCopy Read(byte[] file)
        {
            int start = Mark.Length + 4 + HashLength;
            if (file.Length < start || !file.Take(Mark.Length).SequenceEqual(Mark) || BitConverter.ToInt32(file, Mark.Length) < 1 || IsNewer(file)) return null;
            using (var sha = SHA256.Create())
                if (!sha.ComputeHash(file, start, file.Length - start).SequenceEqual(file.Skip(Mark.Length + 4).Take(HashLength))) return null;
            using (var zip = new GZipStream(new MemoryStream(file, start, file.Length - start), CompressionMode.Decompress))
            using (var from = new Reader(new BufferedStream(zip, 65536))) return from.Copy(BitConverter.ToInt32(file, Mark.Length) == Version);
        }

        // Every text goes letter by letter, since an encoding puts another letter in the place of half a pair.
        private sealed class Writer : BinaryWriter
        {
            internal Writer(Stream to) : base(to) { }

            internal void Copy(RecoveryCopy copy, bool hasData)
            {
                if (hasData)
                {
                    Text(copy.Content.ProjectData);
                    Text(copy.Version?.Content.ProjectData);
                }
                Text(copy.Product);
                Text(copy.Name);
                Text(copy.Path);
                Write(copy.KeptAt.Ticks);
                Write(copy.KeptAt.Offset.Ticks);
                Tables(copy.Content.Tables);
                Text(copy.Content.OpenQuestions);
                Write(copy.Content.Date1904);
                var version = copy.Version as DiskVersion;
                if (version == null && copy.Version != null) throw new ArgumentException("A file's version that this disk did not give.", nameof(copy));
                Write(version != null);
                if (version != null) File(version);
                List(copy.Names, table =>
                {
                    Text(table.Key);
                    List(table.Value, name =>
                    {
                        Text(name.Key);
                        Text(name.Value);
                    });
                });
                Write(copy.IsFileOther);
            }

            private void File(DiskVersion version)
            {
                Text(version.Hash);
                Text(version.Tried);
                Tables(version.Content.Tables);
                List(version.Content.Missing, Text);
                List(version.Content.Unread, cell =>
                {
                    Text(cell.TableId);
                    Text(cell.Header);
                    Write(cell.SheetRow);
                    Write((int)cell.Reason);
                });
                Text(version.Content.ReadOnlyReason);
                Text(version.Content.OpenQuestions);
                Write(version.Content.Date1904);
            }

            private void Tables(IReadOnlyList<TableContent> tables) => List(tables, table =>
            {
                Text(table.TableId);
                Text(table.ExcelName);
                Write(table.HeaderRow);
                List(table.Headers, Text);
                List(table.Rows, row =>
                {
                    foreach (CellValue value in row) Cell(value);
                });
            });

            private void Cell(CellValue value)
            {
                Write((byte)value.Kind);
                if (value.Kind == CellKind.Number) Write(value.Number);
                else if (value.Kind == CellKind.Text) Text(value.Text);
                else if (value.Kind == CellKind.Boolean) Write(value.Boolean);
                else if (value.Kind == CellKind.Error) Write(value.ErrorCode);
            }

            private void List<T>(IReadOnlyCollection<T> items, Action<T> write)
            {
                Write(items.Count);
                foreach (T item in items) write(item);
            }

            // Null is told from an empty one.
            private void Text(string text)
            {
                Write(text == null ? -1 : text.Length);
                foreach (char letter in text ?? string.Empty) Write((ushort)letter);
            }
        }

        private sealed class Reader : BinaryReader
        {
            internal Reader(Stream from) : base(from) { }

            internal RecoveryCopy Copy(bool hasData)
            {
                string current = hasData ? Text() : null, saved = hasData ? Text() : null;
                string product = Text(), name = Text(), path = Text();
                var keptAt = new DateTimeOffset(ReadInt64(), new TimeSpan(ReadInt64()));
                IReadOnlyList<TableContent> tables = Tables();
                string questions = Text();
                bool date1904 = ReadBoolean();
                DiskVersion version = ReadBoolean() ? File(saved) : null;
                Dictionary<string, IReadOnlyDictionary<string, string>> names = List(() => new
                {
                    Table = Text(), Names = (IReadOnlyDictionary<string, string>)List(() => new { Then = Text(), Now = Text() }).ToDictionary(n => n.Then, n => n.Now, TableReading.KeyComparer),
                }).ToDictionary(t => t.Table, t => t.Names, StringComparer.Ordinal);
                return new RecoveryCopy(product, name, path, keptAt, new ProjectFileContent(tables, null, questions, date1904, current), version, names, ReadBoolean());
            }

            private DiskVersion File(string saved)
            {
                string hash = Text(), tried = Text();
                IReadOnlyList<TableContent> tables = Tables();
                List<string> missing = List(Text);
                List<UnreadCell> unread = List(() => new UnreadCell(Text(), Text(), ReadInt32(), (UnreadReason)ReadInt32()));
                string readOnly = Text(), questions = Text();
                return new DiskVersion(hash, ProjectFileRead.Of(tables, missing, unread, readOnly, questions, ReadBoolean(), projectData: saved)) { Tried = tried };
            }

            private IReadOnlyList<TableContent> Tables() => List(() =>
            {
                string id = Text(), excelName = Text();
                int headerRow = ReadInt32();
                List<string> headers = List(Text);
                return new TableContent(id, excelName, headerRow, headers, List(() => (IReadOnlyList<CellValue>)headers.Select(_ => Cell()).ToList()));
            });

            private CellValue Cell()
            {
                switch ((CellKind)ReadByte())
                {
                    case CellKind.Number: return CellValue.FromNumber(ReadDouble());
                    case CellKind.Text: return CellValue.FromText(Text());
                    case CellKind.Boolean: return CellValue.FromBoolean(ReadBoolean());
                    case CellKind.Error: return CellValue.FromError(ReadInt32());
                    default: return CellValue.Empty;
                }
            }

            private List<T> List<T>(Func<T> read)
            {
                var items = new List<T>();
                for (int left = ReadInt32(); left > 0; left--) items.Add(read());
                return items;
            }

            private string Text()
            {
                int length = ReadInt32();
                if (length < 0) return null;
                var letters = new char[length];
                for (int i = 0; i < length; i++) letters[i] = (char)ReadUInt16();
                return new string(letters);
            }
        }
    }
}
