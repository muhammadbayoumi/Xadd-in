using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using ACadSharp;
using ACadSharp.Entities;
using ACadSharp.Header;
using ACadSharp.IO;
using ACadSharp.Objects;
using ACadSharp.Types.Units;
using ACadSharp.XData;
using CSMath;
using mbi.platform.drawing;
using BlockRecord = ACadSharp.Tables.BlockRecord;
using CadViewport = ACadSharp.Entities.Viewport;
using Viewport = mbi.platform.drawing.Viewport;

namespace mbi.cad
{
    /// <summary>Writes a model and paper layouts with a shared DWG frame per size or embedded frames.</summary>
    public static class LayoutCad
    {
        /// <summary>Save these files beside the main drawing and its frame DWGs, once per distinct image.</summary>
        public static IReadOnlyDictionary<string, byte[]> ImageFiles(LayoutPlan plan)
        {
            if (plan == null) throw new ArgumentNullException(nameof(plan));
            var frames = plan.Set.Pages.Select(p => p.Size).Distinct()
                .Select(s => Viewport.PaperSpace("frame", plan.Set.Frames[s.Name], s));
            var pages = plan.Set.Pages.Where(p => p.Paper != null)
                .Select(p => Viewport.PaperSpace("paper", p.Paper, p.Size));
            return SheetCad.ImageFiles(frames.Concat(pages).SelectMany(SheetCad.VisibleImages)
                .Concat(plan.Places.SelectMany(p => SheetCad.Images(p.Drawing.Scene))));
        }

        // The frame's name is also its block's name in the drawing. These a file name allows and a CAD name does not.
        private static readonly char[] BlockNameRefuses = { ',', ';', '=', '`' };

        private static readonly HashSet<string> DeviceNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
        };

        /// <summary>
        /// Writes a DWG. Supply a base name and stream per used SheetSize.Name. Save each frame beside
        /// the drawing as Name.dwg (for example, "Frame A1" becomes ".\Frame A1.dwg").
        /// For one complete drawing pass complete: true and omit frames. Supply distinct empty, writable,
        /// seekable streams that support truncation on failure. The caller closes and publishes them on success.
        /// </summary>
        public static void WriteDwg(Stream stream, LayoutPlan plan,
            IReadOnlyDictionary<string, (string Name, Stream Output)> frames = null, bool complete = false)
            => Write(stream, plan, frames, complete, true);

        /// <summary>
        /// Writes an ASCII DXF. Supply a base name and stream per used SheetSize.Name. Save each frame beside
        /// the drawing as Name.dwg (for example, "Frame A1" becomes ".\Frame A1.dwg").
        /// For one complete drawing pass complete: true and omit frames. Supply distinct empty, writable,
        /// seekable streams that support truncation on failure. The caller closes and publishes them on success.
        /// </summary>
        public static void WriteDxf(Stream stream, LayoutPlan plan,
            IReadOnlyDictionary<string, (string Name, Stream Output)> frames = null, bool complete = false)
            => Write(stream, plan, frames, complete, false);

        private static void Write(Stream stream, LayoutPlan plan,
            IReadOnlyDictionary<string, (string Name, Stream Output)> frames, bool complete, bool dwg)
        {
            if (stream == null) throw new ArgumentNullException(nameof(stream));
            if (plan == null) throw new ArgumentNullException(nameof(plan));
            if (!complete && frames == null) throw new ArgumentNullException(nameof(frames));
            if (complete && frames != null) throw new ArgumentException("A complete drawing embeds its frames.", nameof(frames));

            var references = new Dictionary<string, BlockRecord>(StringComparer.Ordinal);
            var files = new List<(Stream Output, byte[] Bytes)>();
            var outputs = new HashSet<Stream>();
            CheckOutput(stream, outputs);
            if (!complete)
            {
                var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (SheetPage page in plan.Set.Pages)
                {
                    SheetSize size = page.Size;
                    if (references.ContainsKey(size.Name)) continue;
                    if (!frames.TryGetValue(size.Name, out var frame))
                        throw new ArgumentException("Missing frame output for " + size.Name, nameof(frames));
                    string name = frame.Name;
                    if (string.IsNullOrWhiteSpace(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                        name.IndexOfAny(BlockNameRefuses) >= 0 || DeviceNames.Contains(name.Split('.')[0].TrimEnd(' ')) ||
                        name != name.Trim() || name.EndsWith(".", StringComparison.Ordinal) ||
                        name.EndsWith(".dwg", StringComparison.OrdinalIgnoreCase) || !names.Add(name))
                        throw new ArgumentException("Each size needs a unique frame base name without a path, .dwg or any of , ; = `. Windows device names are reserved.", nameof(frames));
                    CheckOutput(frame.Output, outputs);
                    references.Add(size.Name, new BlockRecord(name, @".\" + name + ".dwg"));
                    var writer = new SheetCad.Writer(null, plan.Set.Print);
                    // Its lengths are paper millimetres, as a layout's are. The header names the drawing's unit all the
                    // same: a CAD program scales an xref by the two headers' units, and equal ones leave the frame at 1.
                    if (plan.Set.Unit == ModelUnit.Metres) writer.Document.Header.InsUnits = UnitsType.Meters;
                    writer.DrawPaper(Viewport.PaperSpace("frame", plan.Set.Frames[size.Name], size), writer.Document.ModelSpace);
                    files.Add((frame.Output, Serialize(writer.Document, true)));
                }
            }

            // The CAD writers may close their streams. Finish serialization before writing any bytes.
            files.Add((stream, Serialize(Build(plan, references), dwg)));
            try
            {
                foreach (var file in files)
                {
                    file.Output.Write(file.Bytes, 0, file.Bytes.Length);
                    file.Output.Flush();
                }
            }
            catch
            {
                foreach (var file in files)
                {
                    try
                    {
                        file.Output.SetLength(0);
                        file.Output.Position = 0;
                    }
                    catch (Exception)
                    {
                        // Try the remaining outputs and preserve the original write failure.
                    }
                }
                throw;
            }
        }

        /// <summary>
        /// Whether two DWGs hold the same items on their model, such as two writes of one frame, whose bytes differ. It reads
        /// both, and throws where one is no DWG.
        /// </summary>
        public static bool SameModel(Stream one, Stream other)
        {
            if (one == null) throw new ArgumentNullException(nameof(one));
            if (other == null) throw new ArgumentNullException(nameof(other));
            return Items(one).SequenceEqual(Items(other));
        }

        // The entities as DXF states them: each group code and its value, without the handles, which each write numbers anew.
        private static List<string> Items(Stream dwg)
        {
            string[] lines = Encoding.UTF8.GetString(Serialize(DwgReader.Read(dwg, null), false)).Split('\n');
            var items = new List<string>();
            bool entities = false;
            for (int i = 0; i + 1 < lines.Length; i += 2)
            {
                string code = lines[i].Trim(), value = lines[i + 1].TrimEnd('\r');
                if (code == "2" && value == "ENTITIES") entities = true;
                else if (code == "0" && value == "ENDSEC") entities = false;
                else if (entities && Array.IndexOf(HandleCodes, code) < 0) items.Add(code + " " + value);
            }
            return items;
        }

        private static readonly string[] HandleCodes = { "5", "102", "105", "330", "340", "350", "360", "390", "1005" };

        private static void CheckOutput(Stream output, HashSet<Stream> outputs)
        {
            if (output == null || !output.CanWrite || !output.CanSeek || output.Length != 0 ||
                output.Position != 0 || !outputs.Add(output))
                throw new ArgumentException("Use a separate empty, writable, seekable stream for each file.", nameof(output));
            // CanSeek does not guarantee that a partial write can be truncated.
            output.SetLength(0);
        }

        private static byte[] Serialize(CadDocument document, bool dwg)
        {
            if (document.ImageDefinitions.Any()) document.UpdateImageReactors();
            using (var buffer = new MemoryStream())
            {
                if (dwg) DwgWriter.Write(buffer, document, null, null);
                else DxfWriter.Write(buffer, document, false, null, null);
                return buffer.ToArray();
            }
        }

        /// <summary>Builds a complete drawing with embedded frames and one layout per page, in tab order.</summary>
        public static CadDocument Build(LayoutPlan plan)
            => Build(plan, new Dictionary<string, BlockRecord>());

        private static CadDocument Build(LayoutPlan plan, Dictionary<string, BlockRecord> references)
        {
            if (plan == null) throw new ArgumentNullException(nameof(plan));
            SheetSet set = plan.Set;
            var writer = new SheetCad.Writer(null, set.Print);
            CadDocument document = writer.Document;
            if (set.Unit == ModelUnit.Metres) document.Header.InsUnits = UnitsType.Meters;
            // Normal writes PSLTSCALE 1. Viewport would shrink dashes with the drawing.
            document.Header.PaperSpaceLineTypeScaling = SpaceLineTypeScaling.Normal;
            var hidden = new ACadSharp.Tables.Layer(set.Print.LayerPrefix + "VIEWPORT") { PlotFlag = false };
            document.Layers.Add(hidden);
            foreach (BlockRecord reference in references.Values) document.BlockRecords.Add(reference);

            foreach (DrawingPlace place in plan.Places)
            {
                ModelDrawing drawing = place.Drawing;
                // Only the paper scale is needed for annotation layout, stroke weights and chord tolerance.
                writer.DrawModel(place, PaperTransform.AtRatio(new Bounds(0, 0, 1, 1), drawing.Ratio,
                                                              drawing.Scene.VerticalExaggeration, default));
            }

            for (int i = 0; i < plan.Pages.Count; i++)
            {
                PagePlan page = plan.Pages[i];
                SheetSize size = page.Page.Size;
                Layout layout = LayoutOf(document, page.Page.TabName, i, size);
                if (references.TryGetValue(size.Name, out BlockRecord reference))
                    layout.AssociatedBlock.Entities.Add(new Insert(reference) { InsertPoint = XYZ.Zero });
                else
                    writer.DrawPaper(Viewport.PaperSpace("frame", set.Frames[size.Name], size), layout.AssociatedBlock);
                if (page.Page.Paper != null)
                    writer.DrawPaper(Viewport.PaperSpace("paper", page.Page.Paper, size), layout.AssociatedBlock);
                foreach (ViewPlan view in page.Views)
                {
                    Bounds rect = view.View.Paper;
                    layout.AddViewport(new CadViewport
                    {
                        Center = new XYZ(rect.Centre.X, rect.Centre.Y, 0),
                        Width = rect.Width,
                        Height = rect.Height,
                        ViewCenter = new XY(view.Centre.X, view.Centre.Y),
                        ViewHeight = rect.Height * view.Place.TextFactor,
                        ViewDirection = XYZ.AxisZ,
                        Status = ViewportStatusFlags.CurrentlyAlwaysEnabled | ViewportStatusFlags.ViewportZoomLocking | ViewportStatusFlags.FastZoom,
                        Layer = hidden,
                    });
                }
            }

            return document;
        }

        private static Layout LayoutOf(CadDocument document, string name, int index, SheetSize size)
        {
            Layout layout;
            if (index == 0)
            {
                layout = document.Layouts.First(l => l.IsPaperSpace);
                layout.Name = name;
            }
            else
            {
                layout = new Layout(name, "*Paper_Space" + (index - 1).ToString(CultureInfo.InvariantCulture));
                layout.ExtendedData.Add(SheetCad.PlotTransparencyKey, new ExtendedData(new ExtendedDataRecord[] { new ExtendedDataInteger32(1) }));
                document.Layouts.Add(layout);
            }
            layout.LayoutFlags |= LayoutFlags.PaperSpaceLinetypeScaling;
            layout.TabOrder = index + 1;
            layout.SystemPrinterName = "DWG To PDF.pc3";
            layout.PageName = "";
            layout.PaperSize = string.Format(CultureInfo.InvariantCulture, "ISO_full_bleed_{0}_({1:0.00}_x_{2:0.00}_MM)", size.Name, size.Width, size.Height);
            layout.PaperUnits = PlotPaperUnits.Millimeters;
            layout.PaperWidth = size.Width;
            layout.PaperHeight = size.Height;
            layout.UnprintableMargin = new PaperMargin(0, 0, 0, 0);
            layout.PlotType = PlotType.LayoutInformation;
            layout.PaperRotation = PlotRotation.NoRotation;
            layout.NumeratorScale = layout.DenominatorScale = 1;
            layout.ScaledFit = ScaledType._16;
            layout.StandardScale = 1;
            layout.MinLimits = new XY(0, 0);
            layout.MaxLimits = new XY(size.Width, size.Height);
            layout.MinExtents = new XYZ(0, 0, 0);
            layout.MaxExtents = new XYZ(size.Width, size.Height, 0);
            // The sheet itself as a view: AutoCAD keeps it as the layout's first viewport.
            CadViewport sheet = layout.PaperViewport;
            if (sheet == null) layout.AddViewport(sheet = new CadViewport());
            sheet.Center = new XYZ(size.Width / 2, size.Height / 2, 0);
            sheet.Width = size.Width * 1.05;
            sheet.Height = size.Height * 1.05;
            sheet.ViewCenter = new XY(size.Width / 2, size.Height / 2);
            sheet.ViewHeight = size.Height * 1.05;
            return layout;
        }
    }
}
