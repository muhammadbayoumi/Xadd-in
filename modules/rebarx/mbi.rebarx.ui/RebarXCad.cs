using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using mbi.cad;
using mbi.platform.drawing;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;

namespace mbi.rebarx.ui
{
    /// <summary>
    /// The CAD files of one export: each drawing holds its types at true size with a layout for each sheet, and reads one frame
    /// file that they all share, or holds the frame itself. Adding the types composes their sheets, so do it off the window's
    /// thread where the project can be large. One thread at a time.
    /// </summary>
    internal sealed class RebarXCad
    {
        /// <summary>The most layouts a drawing holds beside Model, as Autodesk's help for the LAYOUT command gives it.</summary>
        internal const int MostLayouts = 255;

        private readonly RebarXSheets _sheets;
        private readonly RebarXSheetSet.Frame _frame = new RebarXSheetSet.Frame();
        private readonly Dictionary<string, int> _printable = new Dictionary<string, int>(PileMarks.Comparer);
        private readonly List<string> _marks = new List<string>();
        private readonly int _most;
        private LayoutPlan _plan;
        private byte[] _frameFile;

        // For each read, the types gone through once: an export from the window asks at every press.
        private static readonly ConditionalWeakTable<RebarXSheets, RebarXCad> Gone = new ConditionalWeakTable<RebarXSheets, RebarXCad>();

        /// <summary>The CAD files of the sheets, with all the types added. The first call for a read composes them, and the next ones do not.</summary>
        internal static RebarXCad Of(RebarXSheets sheets) => Gone.GetValue(sheets, s =>
        {
            var cad = new RebarXCad(s);
            cad.Missing = cad.AddTypes(CancellationToken.None);
            return cad;
        });

        /// <summary>Why each type that cannot be drawn is refused, by its mark, where <see cref="Of"/> made this.</summary>
        internal IReadOnlyDictionary<string, string> Missing { get; private set; }

        /// <summary>
        /// What the export of one type did to the others' drawings: null where the frame in the folder held the same as the new
        /// one, or no other drawing is there.
        /// </summary>
        internal string FrameNote { get; private set; }

        /// <summary>Whether one drawing holds the whole project, in place of one for each pile type.</summary>
        internal bool OneDrawing { get; }

        /// <summary>Whether each DWG holds its frame, in place of reading the frame's own file.</summary>
        internal bool Complete { get; }

        internal RebarXCad(RebarXSheets sheets, int most = MostLayouts)
        {
            _sheets = sheets;
            _most = most;
            OneDrawing = RebarXTables.OneDrawing(sheets.Read.Input);
            Complete = RebarXTables.CompleteDrawings(sheets.Read.Input);
        }

        /// <summary>
        /// Goes through all the project's types: why each that cannot be drawn is refused, by its mark. The others share the
        /// frame, whichever of them is exported, so exporting one type leaves the frame that the other drawings read as it is.
        /// </summary>
        internal Dictionary<string, string> AddTypes(CancellationToken stop, Action<PileTypeSchedule, string> added = null)
        {
            var missing = new Dictionary<string, string>(PileMarks.Comparer);
            foreach (var type in _sheets.Schedule.Types)
            {
                stop.ThrowIfCancellationRequested();
                string why = RebarXExport.Refusal(_sheets, type.Mark, stop);
                if (why != null) missing[type.Mark] = why;
                else if (!_printable.ContainsKey(type.Mark))
                {
                    // The sheets just composed are kept for this mark, so this composes none again.
                    var pages = RebarXSheetSet.Pages(_sheets, type.Mark);
                    foreach (var page in pages) _frame.Add(page);
                    _printable.Add(type.Mark, pages.Count);
                    _marks.Add(type.Mark);
                }
                added?.Invoke(type, why);
            }
            return missing;
        }

        /// <summary>Why the drawing of <paramref name="mark"/>, or of the project, cannot be written; null where it can.</summary>
        internal string Refusal(string mark)
        {
            int layouts = OneDrawing ? _printable.Values.Sum() : _printable[mark];
            if (layouts <= _most) return null;
            return "RebarX cannot put " + layouts.ToString(CultureInfo.InvariantCulture) + " sheets in one drawing. A CAD drawing holds " +
                _most.ToString(CultureInfo.InvariantCulture) + " layouts at most. " + (OneDrawing
                    ? "In Settings, under Exported files, set CAD files to Separate pile types, and export again."
                    : "Nothing was written.");
        }

        /// <summary>The end of the frame file's name. It names the size, so an export on another paper never changes an earlier one's frame.</summary>
        internal static string FrameEnding(string size) => " - Frame " + size + ".dwg";

        // A file name can hold these, and the block that reads the file cannot.
        internal static string FrameStem(string project) =>
            new string((project ?? "RebarX").Select(c => c == ',' || c == ';' || c == '=' || c == '`' ? '_' : c).ToArray());

        /// <summary>Writes the DWG of <paramref name="mark"/>, or of the project, which reads <paramref name="framePath"/> beside it.</summary>
        internal void WriteDwg(Stream output, string mark, string framePath, CancellationToken stop)
        {
            var pages = new List<RebarXSheetSet.Page>();
            foreach (string one in OneDrawing ? _marks : new List<string> { mark })
            {
                stop.ThrowIfCancellationRequested();
                pages.AddRange(RebarXSheetSet.Pages(_sheets, one));
            }
            _plan = LayoutPlan.Of(_frame.Set(pages));
            stop.ThrowIfCancellationRequested();
            if (Complete)
            {
                LayoutCad.WriteDwg(output, _plan, complete: true);
                return;
            }
            using (var frame = new MemoryStream())
            {
                LayoutCad.WriteDwg(output, _plan, new Dictionary<string, (string, Stream)>
                {
                    [_sheets.Size.Name] = (Path.GetFileNameWithoutExtension(framePath), frame)
                });
                _frameFile = _frameFile ?? frame.ToArray();
            }
        }

        /// <summary>Writes the DXF of the drawing last written as a DWG, and lets its sheets go. It is always complete, as other programs read it.</summary>
        internal void WriteDxf(Stream output)
        {
            LayoutCad.WriteDxf(output, _plan, complete: true);
            _plan = null;
        }

        /// <summary>
        /// Writes the frame's file. Call it after the drawings, and before the file at <paramref name="path"/> is replaced.
        /// <paramref name="only"/> is the drawing of the one type exported, or null where every drawing is written anew.
        /// </summary>
        internal void WriteFrame(Stream output, string path, string only)
        {
            output.Write(_frameFile, 0, _frameFile.Length);
            FrameNote = only != null && !OneDrawing && File.Exists(path) && OthersBeside(path, only) && Differs(path)
                ? Path.GetFileName(path) + " has changed, and earlier drawings that read it now show the new one. Export all pile types to update them."
                : null;
        }

        private static bool OthersBeside(string frame, string only) =>
            Directory.EnumerateFiles(Path.GetDirectoryName(Path.GetFullPath(frame)), "*.dwg").Any(file =>
                !string.Equals(Path.GetFileName(file), Path.GetFileName(frame), StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(Path.GetFileName(file), Path.GetFileName(only), StringComparison.OrdinalIgnoreCase));

        private bool Differs(string path)
        {
            try
            {
                using (var old = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var now = new MemoryStream(_frameFile)) return !LayoutCad.SameModel(old, now);
            }
            catch (Exception)
            {
                // A file that cannot be read as a frame is not this one. Where it is locked, replacing it says so.
                return true;
            }
        }
    }
}
