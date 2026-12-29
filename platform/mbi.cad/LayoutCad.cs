using System;
using System.Globalization;
using System.IO;
using System.Linq;
using ACadSharp;
using ACadSharp.Entities;
using ACadSharp.Header;
using ACadSharp.IO;
using ACadSharp.Objects;
using ACadSharp.Types.Units;
using ACadSharp.XData;
using CSMath;
using mbi.platform.drawing;
using CadViewport = ACadSharp.Entities.Viewport;
using Viewport = mbi.platform.drawing.Viewport;

namespace mbi.cad
{
    /// <summary>Writes a complete model and its paper layouts from a plan, with each frame embedded.</summary>
    public static class LayoutCad
    {
        /// <summary>Writes a complete DWG. The writer may close the stream.</summary>
        public static void WriteDwg(Stream stream, LayoutPlan plan)
        {
            if (stream == null) throw new ArgumentNullException(nameof(stream));
            DwgWriter.Write(stream, Build(plan), null, null);
        }

        /// <summary>Writes a complete ASCII DXF. The writer may close the stream.</summary>
        public static void WriteDxf(Stream stream, LayoutPlan plan)
        {
            if (stream == null) throw new ArgumentNullException(nameof(stream));
            DxfWriter.Write(stream, Build(plan), false, null, null);
        }

        /// <summary>Builds one model drawing per place and one layout per page, in tab order.</summary>
        public static CadDocument Build(LayoutPlan plan)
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
