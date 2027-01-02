using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ACadSharp.Blocks;
using ACadSharp.Entities;
using ACadSharp.IO;
using ACadSharp.Types.Units;
using mbi.cad;
using mbi.platform.drawing;
using Xunit;

namespace Platform.Tests.Cad
{
    public class LayoutCadFrameTests
    {
        private static LayoutPlan TwoSizes(ModelUnit unit)
        {
            var set = LayoutCadTests.Plan(unit).Set;
            var extra = new SheetPage("c", "Index", SheetSize.A2, null, Array.Empty<SheetView>());
            var caption = new Label(default, new Point2(100, 50), "SMALL FRAME", 5, SizeUnit.Paper,
                                    LabelAlignment.Centre, 0, "plate");
            var small = new Scene(default, new[] { new Layer("small", "plate", new Primitive[] { caption }, 0) }, 1, "small");
            return LayoutPlan.Of(new SheetSet(set.Pages.Concat(new[] { extra }).ToArray(),
                new Dictionary<string, Scene> { ["A1"] = set.Frames["A1"], ["A2"] = small }, set.Print, set.Unit));
        }

        [Theory]
        [InlineData(true, ModelUnit.Metres)]
        [InlineData(false, ModelUnit.Metres)]
        [InlineData(true, ModelUnit.Millimetres)]
        public void PlateExportSharesOneDwgPerSize(bool dwg, ModelUnit unit)
        {
            // The assembly check must see only the export under test. Other tests in
            // the same process can load the workbook writer before or during export.
            var domain = AppDomain.CreateDomain("plate-export", null, AppDomain.CurrentDomain.SetupInformation);
            try
            {
                domain.SetData("dwg", dwg);
                domain.SetData("unit", unit);
                domain.DoCallBack(CheckPlateExport);
            }
            finally { AppDomain.Unload(domain); }
        }

        private static void CheckPlateExport()
        {
            bool dwg = (bool)AppDomain.CurrentDomain.GetData("dwg");
            var unit = (ModelUnit)AppDomain.CurrentDomain.GetData("unit");
            var plan = TwoSizes(unit);
            using var drawing = new MemoryStream();
            using var largeFrame = new MemoryStream();
            using var smallFrame = new MemoryStream();
            var frames = new Dictionary<string, (string, Stream)>
            {
                ["A2"] = ("Small frame", smallFrame),
                ["A1"] = ("Frame A1", largeFrame),
            };
            if (dwg) LayoutCad.WriteDwg(drawing, plan, frames);
            else LayoutCad.WriteDxf(drawing, plan, frames);

            var allowed = new[] { "mbi.cad", "mbi.drawing.core", "mbi.project.core", "mbi.platform",
                                  "mbi.window.core", "mbi.window.pages" };
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetName().Name))
                if (assembly.StartsWith("mbi.", StringComparison.OrdinalIgnoreCase)) Assert.Contains(assembly, allowed);

            using var input = new MemoryStream(drawing.ToArray());
            var doc = dwg ? DwgReader.Read(input) : DxfReader.Read(input);
            Assert.Equal(unit == ModelUnit.Metres ? UnitsType.Meters : UnitsType.Millimeters, doc.Header.InsUnits);
            Assert.Contains(doc.Entities.OfType<MText>(), text => text.Value == "West");
            var pages = doc.Layouts.Where(l => l.IsPaperSpace).OrderBy(l => l.TabOrder).ToArray();
            Assert.Equal(3, pages.Length);
            Assert.Equal(2, doc.BlockRecords.Count(b => !string.IsNullOrEmpty(b.BlockEntity.XRefPath)));
            foreach (var page in pages)
            {
                var paper = page.AssociatedBlock.Entities;
                var insert = Assert.Single(paper.OfType<Insert>());
                Assert.Equal(page.Name == "Index" ? @".\Small frame.dwg" : @".\Frame A1.dwg", insert.Block.BlockEntity.XRefPath);
                Assert.Empty(insert.Block.Entities);
                Assert.Equal(CSMath.XYZ.Zero, insert.InsertPoint);
                Assert.Equal(1, insert.XScale);
                Assert.Equal(1, insert.YScale);
                Assert.Empty(paper.OfType<LwPolyline>());
            }
            Assert.Equal(new[] { "PLATE DETAILS", "NOTES" },
                pages.SelectMany(p => p.AssociatedBlock.Entities.OfType<MText>()).Select(t => t.Value));
            using var largeInput = new MemoryStream(largeFrame.ToArray());
            using var smallInput = new MemoryStream(smallFrame.ToArray());
            var large = DwgReader.Read(largeInput);
            var little = DwgReader.Read(smallInput);
            // Equal units, so that no CAD program scales the frame when it loads the xref.
            Assert.Equal(doc.Header.InsUnits, large.Header.InsUnits);
            Assert.Equal(doc.Header.InsUnits, little.Header.InsUnits);
            Assert.Equal(831, Assert.IsType<LwPolyline>(Assert.Single(large.Entities)).Vertices[1].Location.X, 6);
            Assert.Equal("SMALL FRAME", Assert.IsType<MText>(Assert.Single(little.Entities)).Value);
            foreach (var frame in new[] { large, little })
                Assert.Empty(frame.Layouts.Where(l => l.IsPaperSpace).SelectMany(l => l.AssociatedBlock.Entities.OfType<MText>()));
        }

        private static ACadSharp.CadDocument Read(MemoryStream output, bool dwg)
        {
            using var input = new MemoryStream(output.ToArray());
            return dwg ? DwgReader.Read(input) : DxfReader.Read(input);
        }

        private static ACadSharp.CadDocument WithFrame(LayoutPlan plan, bool dwg, MemoryStream frame)
        {
            using var drawing = new MemoryStream();
            var frames = new Dictionary<string, (string, Stream)> { ["A1"] = ("Border", frame) };
            if (dwg) LayoutCad.WriteDwg(drawing, plan, frames);
            else LayoutCad.WriteDxf(drawing, plan, frames);
            return Read(drawing, dwg);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void ExternalBlockHasReferenceFlags(bool dwg)
        {
            using var frame = new MemoryStream();
            var doc = WithFrame(LayoutCadTests.Plan(ModelUnit.Millimetres), dwg, frame);
            var block = Assert.Single(doc.BlockRecords, b => b.Name == "Border").BlockEntity;
            Assert.True(block.Flags.HasFlag(BlockTypeFlags.XRef));
            // Only DXF preserves the resolved bit on readback.
            if (!dwg) Assert.True(block.Flags.HasFlag(BlockTypeFlags.XRefResolved));
        }

        private static void AssertBorder(LwPolyline border)
        {
            Assert.True(border.IsClosed);
            Assert.Equal(new[] { (10d, 10d), (831d, 10d), (831d, 584d), (10d, 584d) },
                border.Vertices.Select(v => (v.Location.X, v.Location.Y)));
            Assert.All(border.Vertices, v => Assert.Equal(0, v.Bulge));
        }

        [Fact]
        public void FrameDwgHasFourStraightEdges()
        {
            using var frame = new MemoryStream();
            WithFrame(LayoutCadTests.Plan(ModelUnit.Millimetres), true, frame);
            AssertBorder(Assert.IsType<LwPolyline>(Assert.Single(Read(frame, true).Entities)));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void ExternalFrameKeepsPageViewports(bool dwg)
        {
            using var frame = new MemoryStream();
            var plan = LayoutCadTests.Plan(ModelUnit.Metres);
            var doc = WithFrame(plan, dwg, frame);
            var page = Assert.Single(doc.Layouts, l => l.Name == "Details");
            Assert.NotNull(page.PaperViewport);
            var views = page.Viewports.Skip(1).ToArray();
            var expected = plan.Pages[0].Views;
            Assert.Equal(expected.Count, views.Length);
            for (int i = 0; i < views.Length; i++)
            {
                Assert.Equal(expected[i].View.Paper.Centre.X, views[i].Center.X, 6);
                Assert.Equal(expected[i].View.Paper.Centre.Y, views[i].Center.Y, 6);
                Assert.Equal(1 / expected[i].Place.TextFactor, views[i].ScaleFactor, 6);
            }
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void CompleteDrawingEmbedsEachSizesOwnFrame(bool dwg)
        {
            using var drawing = new MemoryStream();
            var plan = TwoSizes(ModelUnit.Millimetres);
            if (dwg) LayoutCad.WriteDwg(drawing, plan, complete: true);
            else LayoutCad.WriteDxf(drawing, plan, complete: true);
            var doc = Read(drawing, dwg);
            Assert.All(doc.BlockRecords, b => Assert.True(string.IsNullOrEmpty(b.BlockEntity.XRefPath)));
            var pages = doc.Layouts.Where(l => l.IsPaperSpace).OrderBy(l => l.TabOrder).ToArray();
            Assert.Equal(new[] { "Details", "Notes", "Index" }, pages.Select(p => p.Name));
            foreach (var page in pages)
            {
                var paper = page.AssociatedBlock.Entities;
                Assert.Empty(paper.OfType<Insert>());
                if (page.Name == "Index")
                {
                    Assert.Empty(paper.OfType<LwPolyline>());
                    Assert.Equal("SMALL FRAME", Assert.Single(paper.OfType<MText>()).Value);
                }
                else
                {
                    AssertBorder(Assert.Single(paper.OfType<LwPolyline>()));
                    Assert.DoesNotContain(paper.OfType<MText>(), t => t.Value == "SMALL FRAME");
                }
            }
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void SinglePageGetsOneLayoutAndFrame(bool dwg)
        {
            var set = LayoutCadTests.Plan(ModelUnit.Millimetres).Set;
            var plan = LayoutPlan.Of(new SheetSet(new[] { set.Pages[0] }, set.Frames, set.Print, set.Unit));
            using var frame = new MemoryStream();
            var page = Assert.Single(WithFrame(plan, dwg, frame).Layouts, l => l.IsPaperSpace);
            Assert.Equal("Details", page.Name);
            Assert.Equal(@".\Border.dwg", Assert.Single(page.AssociatedBlock.Entities.OfType<Insert>()).Block.BlockEntity.XRefPath);
            AssertBorder(Assert.IsType<LwPolyline>(Assert.Single(Read(frame, true).Entities)));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void CallerOwnsBothStreams(bool dwg)
        {
            using var drawing = new MemoryStream();
            using var frame = new MemoryStream();
            var frames = new Dictionary<string, (string, Stream)> { ["A1"] = ("Border", frame) };
            var plan = LayoutCadTests.Plan(ModelUnit.Millimetres);
            if (dwg) LayoutCad.WriteDwg(drawing, plan, frames);
            else LayoutCad.WriteDxf(drawing, plan, frames);
            Assert.True(drawing.CanWrite);
            Assert.True(frame.CanWrite);
        }

        private sealed class RefusesCleanup : MemoryStream
        {
            public bool Refused { get; private set; }

            public override void SetLength(long value)
            {
                if (Length > 0)
                {
                    Refused = true;
                    throw new NotSupportedException("Cannot truncate");
                }
                base.SetLength(value);
            }
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void LastWriteFailureRollsBackEveryWillingOutput(bool refusesCleanup)
        {
            using var drawing = new BrokenStream();
            using var large = refusesCleanup ? new RefusesCleanup() : new MemoryStream();
            using var small = new MemoryStream();
            var frames = new Dictionary<string, (string, Stream)>
            {
                ["A1"] = ("Large", large),
                ["A2"] = ("Small", small)
            };
            var error = Record.Exception(() => LayoutCad.WriteDwg(drawing, TwoSizes(ModelUnit.Millimetres), frames));
            Assert.Equal(0, small.Length);
            Assert.Equal(0, small.Position);
            Assert.Equal(0, drawing.Length);
            Assert.Equal(0, drawing.Position);
            if (refusesCleanup) Assert.True(((RefusesCleanup)large).Refused);
            else
            {
                Assert.Equal(0, large.Length);
                Assert.Equal(0, large.Position);
            }
            Assert.Same(drawing.Failure, error);
        }

        [Fact]
        public void HalfWrittenDxfRollsBackDrawingAndFrame()
        {
            using var drawing = new BrokenStream();
            using var frame = new MemoryStream();
            var frames = new Dictionary<string, (string, Stream)> { ["A1"] = ("Border", frame) };
            var plan = LayoutCadTests.Plan(ModelUnit.Millimetres);
            Assert.Same(drawing.Failure, Record.Exception(() => LayoutCad.WriteDxf(drawing, plan, frames)));
            Assert.Equal(0, drawing.Length);
            Assert.Equal(0, drawing.Position);
            Assert.Equal(0, frame.Length);
            Assert.Equal(0, frame.Position);
        }

        [Theory]
        [InlineData(true, "A1")]
        [InlineData(false, "A2")]
        public void RefusesMissingFrameBeforeWriting(bool empty, string missing)
        {
            using var drawing = new MemoryStream();
            using var frame = new MemoryStream();
            var frames = new Dictionary<string, (string, Stream)>();
            if (!empty) frames.Add("A1", ("Large", frame));
            var plan = TwoSizes(ModelUnit.Millimetres);
            var error = Assert.Throws<ArgumentException>("frames", () => LayoutCad.WriteDwg(drawing, plan, frames));
            Assert.Contains(missing, error.Message);
            Assert.Equal(0, drawing.Length);
            Assert.Equal(0, frame.Length);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void RefusesReusedStreamBeforeWriting(bool reuseDrawing)
        {
            using var drawing = new MemoryStream();
            using var frame = new MemoryStream();
            var frames = new Dictionary<string, (string, Stream)>
            {
                ["A1"] = ("Large", frame),
                ["A2"] = ("Small", reuseDrawing ? drawing : frame)
            };
            var plan = TwoSizes(ModelUnit.Millimetres);
            Assert.Throws<ArgumentException>("output", () => LayoutCad.WriteDwg(drawing, plan, frames));
            Assert.Equal(0, drawing.Length);
            Assert.Equal(0, frame.Length);
        }

        [Fact]
        public void RefusesNamesDifferingOnlyInCaseBeforeWriting()
        {
            using var drawing = new MemoryStream();
            using var large = new MemoryStream();
            using var small = new MemoryStream();
            var frames = new Dictionary<string, (string, Stream)>
            {
                ["A1"] = ("Border", large),
                ["A2"] = ("BORDER", small)
            };
            var plan = TwoSizes(ModelUnit.Millimetres);
            Assert.Throws<ArgumentException>("frames", () => LayoutCad.WriteDwg(drawing, plan, frames));
            Assert.Equal(0, drawing.Length);
            Assert.Equal(0, large.Length);
            Assert.Equal(0, small.Length);
        }

        [Theory]
        [InlineData("CON")]
        [InlineData("prn.txt")]
        [InlineData("Aux")]
        [InlineData("NuL.frame.v2")]
        [InlineData("COM1")]
        [InlineData("com9.border")]
        [InlineData("Lpt1.a")]
        [InlineData("LPT9")]
        public void RefusesWindowsDeviceNamesBeforeWriting(string name)
        {
            using var drawing = new MemoryStream();
            using var frame = new MemoryStream();
            var frames = new Dictionary<string, (string, Stream)> { ["A1"] = (name, frame) };
            var plan = LayoutCadTests.Plan(ModelUnit.Millimetres);
            var error = Assert.Throws<ArgumentException>("frames", () => LayoutCad.WriteDxf(drawing, plan, frames));
            Assert.Contains("frame base name", error.Message);
            Assert.Equal(0, drawing.Length);
            Assert.Equal(0, frame.Length);
        }

        private sealed class FixedLengthStream : MemoryStream
        {
            public override void SetLength(long value) => throw new NotSupportedException();
        }

        [Fact]
        public void RefusesAnOutputThatCannotRollBackBeforeWriting()
        {
            using var drawing = new FixedLengthStream();
            using var frame = new MemoryStream();
            var frames = new Dictionary<string, (string, Stream)> { ["A1"] = ("Border", frame) };
            Assert.Throws<NotSupportedException>(() => LayoutCad.WriteDwg(drawing, LayoutCadTests.Plan(ModelUnit.Millimetres), frames));
            Assert.Empty(drawing.ToArray());
            Assert.Empty(frame.ToArray());
        }

        private sealed class BrokenStream : MemoryStream
        {
            public readonly IOException Failure = new IOException("Interrupted write");

            public override void Write(byte[] buffer, int offset, int count)
            {
                base.Write(buffer, offset, count / 2);
                throw Failure;
            }
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void EitherWriteCanFailWithoutLeavingBytes(bool failDrawing)
        {
            using var drawing = failDrawing ? new BrokenStream() : new MemoryStream();
            using var frame = failDrawing ? new MemoryStream() : new BrokenStream();
            var frames = new Dictionary<string, (string, Stream)> { ["A1"] = ("Border", frame) };
            Assert.Throws<IOException>(() => LayoutCad.WriteDwg(drawing, LayoutCadTests.Plan(ModelUnit.Millimetres), frames));
            Assert.Empty(drawing.ToArray());
            Assert.Empty(frame.ToArray());
        }

        [Theory]
        [InlineData(@"..\Border")]
        [InlineData("folder/Border")]
        [InlineData(" ")]
        [InlineData("Border.dwg")]
        [InlineData("*Model_Space")]
        [InlineData("A1,A2")]
        [InlineData("A1;A2")]
        [InlineData("A1=A2")]
        [InlineData("A1`A2")]
        public void RefusesPathsExtensionsAndNamesNoBlockTakes(string name)
        {
            using var drawing = new MemoryStream();
            using var frame = new MemoryStream();
            var frames = new Dictionary<string, (string, Stream)> { ["A1"] = (name, frame) };
            Assert.Throws<ArgumentException>(() => LayoutCad.WriteDxf(drawing, LayoutCadTests.Plan(ModelUnit.Millimetres), frames));
            Assert.Empty(drawing.ToArray());
            Assert.Empty(frame.ToArray());
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void DefaultRequiresFrameOutput(bool dwg)
        {
            var plan = LayoutCadTests.Plan(ModelUnit.Millimetres);
            using var drawing = new MemoryStream();
            Assert.Throws<ArgumentNullException>(() =>
            {
                if (dwg) LayoutCad.WriteDwg(drawing, plan);
                else LayoutCad.WriteDxf(drawing, plan);
            });
            Assert.Empty(drawing.ToArray());
        }
    }
}
