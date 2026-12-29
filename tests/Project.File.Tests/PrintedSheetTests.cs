using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml.Linq;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.projects;
using mbi.project.file;
using Xunit;

namespace Project.File.Tests
{
    /// <summary>Printed forms in the saved workbook, with no Excel.</summary>
    public class PrintedSheetTests
    {
        private static readonly XNamespace M = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        private const string Name = "Part's \"A\"", Sheet = "xl/worksheets/sheet3.xml";
        private static readonly ProjectFormat Format = new ProjectFormat("DuctX", 3, new[]
        {
            new TableSchema("settings", "DuctX_Settings", new string[0], new[] { new ColumnSpec("Cover", ColumnType.Number, required: false) },
                new TableSheetLayout("Settings", "Settings")),
        });

        private sealed class Hasher : IContentHasher
        {
            /// <summary>Distinguishes the printed fingerprint from the results.</summary>
            public string Sha256Hex(string text) => new string(text.StartsWith("mbi.printed-sheet/") ? 'b' : 'c', 64);
        }

        private static byte[] Write(params PrintedSheet[] printed)
        {
            var table = new TableContent("settings", "DuctX_Settings", 4, new[] { "Cover" }, new[] { new[] { CellValue.FromNumber(75) } });
            var stamp = new ResultStamp("DuctX results", new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), "1.2.3", 1, "Ducts.xlsx", "Written by DuctX.");
            var sizes = new ResultTable("DuctX_Sizes", new[] { new ResultColumn("Size", ResultColumnKind.Number) }, new[] { new[] { CellValue.FromNumber(1) } });
            var set = new ResultSheetSet(stamp, new[] { new ResultSheet("Settings", new[] { new ResultBlock("Schedule", null, sizes) }) }, printed);
            return ProjectFileWriter.Write(Format, new ProjectFileContent(new[] { table }, new ProjectFileResults(set, new string('a', 64), new Hasher())));
        }

        private static PrintedSheet Form(string name = Name)
        {
            PrintedCell Number(int c, double size = 9, PrintedAlignment align = PrintedAlignment.Left, bool wraps = false, string format = "0.0",
                PrintedBorder left = 0, PrintedBorder top = 0, PrintedBorder right = 0, PrintedBorder bottom = 0) =>
                new PrintedCell(new SheetRange(5, 5, c, c), CellValue.FromNumber(1.5), size, format, align, wraps, left, top, right, bottom);
            const PrintedBorder thick = PrintedBorder.Thick, thin = PrintedBorder.Thin;
            return new PrintedSheet(name, "Arial", Enumerable.Repeat(10.0, 10).ToArray(), new[] { 5.0, 5, 5, 150, 6, 5 }, new[]
            {
                new PrintedCell(new SheetRange(1, 3, 1, 3), CellValue.FromText("00"), 12, alignment: PrintedAlignment.Centre,
                    left: thick, top: thick, right: thick, bottom: thick),
                Number(1), Number(2, 10), Number(3, align: PrintedAlignment.Right), Number(4, wraps: true), Number(5, format: "0.00"),
                Number(6, left: thin), Number(7, top: thin), Number(8, right: thin), Number(9, bottom: thin), Number(10)
            }, new[] { 4, 2 }, 12.7, 6.35);
        }

        private static string Text(byte[] file, string part)
        {
            using var zip = new ZipArchive(new MemoryStream(file));
            var entry = zip.GetEntry(part);
            Assert.NotNull(entry);
            using var reader = new StreamReader(entry.Open());
            return reader.ReadToEnd();
        }

        private static XElement Part(byte[] file, string part) => XElement.Parse(Text(file, part));
        private static string Attr(XElement element, string key) => (string)element.Attribute(key);
        private static XElement Cell(XElement sheet, string at) => sheet.Descendants(M + "c").Single(c => Attr(c, "r") == at);
        private static XElement Style(XElement styles, XElement cell) => styles.Element(M + "cellXfs").Elements().ElementAt((int)cell.Attribute("s"));

        [Fact]
        public void InputResultAndPrintedSheetsExplicitlyStartLeftToRight()
        {
            byte[] file = Write(Form());
            foreach (string name in new[] { "sheet1.xml", "sheet2.xml", "sheet3.xml" })
            {
                var view = Assert.Single(Part(file, "xl/worksheets/" + name).Descendants(M + "sheetView"));
                Assert.Equal("0", Attr(view, "rightToLeft"));
            }
        }

        /// <summary>A sheet nearly as wide as A4 says that it is printed smaller, since a printer makes its columns wider than the screen (#2936).</summary>
        [Fact]
        public void AWideSheetIsPrintedSmaller()
        {
            var wide = new PrintedSheet("P-01 schedule", "Arial", Enumerable.Repeat(20.0, 10).ToArray(), new[] { 5.0 },
                new[] { new PrintedCell(new SheetRange(1, 1, 1, 1), CellValue.FromText("00"), 10) }, new[] { 1 }, 5);
            Assert.Equal(89, wide.PrintPercent);
            Assert.Equal("89", Attr(Part(Write(wide), Sheet).Element(M + "pageSetup"), "scale"));
        }

        /// <summary>The whole form, including empty rows, prints on two upright A4 pages.</summary>
        [Fact]
        public void TwoPages()
        {
            var sheet = Part(Write(Form()), Sheet);
            Assert.Equal("sheetViews cols sheetData mergeCells pageMargins pageSetup rowBreaks", string.Join(" ", sheet.Elements().Select(e => e.Name.LocalName)));
            Assert.Equal("0", Attr(sheet.Descendants(M + "sheetView").Single(), "showGridLines"));
            var cols = sheet.Descendants(M + "col").ToArray();
            Assert.Equal(10, cols.Length);
            Assert.All(cols, col => Assert.Equal(33 / 7.0 + 0.7109375, (double)col.Attribute("width"), 10));
            var rows = sheet.Descendants(M + "row").ToArray();
            Assert.Equal(new[] { 14.25, 14.25, 14.25, 409.5, 17.25, 14.25 }, rows.Select(r => (double)r.Attribute("ht")));
            Assert.All(rows, row => Assert.Equal("1", Attr(row, "customHeight")));
            Assert.Empty(rows[3].Elements());
            Assert.Equal("A1:C3", Attr(sheet.Descendants(M + "mergeCell").Single(), "ref"));
            var margins = sheet.Element(M + "pageMargins");
            Assert.Equal(new[] { 0.5, 0.25, 0, 0, 0, 0 }, "left top right bottom header footer".Split(' ').Select(k => (double)margins.Attribute(k)));
            var setup = sheet.Element(M + "pageSetup");
            Assert.Equal(("9", "portrait", "100"), (Attr(setup, "paperSize"), Attr(setup, "orientation"), Attr(setup, "scale")));
            Assert.Null(setup.Attribute("fitToWidth"));
            Assert.Null(setup.Attribute("fitToHeight"));
            var breaks = sheet.Element(M + "rowBreaks");
            Assert.Equal(("1", "1"), (Attr(breaks, "count"), Attr(breaks, "manualBreakCount")));
            var br = breaks.Elements(M + "brk").Single();
            Assert.Equal(("4", "16383", "1"), (Attr(br, "id"), Attr(br, "max"), Attr(br, "man")));
        }

        /// <summary>Only the outside edges of the merged header have lines.</summary>
        [Fact]
        public void MergedEdges()
        {
            var file = Write(Form());
            var sheet = Part(file, Sheet);
            var styles = Part(file, "xl/styles.xml");
            foreach (char c in "ABC")
                for (int r = 1; r <= 3; r++)
                {
                    var xf = Style(styles, Cell(sheet, c.ToString() + r));
                    var border = styles.Element(M + "borders").Elements().ElementAt((int)xf.Attribute("borderId"));
                    void Side(string side, bool edge)
                    {
                        var line = border.Element(M + side);
                        Assert.Equal(edge ? "medium" : null, (string)line?.Attribute("style"));
                        if (edge) Assert.Equal("FF000000", Attr(line.Element(M + "color"), "rgb"));
                    }
                    Side("left", c == 'A');
                    Side("right", c == 'C');
                    Side("top", r == 1);
                    Side("bottom", r == 3);
                }
        }

        /// <summary>Style identity includes the font, alignment, wrapping, number format and each edge.</summary>
        [Fact]
        public void StylesAndValues()
        {
            var file = Write(Form());
            var sheet = Part(file, Sheet);
            var styles = Part(file, "xl/styles.xml");
            var ids = "ABCDEFGHIJ".Select(c => Attr(Cell(sheet, c + "5"), "s")).ToArray();
            Assert.Equal(9, ids.Take(9).Distinct().Count());
            Assert.Equal(ids[0], ids[9]);
            var text = Cell(sheet, "A1");
            var head = Style(styles, text);
            Assert.Equal(("inlineStr", "00", "49"), (Attr(text, "t"), text.Value, Attr(head, "numFmtId")));
            var font = styles.Element(M + "fonts").Elements().ElementAt((int)head.Attribute("fontId"));
            Assert.Equal(("Arial", "12"), (Attr(font.Element(M + "name"), "val"), Attr(font.Element(M + "sz"), "val")));
            var align = head.Element(M + "alignment");
            Assert.Equal(("center", "center", "1"), (Attr(align, "horizontal"), Attr(align, "vertical"), Attr(align, "shrinkToFit")));
            var wrapped = Style(styles, Cell(sheet, "D5")).Element(M + "alignment");
            Assert.Equal("1", Attr(wrapped, "wrapText"));
            Assert.Null(wrapped.Attribute("shrinkToFit"));
            var number = Cell(sheet, "A5");
            Assert.Null(number.Attribute("t"));
            Assert.Equal("1.5", number.Element(M + "v").Value);
            Assert.Equal("0.0", Attr(styles.Descendants(M + "numFmt").Single(f => Attr(f, "numFmtId") == Attr(Style(styles, number), "numFmtId")), "formatCode"));
            Assert.Contains(styles.Descendants(M + "left"), e => Attr(e, "style") == "thin" && Attr(e.Element(M + "color"), "rgb") == "FF8C8C8C");
        }

        /// <summary>A value repeated under a merged cell would be hidden on the sheet, and counted by a sum over it.</summary>
        [Fact]
        public void A_merged_cell_holds_its_value_once()
        {
            var sheet = Part(Write(Form()), Sheet);
            Assert.Equal("00", Cell(sheet, "A1").Value);
            foreach (string at in new[] { "B1", "C1", "A2", "B2", "C3" }) Assert.Empty(Cell(sheet, at).Elements());
        }

        /// <summary>One id would give one of two cells the look of the other.</summary>
        [Fact]
        public void Two_styles_are_one_only_where_each_part_agrees()
        {
            CellStyle Style(Func<CellStyle, CellStyle> change) => change(new CellStyle { Format = "0.0", Font = ("Arial", 9) });
            CellStyle first = Style(s => s);
            Assert.True(first.Equals(Style(s => s)));
            Assert.Equal(first.GetHashCode(), Style(s => s).GetHashCode());
            foreach (CellStyle other in new[]
            {
                Style(s => { s.Format = "0"; return s; }), Style(s => { s.Wraps = true; return s; }), Style(s => { s.Font = ("Arial", 10); return s; }), Style(s => { s.Font = ("Calibri", 9); return s; }),
                Style(s => { s.Alignment = PrintedAlignment.Right; return s; }), Style(s => { s.Border.Left = PrintedBorder.Thin; return s; }), Style(s => { s.Border.Right = PrintedBorder.Thin; return s; }),
                Style(s => { s.Border.Top = PrintedBorder.Thin; return s; }), Style(s => { s.Border.Bottom = PrintedBorder.Thin; return s; }),
            }) Assert.False(first.Equals(other));
        }

        /// <summary>Local names use the actual sheet names, including a collision with a numbered result.</summary>
        [Fact]
        public void MarksAndAreas()
        {
            var book = Part(Write(Form(), Form("Settings (2)")), "xl/workbook.xml");
            Assert.Equal(new[] { "Settings", "Settings (2)", Name, "Settings (2) (2)" }, book.Descendants(M + "sheet").Select(s => Attr(s, "name")));
            foreach (var (id, name) in new[] { ("2", Name), ("3", "Settings (2) (2)") })
            {
                var names = book.Descendants(M + "definedName").Where(n => Attr(n, "localSheetId") == id);
                var mark = names.Single(n => Attr(n, "name") == PrintedSheetMark.Name);
                Assert.Equal("1", Attr(mark, "hidden"));
                Assert.Equal("\"DuctX results|" + name.Replace("\"", "\"\"") + "|" + new string('b', 64) + "\"", mark.Value);
                Assert.True(PrintedSheetMark.TryRead(mark.Value.Trim('"').Replace("\"\"", "\""), out var owner, out var actual, out var hash));
                Assert.Equal(("DuctX results", name, new string('b', 64)), (owner, actual, hash));
                Assert.Equal("'" + name.Replace("'", "''") + "'!$A$1:$J$6", names.Single(n => Attr(n, "name") == "_xlnm.Print_Area").Value);
            }
        }

        /// <summary>The project still reads and repeated saves are identical.</summary>
        [Fact]
        public void RoundTrip()
        {
            var file = Write(Form());
            Assert.Equal(file, Write(Form()));
            var read = ProjectFileReader.Read(new MemoryStream(file), Format);
            Assert.Null(read.ReadOnlyReason);
            var table = Assert.Single(read.Tables);
            Assert.Equal("settings", table.TableId);
            Assert.Equal(CellValue.FromNumber(75), Assert.Single(Assert.Single(table.Rows)));
            Assert.NotNull(Part(file, Sheet));
        }

        /// <summary>No printed sheets leaves the original workbook and styles intact.</summary>
        [Fact]
        public void NoPrintedSheets()
        {
            var file = Write(null);
            Assert.Equal(file, Write());
            const string xml = "<?xml version=\"1.0\" encoding=\"utf-8\" standalone=\"yes\"?>";
            const string ns = " xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"";
            const string rel = " xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"";
            Assert.Equal(xml + "<workbook" + ns + "><bookViews><workbookView /></bookViews><sheets>" +
                "<sheet name=\"Settings\" sheetId=\"1\" r:id=\"rId1\"" + rel + " /><sheet name=\"Settings (2)\" sheetId=\"2\" r:id=\"rId2\"" + rel + " /></sheets></workbook>", Text(file, "xl/workbook.xml"));
            const string ids = " fontId=\"0\" fillId=\"0\" borderId=\"0\"";
            Assert.Equal(xml + "<styleSheet" + ns + "><numFmts count=\"1\"><numFmt numFmtId=\"164\" formatCode=\"[&lt;1000]General;#,##0\" /></numFmts><fonts count=\"1\"><font><sz val=\"11\" /><name val=\"Calibri\" /><family val=\"2\" /></font></fonts>" +
                "<fills count=\"2\"><fill><patternFill patternType=\"none\" /></fill><fill><patternFill patternType=\"gray125\" /></fill></fills><borders count=\"1\"><border /></borders>" +
                "<cellStyleXfs count=\"1\"><xf numFmtId=\"0\"" + ids + " /></cellStyleXfs><cellXfs count=\"3\"><xf numFmtId=\"0\"" + ids + " xfId=\"0\" />" +
                "<xf numFmtId=\"164\"" + ids + " xfId=\"0\" applyNumberFormat=\"1\" /><xf numFmtId=\"49\"" + ids + " xfId=\"0\" applyNumberFormat=\"1\" /></cellXfs><cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\" /></cellStyles><dxfs count=\"1\"><dxf><numFmt numFmtId=\"164\" formatCode=\"[&lt;1000]General;#,##0\" /></dxf></dxfs></styleSheet>", Text(file, "xl/styles.xml"));
        }
    }
}
