using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using mbi.cad;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.platform.modules;
using mbi.stationx.core;
using mbi.stationx.ui;

namespace StationX.Preview
{
    /// <summary>The preview owns the native dialogs and CAD writer. Both formats use the same plan sheet.</summary>
    internal sealed class StationExport : IStationExport
    {
        private readonly Func<IWin32Window> _owner;
        private readonly byte[] _font;
        private readonly IModuleLog _log;

        internal StationExport(Func<IWin32Window> owner, byte[] font, IModuleLog log)
        {
            _owner = owner ?? throw new ArgumentNullException(nameof(owner));
            _font = font ?? throw new ArgumentNullException(nameof(font));
            _log = log;
        }

        public string Run(bool cad, ProjectRead read, Sheet sheet, string projectName, Func<bool> alive)
        {
            bool Here() => alive == null || alive();
            if (read?.Alignment == null || sheet == null || !Here()) return null;
            string title = cad ? "Export CAD (DWG + DXF)" : "Export PDF";
            var owner = _owner();
            try
            {
                using (var dialog = new SaveFileDialog
                {
                    Title = title,
                    DefaultExt = cad ? "dwg" : "pdf",
                    Filter = cad ? "DWG files (*.dwg)|*.dwg" : "PDF files (*.pdf)|*.pdf",
                    FileName = SuggestedName(read, projectName) + (cad ? ".dwg" : ".pdf"),
                    RestoreDirectory = true,
                    // One confirmation below covers both the chosen DWG and its companion DXF.
                    OverwritePrompt = false
                })
                {
                    if (dialog.ShowDialog(owner) != DialogResult.OK || !Here()) return null;
                    var files = Targets(dialog.FileName, cad, read);
                    var existing = files.Where(f => f.Exists).Select(f => f.Name).ToArray();
                    if (existing.Length > 0 && MessageBox.Show(owner,
                        "Replace the following files?" + Environment.NewLine + string.Join(Environment.NewLine, existing),
                        title, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                        return null;
                    if (!Here()) return null;
                    WriteAll(files, cad, read, sheet, _font);
                    return "Saved " + string.Join(" and ", files.Select(f => Path.GetFileName(f.Name))) + ".";
                }
            }
            catch (Exception error)
            {
                _log?.Warning("StationX could not export the plan (" + error.GetType().Name + ").");
                if (Here()) MessageBox.Show(owner, error.Message, title, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return null;
            }
        }

        public IDisposable After(int milliseconds, Action action)
        {
            if (action == null) throw new ArgumentNullException(nameof(action));
            var timer = new Timer { Interval = milliseconds };
            timer.Tick += (sender, args) =>
            {
                timer.Stop();
                timer.Dispose();
                action();
            };
            timer.Start();
            return timer;
        }

        private static string SuggestedName(ProjectRead read, string projectName)
        {
            string project = string.IsNullOrWhiteSpace(read.ProjectName) ? projectName : read.ProjectName;
            if (project != null && project.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
                project = project.Substring(0, project.Length - 5);
            var parts = new[] { "StationX", project, read.AlignmentName }.Where(s => !string.IsNullOrWhiteSpace(s));
            string name = string.Join(" - ", parts.Select(s => s.Trim()));
            var invalid = Path.GetInvalidFileNameChars();
            name = new string(name.Take(120).Select(c => invalid.Contains(c) ? '_' : c).ToArray());
            if (char.IsHighSurrogate(name[name.Length - 1])) name = name.Substring(0, name.Length - 1);
            return name + " - Plan";
        }

        // Without a person at the save dialog no existing file may be replaced.
        internal static void Write(string path, bool cad, ProjectRead read, Sheet sheet, byte[] font)
        {
            var files = Targets(path, cad, read);
            if (files.Any(f => f.Exists)) throw new IOException("An export file already exists. Choose a new name.");
            WriteAll(files, cad, read, sheet, font);
        }

        private static Output[] Targets(string path, bool cad, ProjectRead read)
        {
            string name = Path.GetFullPath(path);
            string extension = cad ? ".dwg" : ".pdf";
            if (!string.Equals(Path.GetExtension(name), extension, StringComparison.OrdinalIgnoreCase))
                throw new IOException("Choose a file name ending in " + extension + ".");
            var targets = new System.Collections.Generic.List<Output> { new Output(name) };
            if (cad) targets.Add(new Output(Path.ChangeExtension(name, ".dxf")));
            if (read.Issues.Any(i => i.Severity == IssueSeverity.Warning))
                targets.Add(new Output(Path.Combine(Path.GetDirectoryName(name), Path.GetFileNameWithoutExtension(name) + " - Warnings.pdf")));
            return targets.ToArray();
        }

        private static void WriteAll(Output[] files, bool cad, ProjectRead read, Sheet sheet, byte[] font)
        {
            try
            {
                if (cad)
                {
                    // A plotted sheet in paper millimetres. The CRS is source metadata.
                    files[0].Stage(stream => SheetCad.WriteDwg(stream, sheet, read.CoordinateSystem));
                    files[1].Stage(stream => SheetCad.WriteDxf(stream, sheet, read.CoordinateSystem));
                }
                else
                {
                    var bytes = SheetPdf.Write(sheet, new TrueTypeFont(font));
                    files[0].Stage(stream => stream.Write(bytes, 0, bytes.Length));
                }
                if (files.Length > (cad ? 2 : 1))
                {
                    var warnings = StationWarnings.Pdf(read, font);
                    files.Last().Stage(stream => stream.Write(warnings, 0, warnings.Length));
                }
                foreach (var file in files) file.Publish();
            }
            catch (Exception error)
            {
                // Restore in reverse order. A backup that cannot be restored stays beside the file.
                string recovery = null;
                foreach (var file in files.Reverse())
                {
                    try { file.Restore(); }
                    catch (Exception) { recovery += Environment.NewLine + (file.Backup ?? file.Name); }
                }
                if (recovery != null)
                    throw new IOException(error.Message + Environment.NewLine + "Check these files before exporting again:" + recovery, error);
                throw;
            }
            finally
            {
                foreach (var file in files) Clean(file.Temporary);
            }
            foreach (var file in files) Clean(file.Backup);
        }

        private static void Clean(string path)
        {
            if (path == null) return;
            try { File.Delete(path); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        // Staging in the destination folder keeps each move on the same volume. A file created
        // after the dialog is protected by File.Move, even if it is the second file of a pair.
        private sealed class Output
        {
            internal readonly string Name;
            internal readonly bool Exists;
            internal string Temporary { get; private set; }
            internal string Backup { get; private set; }
            private readonly DateTime _modified;
            private readonly long _length;
            private bool _added;

            internal Output(string name)
            {
                Name = name;
                var file = new FileInfo(name);
                Exists = file.Exists;
                if (!Exists) return;
                _modified = file.LastWriteTimeUtc;
                _length = file.Length;
            }

            private string Beside(string extension) =>
                Path.Combine(Path.GetDirectoryName(Name), "~sx-" + Guid.NewGuid().ToString("N") + extension);

            internal void Stage(Action<Stream> write)
            {
                string path = Beside(".tmp");
                using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    Temporary = path;
                    write(stream);
                }
            }

            internal void Publish()
            {
                if (Exists)
                {
                    var file = new FileInfo(Name);
                    if (!file.Exists || file.Length != _length || file.LastWriteTimeUtc != _modified)
                        throw new IOException(Path.GetFileName(Name) + " changed during export. Check the file and try again.");
                    Backup = Beside(".bak");
                    File.Replace(Temporary, Name, Backup);
                }
                else
                {
                    File.Move(Temporary, Name);
                    _added = true;
                }
                Temporary = null;
            }

            internal void Restore()
            {
                if (_added) File.Delete(Name);
                if (Backup == null || !File.Exists(Backup)) return;
                if (File.Exists(Name)) File.Replace(Backup, Name, null);
                else File.Move(Backup, Name);
            }
        }
    }
}
