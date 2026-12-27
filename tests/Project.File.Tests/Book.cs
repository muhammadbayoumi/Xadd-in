using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using mbi.platform.editing;
using mbi.platform.projects;
using mbi.project.file;

namespace Project.File.Tests
{
    /// <summary>
    /// A small workbook made of its parts as text, each of which a test can change. The parts are what Excel 16 wrote on 2026-12-26 for a
    /// made-up table, without what no reader needs: Piles in A4:C9, with two rows filled and a blank one between them.
    /// </summary>
    internal sealed class Book
    {
        internal const string Links = "_rels/.rels", Custom = "docProps/custom.xml", Workbook = "xl/workbook.xml", WorkbookLinks = "xl/_rels/workbook.xml.rels",
            Sheet = "xl/worksheets/sheet1.xml", SheetLinks = "xl/worksheets/_rels/sheet1.xml.rels", Strings = "xl/sharedStrings.xml", Table = "xl/tables/table1.xml";

        private const string Office = "http://schemas.openxmlformats.org/officeDocument/2006/", Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

        internal readonly Dictionary<string, string> Parts = new Dictionary<string, string>
        {
            [Links] = Relationships(("rId1", "officeDocument", "xl/workbook.xml"), ("rId4", "custom-properties", "docProps/custom.xml")),
            [Custom] = "<Properties xmlns=\"" + Office + "custom-properties\" xmlns:vt=\"" + Office + "docPropsVTypes\"></Properties>",
            [Workbook] = "<workbook xmlns=\"" + Main + "\" xmlns:r=\"" + Office + "relationships\"><workbookPr filterPrivacy=\"1\"/><sheets><sheet name=\"Piles\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>",
            [WorkbookLinks] = Relationships(("rId1", "worksheet", "worksheets/sheet1.xml"), ("rId4", "sharedStrings", "sharedStrings.xml")),
            [SheetLinks] = Relationships(("rId1", "table", "../tables/table1.xml")),
            [Strings] = "<sst xmlns=\"" + Main + "\"><si><t>Piles</t></si><si><t>Mark</t></si><si><t>Length</t></si><si><t>Note</t></si><si><t>P1</t></si><si><t>P2</t></si></sst>",
            [Table] = "<table xmlns=\"" + Main + "\" id=\"1\" name=\"Mbi_Piles\" displayName=\"Mbi_Piles\" ref=\"A4:C9\" totalsRowShown=\"0\"><autoFilter ref=\"A4:C9\"/>" +
                      "<tableColumns count=\"3\"><tableColumn id=\"1\" name=\"Mark\"/><tableColumn id=\"2\" name=\"Length\"/><tableColumn id=\"3\" name=\"Note\"/></tableColumns></table>",
        };

        internal Book()
        {
            Rows("<row r=\"1\" spans=\"1:9\"><c r=\"A1\" t=\"s\"><v>0</v></c></row>" +
                 "<row r=\"4\"><c r=\"A4\" t=\"s\"><v>1</v></c><c r=\"B4\" t=\"s\"><v>2</v></c><c r=\"C4\" t=\"s\"><v>3</v></c></row>" +
                 "<row r=\"5\"><c r=\"A5\" t=\"s\"><v>4</v></c><c r=\"B5\"><v>10.25</v></c></row>" +
                 "<row r=\"7\"><c r=\"A7\" t=\"s\"><v>5</v></c><c r=\"B7\" s=\"3\"><v>12</v></c></row>");
        }

        /// <summary>The product the tests read for: Piles, and Settings, which starts with a row.</summary>
        internal static ProjectFormat Format(int version = 1) => new ProjectFormat("DuctX", version, new[]
        {
            new TableSchema("piles", "mbi_piles", new[] { "Mark" }, new[]
            {
                new ColumnSpec("Mark", ColumnType.Text, required: true), new ColumnSpec("Length", ColumnType.Number, required: true), new ColumnSpec("Note", ColumnType.Text, required: false),
            }, new TableSheetLayout("Piles")),
            new TableSchema("settings", "Mbi_Settings", new string[0], new[]
            {
                new ColumnSpec("Cover", ColumnType.Number, required: false), new ColumnSpec("Code", ColumnType.Text, required: false),
            }, new TableSheetLayout("Settings")),
        }, new Dictionary<string, IReadOnlyList<IReadOnlyDictionary<string, CellValue>>>
        {
            ["settings"] = new[] { new Dictionary<string, CellValue> { ["Cover"] = CellValue.FromNumber(75) } },
        });

        internal static string Relationships(params (string Id, string Type, string Target)[] links) =>
            "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
            string.Concat(links.Select(l => "<Relationship Id=\"" + l.Id + "\" Type=\"" + Office + "relationships/" + l.Type + "\" Target=\"" + l.Target + "\"/>")) + "</Relationships>";

        /// <summary>The sheet's rows.</summary>
        internal Book Rows(string rows) => With(Sheet, "<worksheet xmlns=\"" + Main + "\"><dimension ref=\"A1:C9\"/><sheetData>" + rows + "</sheetData><pageMargins left=\"0.7\"/></worksheet>");

        /// <summary>One cell under Length on row 5, beside a mark.</summary>
        internal Book Length(string cell) => Rows("<row r=\"5\"><c r=\"A5\" t=\"s\"><v>4</v></c>" + cell + "</row>");

        internal Book With(string part, string text)
        {
            Parts[part] = text;
            return this;
        }

        internal Book Change(string part, string from, string to)
        {
            if (!Parts[part].Contains(from)) throw new ArgumentException("'" + from + "' is not in " + part);
            return With(part, Parts[part].Replace(from, to));
        }

        internal Book Without(string part)
        {
            Parts.Remove(part);
            return this;
        }

        internal Book Property(string name, string value) => Change(Custom, "</Properties>", "<property fmtid=\"{D5CDD505-2E9C-101B-9397-08002B2CF9AE}\" pid=\"2\" name=\"" + name + "\">" + value + "</property></Properties>");

        internal MemoryStream Save(Func<string, string> named = null, bool packed = true)
        {
            var file = new MemoryStream();
            using (var zip = new ZipArchive(file, ZipArchiveMode.Create, leaveOpen: true))
            {
                foreach (KeyValuePair<string, string> part in Parts)
                {
                    using (var writer = new StreamWriter(zip.CreateEntry(named == null ? part.Key : named(part.Key), packed ? CompressionLevel.Optimal : CompressionLevel.NoCompression).Open(), new UTF8Encoding(false)))
                        writer.Write("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\r\n" + part.Value);
                }
            }
            file.Position = 0;
            return file;
        }

        internal ProjectFileRead Read(int version = 1) => ProjectFileReader.Read(Save(), Format(version));

        /// <summary>The piles as text: a kind and a value for each cell.</summary>
        internal static string Text(ProjectFileRead read) => string.Join("\n", read.Tables[0].Rows.Select(r => string.Join("|", r.Select(c => c.Kind == CellKind.Empty ? "" : c.Kind + " " + c))));
    }
}
