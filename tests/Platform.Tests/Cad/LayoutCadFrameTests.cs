using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
        [Theory]
        [InlineData(true, ModelUnit.Metres)]
        [InlineData(false, ModelUnit.Metres)]
        [InlineData(true, ModelUnit.Millimetres)]
        public void PlateExportSharesOneDwgPerSize(bool dwg, ModelUnit unit)
        {
            var set = LayoutCadTests.Plan(unit).Set;
            var extra = new SheetPage("c", "Index", SheetSize.A2, null, Array.Empty<SheetView>());
            var caption = new Label(default, new Point2(100, 50), "SMALL FRAME", 5, SizeUnit.Paper,
                                    LabelAlignment.Centre, 0, "plate");
            var small = new Scene(default, new[] { new Layer("small", "plate", new Primitive[] { caption }, 0) }, 1, "small");
            var plan = LayoutPlan.Of(new SheetSet(set.Pages.Concat(new[] { extra }).ToArray(),
                new Dictionary<string, Scene> { ["A1"] = set.Frames["A1"], ["A2"] = small }, set.Print, set.Unit));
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
            public override void Write(byte[] buffer, int offset, int count)
            {
                base.Write(buffer, offset, count / 2);
                throw new IOException("Interrupted write");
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
