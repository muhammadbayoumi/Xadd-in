using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.projects;
using mbi.project.file;
using Xunit;

namespace Project.File.Tests
{
    /// <summary>
    /// A project's file as it is written: read back, every value is the one written; and its parts are the forms Excel 16 itself writes. That
    /// Excel opens it with no repair is checked by hand, with Excel, since CI has none (#1956, task 4).
    /// </summary>
    public class WriterTests
    {
        private static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

        private sealed class Hasher : IContentHasher
        {
            public string Sha256Hex(string text)
            {
                using (SHA256 sha = SHA256.Create()) return string.Concat(sha.ComputeHash(Encoding.UTF8.GetBytes(text)).Select(b => b.ToString("x2", CultureInfo.InvariantCulture)));
            }
        }

        private static readonly ProjectFormat Format = new ProjectFormat("DuctX", 3, new[]
        {
            new TableSchema("ducts", "DuctX_Ducts", new[] { "Mark" }, new[]
            {
                new ColumnSpec("Mark", ColumnType.Text, required: true, keepsTyped: true), new ColumnSpec("Length", ColumnType.Number, required: true, numberFormat: "0.000", width: 12.5),
                new ColumnSpec("Shape", ColumnType.Choice, required: false, choices: new[] { "Round", "Flat \"oval\"", "A&B" }),
            }, new TableSheetLayout("DuctX Ducts", "Ducts", "One row for each duct. Lengths in m.")),
            new TableSchema("settings", "DuctX_Settings", new string[0], new[] { new ColumnSpec("Cover", ColumnType.Number, required: false) }, new TableSheetLayout("DuctX Settings", "Settings")),
        });

        [Fact]
        public void ProjectDataSurvivesFileAndRecoveryWithItsSavedBase()
        {
            const string xml = "<data xmlns='urn:mbi:project' version='98'><future/></data>";
            var tables = new[] { Ducts(Own), Settings };
            var content = new ProjectFileContent(tables, projectData: xml);
            byte[] bytes = ProjectFileWriter.Write(Format, content);
            var read = ProjectFileReader.Read(new MemoryStream(bytes), Format);
            Assert.Equal(xml, read.ProjectData);
            var copy = new RecoveryCopy("DuctX", "Test", null, DateTimeOffset.Now, new ProjectFileContent(tables),
                new DiskVersion("hash", read), new Dictionary<string, IReadOnlyDictionary<string, string>>(), false);
            var restored = RecoveryForm.Read(RecoveryForm.Write(copy));
            Assert.Null(restored.Content.ProjectData);
            Assert.Equal(xml, restored.Version.Content.ProjectData);
            using var zip = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Update);
            zip.GetEntry("customXml/item1.xml").Delete();
            using var damaged = new MemoryStream();
            using (var output = new ZipArchive(damaged, ZipArchiveMode.Create, true))
                foreach (var entry in zip.Entries)
                {
                    using var target = output.CreateEntry(entry.FullName).Open();
                    using var source = entry.Open();
                    source.CopyTo(target);
                }
            damaged.Position = 0;
            var broken = ProjectFileReader.Read(damaged, Format);
            Assert.Equal(FileOutcome.Read, broken.Outcome);
            var logos = new ProjectFormat(Format.Product, Format.Version, Format.Tables, dataName: "logos");
            Assert.Equal("The logos in this project cannot be read, and saving would lose them. Restore a good copy first.",
                ProjectFileWriter.Refusal(logos, new ProjectFileContent(tables, projectData: broken.ProjectData)));
        }

        [Fact]
        public void AProjectWithoutProjectDataHasNoTraceOfIt()
        {
            using var zip = new ZipArchive(new MemoryStream(ProjectFileWriter.Write(Format, new ProjectFileContent(new[] { Ducts(Own), Settings }))));
            foreach (var entry in zip.Entries)
            {
                using var reader = new StreamReader(entry.Open());
                Assert.DoesNotContain("customXml", entry.FullName + reader.ReadToEnd());
            }
        }

        // Another program numbers the parts its own way, spells the XML again and adds parts of its own. ECMA-376 part 1, 15.2.5, allows any
        // number of custom XML parts at any name: the relationship and the namespace find ours.
        [Theory]
        [InlineData("../customXml/item3.xml")]
        [InlineData("/customXml/item3.xml")]
        public void ProjectDataIsFoundAfterAnotherProgramWroteTheFile(string target)
        {
            const string xml = "<data xmlns=\"urn:mbi:project\" version=\"1\"><png role=\"Owner\">AAAA</png></data>";
            byte[] bytes = ProjectFileWriter.Write(Format, new ProjectFileContent(new[] { Ducts(Own), Settings }, projectData: xml));
            using var theirs = new MemoryStream();
            using (var from = new ZipArchive(new MemoryStream(bytes)))
            using (var to = new ZipArchive(theirs, ZipArchiveMode.Create, true))
            {
                void Put(string name, string text)
                {
                    using var writer = new StreamWriter(to.CreateEntry(name).Open(), new UTF8Encoding(true));
                    writer.Write(text);
                }
                foreach (var entry in from.Entries)
                {
                    using var reader = new StreamReader(entry.Open());
                    string text = reader.ReadToEnd();
                    if (entry.FullName == "xl/_rels/workbook.xml.rels")
                    {
                        Assert.Contains("\"../customXml/item1.xml\"", text);
                        text = text.Replace("\"../customXml/item1.xml\"", "\"" + target + "\"").Replace("</Relationships>",
                            "<Relationship Id=\"other\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/customXml\" Target=\"../customXml/item1.xml\"/></Relationships>");
                    }
                    if (entry.FullName == "customXml/item1.xml")
                    {
                        Put("customXml/item3.xml", "<?xml version=\"1.0\" encoding=\"utf-8\" standalone=\"no\"?>\r\n" +
                            "<p:data version='1' xmlns:p='urn:mbi:project'><p:png role='Owner'>AAAA</p:png></p:data>");
                        text = "<FormTemplates xmlns=\"http://schemas.microsoft.com/sharepoint/v3/contenttype/forms\"/>";
                    }
                    Put(entry.FullName, text);
                }
            }
            theirs.Position = 0;
            var read = ProjectFileReader.Read(theirs, Format);
            Assert.Equal(FileOutcome.Read, read.Outcome);
            var root = XDocument.Parse(read.ProjectData).Root;
            Assert.Equal(XName.Get("data", ProjectDocument.Namespace), root.Name);
            Assert.Equal("AAAA", root.Element(XName.Get("png", ProjectDocument.Namespace)).Value);
            Assert.Null(ProjectFileWriter.Refusal(Format, new ProjectFileContent(new[] { Ducts(Own), Settings }, projectData: read.ProjectData)));
        }

        private const string Logos = "<data xmlns=\"urn:mbi:project\" version=\"1\"/>";

        // The workbook with these parts under customXml, each linked as often as it is named. Null is a link to a part that is not there.
        private static ProjectFileRead WithParts(string data, params (string Name, byte[] Bytes)[] parts)
        {
            using var file = new MemoryStream();
            byte[] bytes = ProjectFileWriter.Write(Format, new ProjectFileContent(new[] { Ducts(Own), Settings }, projectData: data));
            file.Write(bytes, 0, bytes.Length);
            using (var zip = new ZipArchive(file, ZipArchiveMode.Update, true))
            {
                var rels = zip.GetEntry("xl/_rels/workbook.xml.rels");
                string text;
                using (var reader = new StreamReader(rels.Open())) text = reader.ReadToEnd();
                rels.Delete();
                int id = 0;
                foreach (var (name, content) in parts)
                {
                    text = text.Replace("</Relationships>", "<Relationship Id=\"more" + id++ +
                        "\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/customXml\" Target=\"../customXml/" + name + "\"/></Relationships>");
                    if (content == null) continue;
                    using var part = zip.CreateEntry("customXml/" + name).Open();
                    part.Write(content, 0, content.Length);
                }
                using var writer = new StreamWriter(zip.CreateEntry("xl/_rels/workbook.xml.rels").Open());
                writer.Write(text);
            }
            file.Position = 0;
            var read = ProjectFileReader.Read(file, Format);
            Assert.Equal(FileOutcome.Read, read.Outcome);
            return read;
        }

        public static IEnumerable<object[]> OtherPrograms => new[]
        {
            new object[] { "windows-1256", new byte[] { 0xC7, 0xE1 }.Aggregate(Encoding.ASCII.GetBytes("<?xml version='1.0' encoding='windows-1256'?><a>"), (all, b) => all.Concat(new[] { b }).ToArray()).Concat(Encoding.ASCII.GetBytes("</a>")).ToArray() },
            new object[] { "UTF-16 without its mark", new UnicodeEncoding(false, false).GetBytes("<?xml version='1.0' encoding='utf-16'?><a/>") },
            new object[] { "a document type", Encoding.ASCII.GetBytes("<!DOCTYPE a><a/>") },
            new object[] { "not well formed", Encoding.ASCII.GetBytes("<a><b></a>") },
            new object[] { "empty", new byte[0] },
            new object[] { "not there", null },
        };

        [Theory]
        [MemberData(nameof(OtherPrograms))]
        public void AnotherProgramsPartNeverStopsASave(string what, byte[] part)
        {
            Assert.NotNull(what);
            Assert.Null(WithParts(null, ("item7.xml", part)).ProjectData);
            Assert.Equal(Logos, WithParts(Logos, ("item7.xml", part)).ProjectData);
        }

        [Fact]
        public void OurDamagedPartStopsASaveInAnyEncoding()
        {
            string cut = Logos.Replace("/>", "><png>");
            Assert.Equal("", WithParts(null, ("item7.xml", Encoding.UTF8.GetBytes(cut))).ProjectData);
            Assert.Equal("", WithParts(null, ("item7.xml", new UnicodeEncoding(false, false).GetBytes(cut))).ProjectData);
        }

        [Fact]
        public void TwoDocumentsAreDamageAndOneLinkedTwiceIsNot()
        {
            Assert.Equal("", WithParts(Logos, ("item7.xml", Encoding.UTF8.GetBytes(Logos))).ProjectData);
            Assert.Equal(Logos, WithParts(Logos, ("item1.xml", null)).ProjectData);
        }

        // Excel gives a document with the declaration of its own text, which is UTF-16.
        [Fact]
        public void ADocumentIsWrittenWithoutItsDeclaration()
        {
            byte[] file = ProjectFileWriter.Write(Format, new ProjectFileContent(new[] { Ducts(Own), Settings },
                projectData: "<?xml version=\"1.0\" encoding=\"utf-16\"?>\r\n" + Logos));
            Assert.Equal(ProjectDocument.Namespace, Part(file, "customXml/item1.xml").Name.NamespaceName);
            Assert.Equal(Logos, Read(file).ProjectData);
        }

        private static CellValue T(string text) => CellValue.FromText(text);

        private static CellValue N(double number) => CellValue.FromNumber(number);

        private static TableContent Ducts(string[] headers, params CellValue[][] rows) => new TableContent("ducts", "DuctX_Ducts", 4, headers, rows);

        private static readonly string[] Own = { "Mark", "Length", "Shape" };

        private static readonly TableContent Settings = new TableContent("settings", "DuctX_Settings", 4, new[] { "Cover" }, new[] { new[] { N(75) } });

        private static byte[] Write(TableContent ducts, ProjectFileResults results = null, string questions = null, bool date1904 = false) =>
            ProjectFileWriter.Write(Format, new ProjectFileContent(new[] { Settings, ducts }, results, questions, date1904));

        private static ProjectFileRead Read(byte[] file) => ProjectFileReader.Read(new MemoryStream(file), Format);

        private static XElement Part(byte[] file, string name)
        {
            using (var zip = new ZipArchive(new MemoryStream(file), ZipArchiveMode.Read))
            using (Stream part = zip.GetEntry(name).Open()) return XDocument.Load(part, LoadOptions.PreserveWhitespace).Root;
        }

        private static XElement Cell(XElement sheet, string at) => sheet.Descendants(Main + "c").SingleOrDefault(c => (string)c.Attribute("r") == at);

        // A cell's number format: "@" for text, null for none of its own.
        private static string FormatOf(byte[] file, XElement sheet, string at)
        {
            XElement styles = Part(file, "xl/styles.xml");
            string id = (string)styles.Element(Main + "cellXfs").Elements().ElementAt((int?)Cell(sheet, at)?.Attribute("s") ?? 0).Attribute("numFmtId");
            return id == "49" ? "@" : (string)styles.Element(Main + "numFmts").Elements().SingleOrDefault(f => (string)f.Attribute("numFmtId") == id)?.Attribute("formatCode");
        }

        // The number format each column of a table gives a new row, null for none.
        private static string[] NewRowFormats(byte[] file, int table)
        {
            XElement[] formats = Part(file, "xl/styles.xml").Element(Main + "dxfs").Elements().ToArray();
            return Part(file, "xl/tables/table" + table + ".xml").Descendants(Main + "tableColumn").Select(c => (int?)c.Attribute("dataDxfId"))
                .Select(id => id == null ? null : (string)formats[id.Value].Element(Main + "numFmt").Attribute("formatCode")).ToArray();
        }

        private static string Said(XElement sheet, string at) => Cell(sheet, at)?.Value;

        // ---- what is read back

        [Fact]
        public void Every_value_is_read_back_as_it_was_written()
        {
            CellValue[] values =
            {
                T("=1+1"), T("007"), T("1-01"), T("'quoted"), T("  spaces  "), T("a\nb"), T("a\r\nb"), T("a\rb"), T("tab\there"), T("_x0041_"), T("_x005F_x0041_"), T("_x0041_x0042_"), T("_x00_"),
                T("bell\u0007"), T("\uFFFF"), T("lone \uD83D here"), T("\uDE00\uD83D"), T("\U0001F600"), T("عمود خرسانة"), T("<&>\""), T("TRUE"), T(""), T(new string('\u0007', 6000)),
                N(0), N(0.1), N(1025.2), N(1.0 / 3), N(2.0 / 3), N(1e300), N(1e-300), N(-2.5), N(123456789012345680), N(865.57423), N(6.34364036E-06), CellValue.FromBoolean(true), CellValue.FromBoolean(false),
                CellValue.FromError(2000), CellValue.FromError(2007), CellValue.FromError(2015), CellValue.FromError(2023), CellValue.FromError(2029), CellValue.FromError(2036), CellValue.FromError(2042), CellValue.FromError(2043),
            };
            // Under a column of the product's, with a format, and under one nobody knows.
            ProjectFileRead read = Read(Write(Ducts(new[] { "Mark", "Own" }, values.Select(v => new[] { v, v }).ToArray())));

            Assert.Equal(FileOutcome.Read, read.Outcome);
            Assert.Null(read.ReadOnlyReason);
            Assert.Empty(read.Missing);
            Assert.Empty(read.Unread);
            Assert.Equal(values, read.Tables[0].Rows.Select(r => r[0]));
            Assert.Equal(values, read.Tables[0].Rows.Select(r => r[1]));
            Assert.Equal(N(75), Assert.Single(read.Tables[1].Rows)[0]);
        }

        [Theory]
        [InlineData(2045)]   // #SPILL!
        [InlineData(2050)]   // #CALC!
        [InlineData(2099)]   // none Excel has a name for
        public void An_error_a_file_has_no_name_for_is_VALUE_as_Excel_writes_it(int code)
            => Assert.Equal(CellValue.FromError(2015), Read(Write(Ducts(Own, new[] { T("D1"), CellValue.FromError(code), CellValue.Empty }))).Tables[0].Rows[0][1]);

        [Fact]
        public void Blank_rows_between_two_keep_their_place_and_the_table_keeps_its_row_in_the_sheet()
        {
            CellValue[] blank = new CellValue[3];
            foreach (int row in new[] { 1, 4, 12 })
            {
                TableContent ducts = Read(Write(new TableContent("ducts", "DuctX_Ducts", row, Own, new[] { new[] { T("D1"), N(1), default }, blank, new[] { T("D2"), N(2), default } }))).Tables[0];

                // Above row 4 there is no room for the title and the description.
                Assert.Equal(Math.Max(4, row), ducts.HeaderRow);
                Assert.Equal(new[] { T("D1"), CellValue.Empty, T("D2") }, ducts.Rows.Select(r => r[0]));
            }
        }

        [Fact]
        public void The_marks_come_back_and_an_answered_question_leaves_none()
        {
            string questions = "P1 → عمود\r\n_x0041_ " + new string('q', 8200);
            byte[] file = Write(Ducts(Own), questions: questions, date1904: true);

            Assert.Equal((questions, true), (Read(file).OpenQuestions, Read(file).Date1904));
            Assert.Equal("3", Part(file, "docProps/custom.xml").Elements().Single(p => (string)p.Attribute("name") == "DuctX.FileFormat").Value);
            Assert.NotNull(ProjectFileReader.Read(new MemoryStream(file), new ProjectFormat("DuctX", 2, Format.Tables)).ReadOnlyReason);

            byte[] answered = Write(Ducts(Own));
            Assert.Null(Read(answered).OpenQuestions);
            Assert.Single(Part(answered, "docProps/custom.xml").Elements());
            Assert.False(Read(answered).Date1904);
        }

        [Fact]
        public void The_same_content_gives_the_same_bytes() => Assert.Equal(Write(Ducts(Own, new[] { T("D1"), N(0.1), T("Round") }), Results()), Write(Ducts(Own, new[] { T("D1"), N(0.1), T("Round") }), Results()));

        // ---- the sheet

        [Fact]
        public void A_table_stands_on_its_sheet_as_a_new_one_does_in_a_workbook()
        {
            byte[] file = Write(Ducts(new[] { "Mark", "Length", "Shape", "Two\nlines" }, new[] { T("D1"), N(2.5), T("Round"), N(4) }, new[] { T("D2"), CellValue.Empty, CellValue.Empty, CellValue.Empty }));
            XElement sheet = Part(file, "xl/worksheets/sheet1.xml"), styles = Part(file, "xl/styles.xml"), table = Part(file, "xl/tables/table1.xml");

            Assert.Equal(new[] { "DuctX Ducts", "DuctX Settings" }, Part(file, "xl/workbook.xml").Descendants(Main + "sheet").Select(s => (string)s.Attribute("name")));
            Assert.Equal(("Ducts", "One row for each duct. Lengths in m. DuctX keeps only its own tables in this file.", null), (Said(sheet, "A1"), Said(sheet, "A2"), Said(sheet, "A3")));
            Assert.Equal(new[] { "Mark", "Length", "Shape", "Two\nlines" }, new[] { "A4", "B4", "C4", "D4" }.Select(at => Said(sheet, at)));
            Assert.Empty(Part(Write(new TableContent("ducts", "DuctX_Ducts", 60, Own, new CellValue[0][])), "xl/worksheets/sheet1.xml").Descendants(Main + "pane"));
            XElement pane = sheet.Descendants(Main + "pane").Single();
            Assert.Equal(("4", "A5", "frozen"), ((string)pane.Attribute("ySplit"), (string)pane.Attribute("topLeftCell"), (string)pane.Attribute("state")));
            Assert.Equal(("DuctX_Ducts", "A4:D6", "A4:D6"), ((string)table.Attribute("displayName"), (string)table.Attribute("ref"), (string)table.Element(Main + "autoFilter").Attribute("ref")));
            Assert.Equal("Two_x000A_lines", (string)table.Descendants(Main + "tableColumn").Last().Attribute("name"));

            // The product's format stands on its column's whole body, a blank cell too, and on no other.
            Assert.Equal(new[] { null, "0.000", "0.000", null, null }, new[] { "B4", "B5", "B6", "C5", "D5" }.Select(at => FormatOf(file, sheet, at)));
            Assert.Equal("1", (string)styles.Element(Main + "cellXfs").Elements().ElementAt((int)Cell(sheet, "D4").Attribute("s")).Element(Main + "alignment").Attribute("wrapText"));

            // And the table has them for the row a user types under it, where a mark such as 1-01 would become a date without its own.
            Assert.Equal(new[] { "@", "0.000", null, null }, NewRowFormats(file, 1));

            XElement list = sheet.Descendants(Main + "dataValidation").Single();
            Assert.Equal(("C5:C6", "warning", "\"Round,Flat \"\"oval\"\",A&B\""), ((string)list.Attribute("sqref"), (string)list.Attribute("errorStyle"), list.Value));

            // A width as the product gives it, 12.5 characters, is five pixels more in the file, as Excel writes it; one it does not give has room for the header.
            double[] widths = sheet.Descendants(Main + "col").Select(c => (double)c.Attribute("width") - 0.7109375).ToArray();
            Assert.Equal(12.5, widths[1], 6);
            Assert.All(widths.Zip(new[] { 4, 6, 5, 5 }, (width, letters) => width >= letters + 2), Assert.True);

            // Only the first sheet says it.
            Assert.Null(Said(Part(file, "xl/worksheets/sheet2.xml"), "A2"));
        }

        [Fact]
        public void An_empty_table_has_the_one_blank_row_Excel_needs_with_the_formats_and_the_list_of_the_first_row_typed()
        {
            byte[] file = Write(Ducts(Own));
            Assert.Equal("A4:C5", (string)Part(file, "xl/tables/table1.xml").Attribute("ref"));
            Assert.NotNull(Cell(Part(file, "xl/worksheets/sheet1.xml"), "B5").Attribute("s"));
            Assert.Equal("C5:C5", (string)Part(file, "xl/worksheets/sheet1.xml").Descendants(Main + "dataValidation").Single().Attribute("sqref"));
            Assert.Empty(Read(file).Tables[0].Rows);
        }

        [Fact]
        public void A_column_nobody_knows_is_written_whole_and_the_second_of_one_name_is_not_taken_for_the_products()
        {
            string[] headers = { "Grout", "Length", "length ", "Mark" };
            byte[] file = Write(Ducts(headers, new[] { T("C40"), N(1), N(2), T("D1") }));

            Assert.Equal(headers, Read(file).Tables[0].Headers);
            Assert.Equal(new[] { T("C40"), N(1), N(2), T("D1") }, Read(file).Tables[0].Rows[0]);
            XElement sheet = Part(file, "xl/worksheets/sheet1.xml");
            Assert.NotNull(Cell(sheet, "B5").Attribute("s"));
            Assert.Null(Cell(sheet, "C5").Attribute("s"));
        }

        // No workbook Excel saved has such headers; another program's can, and Excel would not open the file with them.
        [Fact]
        public void Blank_and_repeated_headers_get_names_of_their_own()
        {
            string[] names = { "A", "a3", "Column2", "Column3", "a2", "Column1" };
            byte[] file = Write(Ducts(new[] { "A", "a", "", "", "a2", "Column1" }, Enumerable.Range(1, 6).Select(i => N(i)).ToArray()));

            Assert.Equal(names, Read(file).Tables[0].Headers);
            Assert.Equal(names, new[] { "A4", "B4", "C4", "D4", "E4", "F4" }.Select(at => Said(Part(file, "xl/worksheets/sheet1.xml"), at)));
        }

        // What Excel asks of a workbook's parts, or it repairs the file or does not open it. CI has no Excel to say so.
        [Fact]
        public void The_parts_fit_together_as_the_format_asks()
        {
            byte[] file = Write(Ducts(Own, new[] { T("D1"), N(1), T("Round") }), Results(), "q");
            var order = new Dictionary<string, string[]>
            {
                ["worksheet"] = new[] { "sheetPr", "sheetViews", "cols", "sheetData", "dataValidations", "pageMargins", "pageSetup", "tableParts" },
                ["workbook"] = new[] { "workbookPr", "bookViews", "sheets", "definedNames" },
                ["styleSheet"] = new[] { "numFmts", "fonts", "fills", "borders", "cellStyleXfs", "cellXfs", "cellStyles", "dxfs" },
                ["table"] = new[] { "autoFilter", "tableColumns", "tableStyleInfo" },
            };
            var kinds = new Dictionary<string, string>
            {
                ["workbook"] = "spreadsheetml.sheet.main+xml", ["worksheet"] = "spreadsheetml.worksheet+xml", ["styleSheet"] = "spreadsheetml.styles+xml", ["table"] = "spreadsheetml.table+xml", ["Properties"] = "officedocument.custom-properties+xml",
            };
            string[] names;
            using (var zip = new ZipArchive(new MemoryStream(file), ZipArchiveMode.Read))
            {
                names = zip.Entries.Select(e => e.FullName).ToArray();
                Assert.All(zip.Entries, e => Assert.Equal(new DateTime(1980, 1, 1), e.LastWriteTime.DateTime));
            }
            Assert.Equal(names.Length, names.Distinct(StringComparer.OrdinalIgnoreCase).Count());
            Dictionary<string, string> types = Part(file, "[Content_Types].xml").Elements().Where(e => e.Name.LocalName == "Override").ToDictionary(e => ((string)e.Attribute("PartName")).Substring(1), e => (string)e.Attribute("ContentType"));

            foreach (string name in names.Where(n => n != "[Content_Types].xml" && !n.EndsWith(".rels", StringComparison.Ordinal)))
            {
                XElement root = Part(file, name);
                Assert.EndsWith(kinds[root.Name.LocalName], types[name]);
                types.Remove(name);
                if (!order.TryGetValue(root.Name.LocalName, out string[] asked)) continue;
                Assert.All(root.Elements(), e => Assert.Contains(e.Name.LocalName, asked));
                Assert.Equal(root.Elements().Select(e => e.Name.LocalName), asked.Where(a => root.Elements().Any(e => e.Name.LocalName == a)));
            }
            Assert.Empty(types);

            // Each link leads to a part, each part but the first has a link to it, and what a part names it has.
            var linked = new List<string>();
            foreach (string links in names.Where(n => n.EndsWith(".rels", StringComparison.Ordinal)))
            {
                string folder = links.Substring(0, links.IndexOf("_rels/", StringComparison.Ordinal));
                XElement[] all = Part(file, links).Elements().ToArray();
                Assert.Equal(all.Length, all.Select(l => (string)l.Attribute("Id")).Distinct().Count());
                linked.AddRange(all.Select(l => new Uri(new Uri("http://x/" + folder), (string)l.Attribute("Target")).AbsolutePath.Substring(1)));
                if (folder.Length == 0) continue;
                XElement from = Part(file, folder + links.Substring(folder.Length + 6).Replace(".rels", ""));
                XNamespace r = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
                Assert.All(from.Descendants().Attributes(r + "id"), id => Assert.Contains(all, l => (string)l.Attribute("Id") == id.Value));
            }
            Assert.Equal(names.Where(n => n != "[Content_Types].xml" && !n.EndsWith(".rels", StringComparison.Ordinal)).OrderBy(n => n, StringComparer.Ordinal), linked.OrderBy(n => n, StringComparer.Ordinal));

            XElement[] sheets = names.Where(n => n.StartsWith("xl/worksheets/sheet", StringComparison.Ordinal)).Select(n => Part(file, n)).ToArray(), tables = names.Where(n => n.StartsWith("xl/tables/", StringComparison.Ordinal)).Select(n => Part(file, n)).ToArray();
            Assert.Equal(4, tables.Select(t => (string)t.Attribute("id")).Distinct().Count());
            Assert.Equal(4, tables.Select(t => ((string)t.Attribute("name")).ToUpperInvariant()).Distinct().Count());

            // Two sheets chosen together take what is typed in either.
            Assert.Single(sheets.SelectMany(s => s.Descendants(Main + "sheetView")), v => v.Attribute("tabSelected") != null);
            Assert.All(sheets.SelectMany(s => s.Descendants(Main + "row")), row => Assert.Equal(row.Elements().Select(c => (string)c.Attribute("r")).OrderBy(c => c.Length).ThenBy(c => c, StringComparer.Ordinal), row.Elements().Select(c => (string)c.Attribute("r"))));
            int styles = Part(file, "xl/styles.xml").Element(Main + "cellXfs").Elements().Count();
            Assert.All(sheets.SelectMany(s => s.Descendants(Main + "c")).Attributes("s"), s => Assert.InRange((int)s, 0, styles - 1));
        }

        // .NET Framework reads some numbers one bit off, so the text is held to the number itself and not to what is read back.
        [Theory]
        [InlineData(0.1, "0.10000000000000001")]
        [InlineData(245.77115860105081, "245.77115860105081")]
        [InlineData(-2.5, "-2.5")]
        [InlineData(1200, "1200")]
        [InlineData(double.MaxValue, "1.7976931348623157E+308")]
        public void A_number_is_written_with_every_digit_it_has(double number, string expected) => Assert.Equal(expected, WorkbookWriter.Number(number));

        // Excel reads 15 digits of a number in a formula and cuts the rest off: with all of them, 1908.0999999999999, the total would be another
        // number there and the sheet's stamp would say that somebody changed it.
        [Theory]
        [InlineData(1908.1, 1908.1)]
        [InlineData(6554.400000000001, 6554.4)]
        [InlineData(1.0 / 3, 0.333333333333333)]
        [InlineData(1e300, 1e300)]
        [InlineData(double.MaxValue, double.MaxValue)]
        public void A_total_holds_the_digits_a_formula_can(double total, double held) => Assert.Equal(held, WorkbookWriter.InFormula(total));

        // Pieces that look like an escape, begin one or are one, side by side in every order.
        [Fact]
        public void No_text_and_no_header_is_read_back_as_another()
        {
            string[] pieces = { "_", "x", "1200", "_x1200", "_x1200_", "_x005F_", "\r", "\n", "\t", "\u0007", "\uD83D", "\uDE00", "a" };
            string[] texts = pieces.SelectMany(a => pieces.SelectMany(b => pieces.Select(c => a + b + c))).Distinct().ToArray();
            foreach (IGrouping<int, string> some in texts.Select((text, i) => (text, i)).GroupBy(t => t.i / 200, t => t.text))
            {
                // Headers alike but for their case or a number get names of their own, so each has one that no other is like.
                string[] headers = some.Select((text, i) => text + "|" + i.ToString(CultureInfo.InvariantCulture)).ToArray();
                TableContent ducts = Read(Write(Ducts(headers, some.Select(T).ToArray()))).Tables[0];

                Assert.Equal(some, ducts.Rows[0].Select(v => v.Text));
                Assert.Equal(headers, ducts.Headers);
            }
        }

        // ---- the result sheets

        private static ResultSheetSet Sheets(string name = "DuctX Schedule", bool calculated = true)
        {
            var schedule = new ResultTable("DuctX_Schedule", new[] { new ResultColumn("Mark", ResultColumnKind.Text), new ResultColumn("Mass", ResultColumnKind.Number, "#,##0.0"), new ResultColumn("Count", ResultColumnKind.Number) },
                calculated ? new[] { new[] { T("007"), N(1849.6), N(4) }, new[] { T("D2"), N(681.8), CellValue.Empty } } : new CellValue[0][], calculated ? new[] { T("Total"), N(2531.4000000000005), CellValue.Empty } : null);   // a sum has such a tail
            var sizes = new ResultTable("DuctX_Sizes", new[] { new ResultColumn("Size", ResultColumnKind.Text) }, new[] { new[] { T("=S1") } });
            return new ResultSheetSet(new ResultStamp("DuctX results", new DateTimeOffset(2026, 12, 26, 17, 0, 0, TimeSpan.FromHours(3)), "1.2.3", 1, "Ducts.xlsx", "Written by DuctX. Edits here are lost."),
                new[] { new ResultSheet(name, new[] { new ResultBlock("Schedule", new[] { calculated ? "Masses in kg." : "Not calculated: D1 has no length." }, schedule), new ResultBlock("Sizes", null, sizes) },
                                        new ResultPageSetup(ResultOrientation.Landscape, repeatHeaderOf: "DuctX_Schedule")) });
        }

        private static ProjectFileResults Results(ResultSheetSet sheets = null) => new ProjectFileResults(sheets ?? Sheets(), new string('a', 64), new Hasher());

        // The sheet as today's result writer finds it in an open workbook, read here from the file.
        private static (ExistingSheet Sheet, List<ResultTableCells> Tables) Found(byte[] file, int number, params int[] tables)
        {
            XElement sheet = Part(file, "xl/worksheets/sheet" + number + ".xml");
            object[,] Range(int top, int left, int bottom, int right)
            {
                var cells = new object[bottom - top + 1, right - left + 1];
                for (int r = top; r <= bottom; r++)
                    for (int c = left; c <= right; c++)
                    {
                        XElement cell = Cell(sheet, (char)('A' + c - 1) + r.ToString(CultureInfo.InvariantCulture));
                        if (cell == null || !cell.HasElements) continue;
                        cells[r - top, c - left] = (string)cell.Attribute("t") == "inlineStr" ? cell.Value : (object)double.Parse(cell.Element(Main + "v").Value, CultureInfo.InvariantCulture);
                    }
                return cells;
            }

            var found = new List<ExistingTable>();
            var read = new List<ResultTableCells>();
            foreach (XElement table in tables.Select(t => Part(file, "xl/tables/table" + t + ".xml")))
            {
                string[] ends = ((string)table.Attribute("ref")).Split(':');
                int top = int.Parse(ends[0].Substring(1), CultureInfo.InvariantCulture), bottom = int.Parse(ends[1].Substring(1), CultureInfo.InvariantCulture), right = ends[1][0] - 'A' + 1;
                string name = (string)table.Attribute("displayName");
                found.Add(new ExistingTable(name, top, 1, table.Descendants(Main + "tableColumn").Select(c => (string)c.Attribute("name")).ToList(), bottom, table.Attribute("totalsRowCount") != null));
                read.Add(new ResultTableCells(name, bottom - top + 1, right, Range(top, 1, bottom, right)));
            }
            return (new ExistingSheet("DuctX Schedule", Range(1, 1, 7, 3), found, 30), read);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_result_sheet_is_one_todays_result_writer_knows_as_its_own_and_unchanged(bool calculated)
        {
            ResultSheetSet sheets = Sheets(calculated: calculated);
            byte[] file = Write(Ducts(Own), Results(sheets));
            (ExistingSheet found, List<ResultTableCells> tables) = Found(file, 3, 3, 4);

            ResultStampRead stamp = ResultStampRead.TryRead(found.StampValue2, "DuctX results", out bool owned);
            Assert.True(owned);
            Assert.Equal((new string('a', 64), "Ducts.xlsx"), (stamp.InputFingerprint, stamp.WorkbookName));
            Assert.Equal(ResultFingerprints.Of(tables, new Hasher()), stamp.OutputFingerprint);

            // The next write of the same results keeps both tables, and refuses nothing.
            ResultSheetPlan plan = ResultSheetPlanner.Plan(sheets.Stamp, sheets.Sheets[0], new WorkbookNames(new[] { found.Name }, found.Tables.Select(t => new mbi.platform.editing.WorkbookTable(t.Name, found.Name)).ToList(), new string[0]), name => found, hasher: new Hasher());
            Assert.Null(plan.Refusal);
            Assert.Equal(2, plan.KeptTables.Count);
            Assert.Empty(plan.RowChanges);

            XElement sheet = Part(file, "xl/worksheets/sheet3.xml");
            Assert.Contains(sheet.Descendants(Main + "c"), c => c.Value == (calculated ? "Masses in kg." : "Not calculated: D1 has no length."));
        }

        [Fact]
        public void A_totals_row_and_the_page_are_in_the_forms_Excel_writes()
        {
            byte[] file = Write(Ducts(Own), Results());
            XElement table = Part(file, "xl/tables/table3.xml"), sheet = Part(file, "xl/worksheets/sheet3.xml");
            int last = int.Parse(((string)table.Attribute("ref")).Split(':')[1].Substring(1), CultureInfo.InvariantCulture), top = last - 3;

            Assert.Equal(("1", "A" + top + ":C" + (last - 1)), ((string)table.Attribute("totalsRowCount"), (string)table.Element(Main + "autoFilter").Attribute("ref")));
            XElement[] columns = table.Descendants(Main + "tableColumn").ToArray();
            Assert.Equal(("Total", null, null), ((string)columns[0].Attribute("totalsRowLabel"), (string)columns[0].Attribute("totalsRowFunction"), columns[0].Element(Main + "totalsRowFormula")));
            Assert.Equal(("custom", "2531.4"), ((string)columns[1].Attribute("totalsRowFunction"), columns[1].Element(Main + "totalsRowFormula").Value));
            Assert.Equal(("2531.4", "2531.4000000000001"), (Cell(sheet, "B" + last).Element(Main + "f").Value, Cell(sheet, "B" + last).Element(Main + "v").Value));
            Assert.Null(Part(file, "xl/tables/table4.xml").Attribute("totalsRowCount"));

            // The stamp, the headers and the text column are text, so that a mark such as 007 typed there later stays one; a number has its own format.
            Assert.Equal(new[] { "@", "@", "@", "@", "#,##0.0", "#,##0.0", null },
                         new[] { "C3", "B" + top, "A" + (top + 1), "A" + last, "B" + (top + 1), "B" + last, "C" + (top + 1) }.Select(at => FormatOf(file, sheet, at)));
            Assert.Equal(new[] { "@", "#,##0.0", null }, NewRowFormats(file, 3));

            Assert.Equal(("landscape", "0"), ((string)sheet.Element(Main + "pageSetup").Attribute("orientation"), (string)sheet.Element(Main + "pageSetup").Attribute("fitToHeight")));
            Assert.Equal("1", (string)sheet.Element(Main + "sheetPr").Element(Main + "pageSetUpPr").Attribute("fitToPage"));
            XElement title = Part(file, "xl/workbook.xml").Descendants(Main + "definedName").Single();
            Assert.Equal(("_xlnm.Print_Titles", "2", "'DuctX Schedule'!$" + top + ":$" + top), ((string)title.Attribute("name"), (string)title.Attribute("localSheetId"), title.Value));
        }

        [Fact]
        public void The_results_are_never_read_as_input_and_their_sheet_takes_a_free_name()
        {
            byte[] file = Write(Ducts(Own, new[] { T("D1"), N(1), CellValue.Empty }), Results(Sheets("DuctX Ducts")));

            Assert.Equal(new[] { "DuctX Ducts", "DuctX Settings", "DuctX Ducts (2)" }, Part(file, "xl/workbook.xml").Descendants(Main + "sheet").Select(s => (string)s.Attribute("name")));
            Assert.Equal(new[] { "ducts", "settings" }, Read(file).Tables.Select(t => t.TableId));
            Assert.Single(Read(file).Tables[0].Rows);
        }

        // ---- what is refused

        [Fact]
        public void What_Excel_would_not_open_is_refused_with_the_cell_and_the_reason()
        {
            CellValue[] Row(int length) => new[] { T("D1"), CellValue.Empty, T(new string('x', length)) };
            string Refusal(TableContent ducts) => ProjectFileWriter.Refusal(Format, new ProjectFileContent(new[] { ducts, Settings }));

            Assert.Null(Refusal(Ducts(Own, Row(32767))));
            Assert.Null(Refusal(Ducts(new[] { new string('h', 255) })));
            Assert.Equal("DuctX Ducts, Shape in row 6: the text has 32,768 characters, and an .xlsx file holds at most 32,767. Shorten it, then save again.", Refusal(Ducts(Own, Row(1), Row(32768))));
            Assert.StartsWith("DuctX Ducts, the column that starts with 'hhh", Refusal(Ducts(new[] { new string('h', 256) })));

            // The second of two alike gets a number at its end, which is one letter too many.
            Assert.Contains("256", Refusal(Ducts(new[] { new string('h', 255), new string('h', 255) })));
            Assert.Contains("32,768", Assert.Throws<ArgumentException>(() => Write(Ducts(Own, Row(32768)))).Message);
        }

        [Fact]
        public void A_table_missing_or_unknown_is_the_callers_mistake()
        {
            var other = new TableContent("pipes", "Pipes", 4, new[] { "Mark" }, new CellValue[0][]);
            Assert.Throws<ArgumentException>(() => ProjectFileWriter.Write(Format, new ProjectFileContent(new[] { Settings })));
            Assert.Throws<ArgumentException>(() => ProjectFileWriter.Write(Format, new ProjectFileContent(new[] { Settings, Ducts(Own), other })));
            Assert.Throws<ArgumentException>(() => new ProjectFileContent(new[] { Settings, Settings }));
            Assert.Throws<ArgumentException>(() => new ProjectFileContent(new TableContent[] { null }));
            Assert.Throws<ArgumentException>(() => new ProjectFileResults(Sheets(), "abc", new Hasher()));
            Assert.Throws<ArgumentNullException>(() => ProjectFileWriter.Write(null, new ProjectFileContent(new[] { Settings })));
            Assert.Throws<ArgumentNullException>(() => ProjectFileWriter.Write(Format, null));
            TableSchema ducts = Format.Tables[0];
            Assert.Throws<ArgumentException>(() => new ProjectFormat("DuctX", 1, new[] { ducts, new TableSchema("two", "Two", new string[0], ducts.Columns, ducts.Layout) }));
        }
    }
}
