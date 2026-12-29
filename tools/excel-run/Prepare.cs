using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.modules;
using mbi.platform.projects;
using mbi.window.core;
using mbi.window.pages;

namespace mbi.excelrun
{
    /// <summary>Makes the folder of copies, from the repository's own cases, with no Excel; and checks it with the build.</summary>
    internal static class Prepare
    {
        internal const string Made = "made", Work = "work", OurSheet = "by-our-writer.xlsx", Starter = "starter.xlsx";

        private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        internal static int Make(string repository, string folder)
        {
            string cases = Path.Combine(repository, "docs", "rebarx", "cases");
            if (!Directory.Exists(cases)) throw new StopException("There are no cases in " + cases + ".");
            folder = Path.Combine(Path.GetFullPath(folder ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "xadd-excel-run")), DateTime.Now.ToString("yyyy-MM-dd-HHmmss"));
            foreach (string cloud in new[] { "OneDrive", "OneDriveConsumer", "OneDriveCommercial" }.Select(Environment.GetEnvironmentVariable).Where(p => !string.IsNullOrEmpty(p)))
                if (folder.StartsWith(cloud, StringComparison.OrdinalIgnoreCase)) throw new StopException("That is in OneDrive's folder: " + folder);
            Directory.CreateDirectory(Path.Combine(folder, Made));
            Directory.CreateDirectory(Path.Combine(folder, Work));
            string At(string name) => Path.Combine(folder, name);
            string Case(string id) => Path.Combine(cases, id, id + ".xlsx");
            foreach (var copy in new[] { ("A", "12-three-types"), ("B", "01-simple-pile"), ("C", "11-four-sections"), ("D", "01-simple-pile"), ("E", "26-pitch-rounded-down"), ("H", "01-simple-pile") })
                File.Copy(Case(copy.Item2), At(copy.Item1 + ".xlsx"));
            Blank(At("P.xlsx"));
            Blank(At(Path.Combine(Made, Starter)));

            var logged = new List<string>();
            using (var addin = new AddIn(null, logged.Add))
            using (var desk = new Desk(addin, null, null, null))
            {
                TableSchema piles = addin.Product.Format.Tables.First(t => t.DefaultName.EndsWith("Piles", StringComparison.Ordinal) && t.Columns.Any(c => c.Header == "Easting"));

                // F: six piles. Its filter is made by Excel, as the run's first step.
                SaveAs(desk, Case("12-three-types"), At("F.xlsx"), one =>
                {
                    var rows = one.Edits.Current.Tables[piles.TableId].Rows.Skip(6).Select(r => new RowRef(r.Key, r.SheetRow)).ToList();
                    return b => { foreach (RowRef row in rows) b.DeleteRow(piles.TableId, row); };
                });

                // G: 3,000 piles, each like the first, a metre and a half apart.
                SaveAs(desk, Case("12-three-types"), At("G.xlsx"), one =>
                {
                    TableSnapshot table = one.Edits.Current.Tables[piles.TableId];
                    RowSnapshot like = table.Rows[0];
                    int have = table.Rows.Count, at = table.BodyRowCount;
                    return b =>
                    {
                        for (int i = have; i < 3000; i++)
                        {
                            var cells = table.Headers.Where(h => !like[h].IsBlank).ToDictionary(h => h, h => like[h]);
                            cells["Pile"] = CellValue.FromText("G" + (i + 1));
                            cells["Easting"] = CellValue.FromNumber(1000 + 1.5 * (i % 60));
                            cells["Northing"] = CellValue.FromNumber(2000 + 1.5 * (i / 60));
                            b.InsertRow(piles.TableId, at, cells);
                        }
                    };
                });

                // Step 5: the file with its printed sheets, and the PDF of the same schedules, both ours.
                OpenProject ours = SaveAs(desk, Case("12-three-types"), At(Path.Combine(Made, OurSheet)), null);
                Pdfs(ours, addin.Log, Path.Combine(folder, Made));
            }
            File.SetAttributes(At("H.xlsx"), File.GetAttributes(At("H.xlsx")) | FileAttributes.ReadOnly);
            foreach (string line in logged) Console.WriteLine("logged: " + line);
            Console.WriteLine(folder);
            return 0;
        }

        // Opens a case, changes it, and saves it under another name, all as the window does.
        private static OpenProject SaveAs(Desk desk, string from, string to, Func<OpenProject, Action<EditBatch>> change)
        {
            string copy = Path.Combine(Path.GetDirectoryName(to), "~" + Path.GetFileName(to));
            File.Copy(from, copy);
            ProjectActions one = desk.Open(copy);
            if (change != null) desk.Change(one.Project, change(one.Project));
            desk.Names.Enqueue(to);
            string said = desk.Press(one, one.SaveAs);
            if (!File.Exists(to)) throw new StopException(Path.GetFileName(to) + " was not made: " + said);
            File.Delete(copy);
            return one.Project;
        }

        // The exporter and what it reads are RebarX's own, internal to the build.
        private static void Pdfs(OpenProject project, IModuleLog log, string folder)
        {
            object read = project.Work.GetType().GetProperty("Read", All).GetValue(project.Work);
            Type sheets = read.GetType().Assembly.GetType("mbi.rebarx.ui.RebarXSheets", false) ?? project.Work.GetType().Assembly.GetType("mbi.rebarx.ui.RebarXSheets", true);
            object made = sheets.GetMethod("Of", All).Invoke(null, new[] { read, log });
            Type exporter = typeof(mbi.rebarx.ui.RebarXModule).Assembly.GetType("mbi.rebarx.ui.RebarXExport", true);
            ConstructorInfo makes = exporter.GetConstructors(All).Single(c => !c.IsStatic);
            object export = makes.Invoke(new object[] { new Saves(folder), log }.Concat(Enumerable.Repeat<object>(null, makes.GetParameters().Length - 2)).ToArray());
            foreach (string mark in Marks(project))
                if (exporter.GetMethod("Run", All).Invoke(export, new object[] { false, made, mark, "Run", null }) == null) throw new StopException("Our own PDF of " + mark + " was not written.");
        }

        internal static IReadOnlyList<string> Marks(OpenProject project)
        {
            TableSnapshot types = project.Edits.Current.Tables["PileTypes"];
            return types.Rows.Select(r => r[types.Headers[0]].Text).Where(m => !string.IsNullOrWhiteSpace(m)).ToList();
        }

        /// <summary>How many pages a PDF has, by its own page objects; packed ones are opened.</summary>
        internal static int PagesOf(string pdf)
        {
            byte[] bytes = File.ReadAllBytes(pdf);
            Encoding latin = Encoding.GetEncoding(28591);
            string text = latin.GetString(bytes);
            int count = Regex.Matches(text, @"/Type\s*/Page(?![a-zA-Z])").Count;
            foreach (Match stream in Regex.Matches(text, @"/ObjStm.*?stream\r?\n", RegexOptions.Singleline))
            {
                try
                {
                    using (var packed = new DeflateStream(new MemoryStream(bytes, stream.Index + stream.Length + 2, bytes.Length - stream.Index - stream.Length - 2), CompressionMode.Decompress))
                    using (var open = new MemoryStream())
                    {
                        packed.CopyTo(open);
                        count += Regex.Matches(latin.GetString(open.ToArray()), @"/Type\s*/Page(?![a-zA-Z])").Count;
                    }
                }
                catch (InvalidDataException) { }
            }
            return count;
        }

        private sealed class Saves : IDialogs
        {
            private readonly string _folder;
            internal Saves(string folder) => _folder = folder;
            public string SaveFile(string title, string fileName, string filter) => Path.Combine(_folder, fileName);
            public void Error(string title, string message) => throw new StopException(title + ": " + message);
            public void Inform(string title, string message) { }
            public void Warn(string title, string message) { }
            public void Success(string title, string message) { }
            public bool Confirm(string title, string message, string label) => true;
            public bool Confirm(string title, string message, string label, ButtonEmphasis emphasis) => true;
        }

        // A workbook with one empty sheet, as Excel's own new one has no table either.
        private static void Blank(string path)
        {
            using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
            {
                void Part(string name, string text)
                {
                    using (var writer = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false))) writer.Write("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\n" + text);
                }
                const string types = "application/vnd.openxmlformats-officedocument.spreadsheetml.", links = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
                Part("[Content_Types].xml", "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>"
                    + "<Override PartName=\"/xl/workbook.xml\" ContentType=\"" + types + "sheet.main+xml\"/><Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"" + types + "worksheet+xml\"/></Types>");
                Part("_rels/.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"" + links + "/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
                Part("xl/_rels/workbook.xml.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"" + links + "/worksheet\" Target=\"worksheets/sheet1.xml\"/></Relationships>");
                Part("xl/workbook.xml", "<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"" + links + "\"><sheets><sheet name=\"Sheet1\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
                Part("xl/worksheets/sheet1.xml", "<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetData/></worksheet>");
            }
        }

        /// <summary>All that can be tried without Excel: the build's libraries and classes, the copies, and a save by the desk.</summary>
        internal static int Check(string copies)
        {
            int wrong = 0;
            // On a hidden desktop nobody reads the console, so the same lines stand in a file too.
            string written = Path.Combine(copies, "check-" + DateTime.Now.ToString("HHmmss") + ".txt");
            void Line(string text)
            {
                Console.WriteLine(text);
                File.AppendAllText(written, text + "\r\n");
            }
            void Say(string what, bool isRight, string seen)
            {
                if (!isRight) wrong++;
                Line((isRight ? "ok     " : "WRONG  ") + what + ": " + seen);
            }
            foreach (string name in new[] { "A", "B", "C", "D", "E", "F", "G", "H", "P" })
                Say(name, File.Exists(Path.Combine(copies, name + ".xlsx")), File.Exists(Path.Combine(copies, name + ".xlsx")) ? Report.HashOf(Path.Combine(copies, name + ".xlsx")).Substring(0, 16) : "missing");
            Say("H is marked read-only", (File.GetAttributes(Path.Combine(copies, "H.xlsx")) & FileAttributes.ReadOnly) != 0, File.GetAttributes(Path.Combine(copies, "H.xlsx")).ToString());
            var logged = new List<string>();
            using (var addin = new AddIn(null, logged.Add))
            {
                Say("the add-in's classes", addin.Missing() == null, addin.Missing() ?? "ShellHostServices, ExcelTableStore, ExcelResultSheets, BooksOf, ExcelAnchorSource");
                foreach (Assembly one in AppDomain.CurrentDomain.GetAssemblies().Where(a => a.GetName().Name.StartsWith("mbi", StringComparison.Ordinal)))
                    Say(one.GetName().Name + " is the build's", Path.GetDirectoryName(one.Location).Equals(Program.Build.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase), one.Location);
                foreach (string header in new[] { Steps.LegalOwner, Steps.UnitColumn, "Pile", "Easting", "Northing", "Cap", "Stock length", "Count", "Bar" })
                {
                    TableSchema table = addin.Product.Format.Tables.FirstOrDefault(t => t.Columns.Any(c => c.Header == header));
                    Say("the column " + header, table != null, table == null ? "no table has it" : table.DefaultName);
                }
                string trial = Path.Combine(copies, Work, "check-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".xlsx");
                File.Copy(Path.Combine(copies, "B.xlsx"), trial);
                using (var desk = new Desk(addin, null, null, null))
                {
                    ProjectActions one = desk.Open(trial);
                    foreach (string header in new[] { Steps.LegalOwner, Steps.UnitColumn })
                        Say("B's file lacks " + header, !Raw(trial).Contains("name=\"" + header + "\""), "looked for in its tables");
                    string before = Report.HashOf(trial);
                    desk.Change(one.Project, b => b.Set("PileTypes", Steps.FirstRow(one.Project, "PileTypes"), Steps.Diameter(one.Project), CellValue.FromNumber(1111)));
                    string said = desk.Press(one, one.Save);
                    Say("a save by the desk, with no Excel", said.StartsWith("Saved", StringComparison.Ordinal) && Report.HashOf(trial) != before, said);

                    // Step 6's changes, on a file: one form for each type, and one less after the last type went.
                    string six = Path.Combine(copies, Work, "check-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".xlsx");
                    File.Copy(Path.Combine(copies, "A.xlsx"), six);
                    one = desk.Open(six);
                    int types = Marks(one.Project).Count;
                    Steps.TwoBarsMore(addin, desk, one.Project);
                    said = desk.Press(one, one.Save);
                    Say("step 6's change of the bars, on a file", said.StartsWith("Saved", StringComparison.Ordinal) && Forms(six).Count == types, said + "; " + string.Join(", ", Forms(six)));
                    string last = Steps.LastTypeAway(desk, one.Project);
                    said = desk.Press(one, one.Save);
                    Say("step 6's type " + last + " taken away, on a file", said.StartsWith("Saved", StringComparison.Ordinal) && Forms(six).Count == types - 1 && !Forms(six).Any(f => f.Contains(last)), said + "; " + string.Join(", ", Forms(six)));

                    string three = Path.Combine(copies, Work, "check-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".xlsx");
                    File.Copy(Path.Combine(copies, "C.xlsx"), three);
                    one = desk.Open(three);
                    foreach (string header in new[] { Steps.LegalOwner, Steps.UnitColumn })
                    {
                        TableSchema table = addin.Product.Format.Tables.First(t => t.Columns.Any(c => c.Header == header));
                        TableSnapshot has = one.Project.Edits.Current.Tables[table.TableId];
                        Say("C lacks " + header + ", and its next edit has a column", !Raw(three).Contains("name=\"" + header + "\"") && has.Rows.Count > 0, Steps.PlainColumn(table, has, header) + ", " + has.Rows.Count + " row(s), keys: " + string.Join(", ", table.KeyHeaders));
                    }

                    foreach (var many in new[] { ("F", 6), ("G", 3000) })
                    {
                        string file = Path.Combine(copies, Work, "check-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".xlsx");
                        File.Copy(Path.Combine(copies, many.Item1 + ".xlsx"), file);
                        int piles = desk.Open(file).Project.Edits.Current.Tables["Piles"].Rows.Count;
                        Say(many.Item1 + "'s piles", piles == many.Item2, piles.ToString());
                    }
                }
            }
            string[] pdfs = Directory.GetFiles(Path.Combine(copies, Made), "*.pdf");
            Say("our own PDFs", pdfs.Any(p => p.Contains("Bar schedule")), string.Join(", ", pdfs.Select(p => Path.GetFileName(p) + " " + PagesOf(p) + " page(s)")));
            Say("the printed sheets of our writer's file", Forms(Path.Combine(copies, Made, OurSheet)).Count == pdfs.Count(p => p.Contains("Bar schedule")), string.Join(", ", Forms(Path.Combine(copies, Made, OurSheet))));

            // The watch, on this very program in Excel's place.
            foreach (var one in new[] { ("dialog", "showed a dialog"), ("quit", "ended by itself"), ("hang", "was over") })
            {
                string words;
                try { using (HiddenExcel.Of(typeof(Program).Assembly.Location, "fake " + one.Item1, 6)) words = "nothing stopped it"; }
                catch (StopException stop) { words = stop.Message; }
                Say("the watch on a program that comes to: " + one.Item1, words.Contains(one.Item2), words);
            }
            foreach (string line in logged) Line("logged: " + line);
            Line(wrong == 0 ? "All as it should be. Nothing here started Excel." : wrong + " wrong.");
            return wrong == 0 ? 0 : 1;
        }

        // The printed sheets of a file, by their names.
        private static List<string> Forms(string path)
        {
            using (ZipArchive zip = ZipFile.OpenRead(path))
            using (var reader = new StreamReader(zip.GetEntry("xl/workbook.xml").Open()))
                return Regex.Matches(reader.ReadToEnd(), "<(?:\\w+:)?sheet [^>]*name=\"([^\"]*)\"").Cast<Match>().Select(m => m.Groups[1].Value).Where(Steps.IsFormName).ToList();
        }

        // The names of the columns in a file's tables, as they stand there.
        private static string Raw(string path)
        {
            var text = new StringBuilder();
            using (ZipArchive zip = ZipFile.OpenRead(path))
                foreach (ZipArchiveEntry part in zip.Entries.Where(e => e.FullName.StartsWith("xl/tables/", StringComparison.Ordinal)))
                    using (var reader = new StreamReader(part.Open())) text.Append(reader.ReadToEnd());
            return text.ToString();
        }
    }
}
