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
        internal const string Made = "made", Work = "work", OurSheet = "by-our-writer.xlsx", LongSheet = "by-our-writer-long.xlsx", Starter = "starter.xlsx";

        private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        internal static int Make(string repository, string folder)
        {
            string cases = Path.Combine(repository, "docs", "rebarx", "cases");
            if (!Directory.Exists(cases)) throw new StopException("There are no cases in " + cases + ".");
            folder = Path.Combine(Path.GetFullPath(folder ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "xadd-excel-run")), DateTime.Now.ToString("yyyy-MM-dd-HHmmss"));
            Home.MustBeLocal(folder);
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

                OurSheets(desk, addin.Product, addin.Log, Case("12-three-types"), At(Made));
            }
            File.SetAttributes(At("H.xlsx"), File.GetAttributes(At("H.xlsx")) | FileAttributes.ReadOnly);
            Home.Write(folder);
            foreach (string line in logged) Console.WriteLine("logged: " + line);
            Console.WriteLine(folder);
            return 0;
        }

        /// <summary>Step 5's two files of one case, and our own PDFs of each. A test in CI makes them the same way.</summary>
        internal static void OurSheets(Desk desk, IProduct product, IModuleLog log, string from, string made)
        {
            // Step 5: the file with its printed sheets, and the PDF of the same schedules, both ours.
            OpenProject ours = SaveAs(desk, from, Path.Combine(made, OurSheet), null);
            Pdfs(ours, log, PdfsOf(Path.Combine(made, OurSheet)));

            // The same with one type of 24 zones of main bars, each of its own length, so that its schedule takes a second page.
            OpenProject many = SaveAs(desk, from, Path.Combine(made, LongSheet), one =>
            {
                TableSnapshot Zones(string of) => one.Edits.Current.Tables[product.Format.Tables.First(t => t.Columns.Any(c => c.Header == of) && t.Columns.Any(c => c.Header == "Length")).TableId];
                TableSnapshot main = Zones("Count");
                RowSnapshot like = main.Rows[0];
                return b =>
                {
                    double Long(int zone) => 3000 + 20 * zone;
                    double whole = Enumerable.Range(0, 24).Sum(Long);
                    b.Set(main.TableId, new RowRef(like.Key, like.SheetRow), "Length", CellValue.FromNumber(Long(0)));
                    for (int i = 1; i < 24; i++)
                    {
                        var cells = main.Headers.Where(h => !like[h].IsBlank).ToDictionary(h => h, h => like[h]);
                        cells["No."] = CellValue.FromNumber(i + 1);
                        cells["Length"] = CellValue.FromNumber(Long(i));
                        // Another size than the zone above: bars of one size run on from zone to zone, as one mark.
                        if (i % 2 == 1) cells["Bar"] = CellValue.FromNumber(32);
                        b.InsertRow(main.TableId, 1, cells);
                    }
                    foreach (TableSnapshot table in new[] { Zones("Pitch"), Zones("Spacing") })
                        b.Set(table.TableId, new RowRef(table.Rows[0].Key, table.Rows[0].SheetRow), "Length", CellValue.FromNumber(whole));
                };
            });
            Pdfs(many, log, PdfsOf(Path.Combine(made, LongSheet)));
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

        // Our own PDFs of a file stand in a folder of its name.
        private static string PdfsOf(string workbook) => Path.Combine(Path.GetDirectoryName(workbook), Path.GetFileNameWithoutExtension(workbook));

        /// <summary>Our own PDF of a form; null where there is none.</summary>
        internal static string PdfOf(string workbook, string form)
        {
            string pdf = Path.Combine(PdfsOf(workbook), form + ".pdf");
            return File.Exists(pdf) ? pdf : null;
        }

        /// <summary>The first row of every page but the first, for each form of a file that our writer made, as that file says it.</summary>
        internal static Dictionary<string, List<int>> BreaksOf(string workbook)
        {
            using (ZipArchive zip = ZipFile.OpenRead(workbook))
            {
                string Text(string part) { using (var reader = new StreamReader(zip.GetEntry(part).Open())) return reader.ReadToEnd(); }
                string links = Text("xl/_rels/workbook.xml.rels");
                var found = new Dictionary<string, List<int>>();
                foreach (Match sheet in Regex.Matches(Text("xl/workbook.xml"), "<(?:\\w+:)?sheet [^>]*>"))
                {
                    string name = Regex.Match(sheet.Value, " name=\"([^\"]*)\"").Groups[1].Value, id = Regex.Match(sheet.Value, " r:id=\"([^\"]*)\"").Groups[1].Value;
                    if (!Steps.IsFormName(name)) continue;
                    string link = Regex.Matches(links, "<(?:\\w+:)?Relationship [^>]*>").Cast<Match>().Select(m => m.Value).Single(m => m.Contains(" Id=\"" + id + "\""));
                    string part = Regex.Match(link, " Target=\"/?(?:xl/)?([^\"]*)\"").Groups[1].Value;
                    found[name] = Regex.Matches(Text("xl/" + part), "<(?:\\w+:)?brk [^>]*?id=\"(\\d+)\"").Cast<Match>().Select(m => int.Parse(m.Groups[1].Value) + 1).ToList();
                }
                return found;
            }
        }

        /// <summary>The first type's diameter in a file on the disk, by the add-in's own reader on a copy of it.</summary>
        internal static string DiameterIn(AddIn addin, string path, string copy) =>
            OfFile(addin, path, copy, project => project.Edits.Current.Tables["PileTypes"].Rows[0][Steps.Diameter(project)].ToString());

        /// <summary>Every input in a file on the disk, as <see cref="Inputs"/> writes them.</summary>
        internal static string InputsIn(AddIn addin, string path, string copy) => OfFile(addin, path, copy, Inputs);

        /// <summary>Every value of every row of a project's tables, under its header, with whether it is a number or a text; and the headers themselves.</summary>
        internal static string Inputs(OpenProject project)
        {
            var text = new StringBuilder();
            foreach (var table in project.Edits.Current.Tables.OrderBy(t => t.Key, StringComparer.Ordinal))
            {
                text.Append(table.Key).Append(" has ").Append(string.Join("|", table.Value.Headers)).Append('\n');
                foreach (RowSnapshot row in table.Value.Rows)
                    text.Append(table.Key).Append(':').Append(string.Join("|", table.Value.Headers.Where(h => h.Length > 0 && !row[h].IsBlank).Select(h => h + "=" + row[h].Kind + " " + row[h]))).Append('\n');
            }
            return text.ToString();
        }

        private static string OfFile(AddIn addin, string path, string copy, Func<OpenProject, string> read)
        {
            using (var from = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var to = new FileStream(copy, FileMode.CreateNew)) from.CopyTo(to);
            using (var desk = new Desk(addin, null, null, null)) return read(desk.Open(copy).Project);
        }

        // Our own PDF of each type's schedule, as an export writes it. What makes it is RebarX's own, internal to the build.
        private static void Pdfs(OpenProject project, IModuleLog log, string folder)
        {
            Directory.CreateDirectory(folder);
            object read = Get(project.Work, "Read");
            var libraries = AppDomain.CurrentDomain.GetAssemblies().Where(a => a.GetName().Name.StartsWith("mbi.rebarx", StringComparison.Ordinal)).ToList();
            Type Of(string name) => libraries.SelectMany(a => a.GetTypes()).Single(t => t.Name == name);
            // As RebarX's pages ask for them: what else it takes keeps its default.
            MethodInfo drawn = Of("RebarXSheets").GetMethod("Of", All);
            object sheets = drawn.Invoke(null, new[] { read, log }.Concat(drawn.GetParameters().Skip(2).Select(p => p.DefaultValue)).ToArray());
            object font = Of("SheetFont").GetMethod("Read", All).Invoke(null, new object[] { null }) ?? throw new StopException("The font of our own PDFs could not be read.");
            MethodInfo write = Of("BarSchedulePdf").GetMethods(All).SingleOrDefault(m => m.Name == "Write" && m.GetParameters().Length == 8)
                               ?? throw new StopException("BarSchedulePdf.Write takes other things in this build: see how RebarXExport calls it.");
            object schedule = Get(sheets, "Schedule"), of = Get(sheets, "Read"), issues = Get(Get(of, "Input"), "Issues");
            // The number of a type's schedule in the project's list of sheets, by its mark, as the export asks for it.
            object numbers = Get(sheets, "Numbers");
            PropertyInfo at = numbers.GetType().GetProperty("Item", All, null, null, new[] { typeof(string) }, null) ?? throw new StopException("The sheets' numbers are not kept by mark in this build.");
            foreach (object type in (System.Collections.IEnumerable)Get(schedule, "Types"))
                File.WriteAllBytes(Path.Combine(folder, Steps.FormOf((string)Get(type, "Mark")) + ".pdf"),
                                   (byte[])write.Invoke(null, new[] { Get(sheets, "Size"), type, Get(schedule, "Preferences"), Get(sheets, "Title"), Get(sheets, "Revisions"), font, issues,
                                                                  Get(at.GetValue(numbers, new[] { Get(type, "Mark") }), "Schedule") }));
        }

        private static object Get(object of, string name) =>
            (of.GetType().GetProperty(name, All) ?? throw new StopException(of.GetType().Name + " has no " + name + " in this build.")).GetValue(of);

        internal static IReadOnlyList<string> Marks(OpenProject project)
        {
            TableSnapshot types = project.Edits.Current.Tables["PileTypes"];
            return types.Rows.Select(r => r[types.Headers[0]].Text).Where(m => !string.IsNullOrWhiteSpace(m)).ToList();
        }

        /// <summary>The size of a PDF's pages, in whole mm.</summary>
        internal static string BoxOf(string pdf)
        {
            string text = Encoding.GetEncoding(28591).GetString(File.ReadAllBytes(pdf));
            var sizes = Regex.Matches(text, @"/MediaBox\s*\[\s*([\d.]+)\s+([\d.]+)\s+([\d.]+)\s+([\d.]+)\s*\]").Cast<Match>()
                .Select(m => string.Join(" x ", new[] { 3, 4 }.Select(i => (double.Parse(m.Groups[i].Value, System.Globalization.CultureInfo.InvariantCulture) * 25.4 / 72).ToString("0", System.Globalization.CultureInfo.InvariantCulture)))).Distinct().ToList();
            return sizes.Count == 0 ? "an unknown size" : string.Join(" and ", sizes) + " mm";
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
            Home.MustBeMine(copies);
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
                    if (one != typeof(Prepare).Assembly) Say(one.GetName().Name + " is the build's", Path.GetDirectoryName(one.Location).Equals(Program.Build.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase), one.Location);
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
                    Say("a file's diameter, by the add-in's reader", DiameterIn(addin, trial, Path.Combine(copies, Work, "check-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".xlsx")) == "1111", "1111 was saved");
                    Say("step 6's change of the bars, on a file", said.StartsWith("Saved", StringComparison.Ordinal) && Forms(six).Count == types, said + "; " + string.Join(", ", Forms(six)));
                    string last = Steps.LastTypeAway(desk, one.Project);
                    said = desk.Press(one, one.Save);
                    Say("the inputs in that file", InputsIn(addin, six, Path.Combine(copies, Work, "check-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".xlsx")) == Inputs(one.Project), "each as in the project");
                    Say("step 6's type " + last + " taken away, on a file", said.StartsWith("Saved", StringComparison.Ordinal) && Forms(six).Count == types - 1 && !Forms(six).Any(f => f.Contains(last)), said + "; " + string.Join(", ", Forms(six)));

                    string three = Path.Combine(copies, Work, "check-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".xlsx");
                    File.Copy(Path.Combine(copies, "C.xlsx"), three);
                    one = desk.Open(three);
                    foreach (string header in new[] { Steps.LegalOwner, Steps.UnitColumn })
                    {
                        TableSchema table = addin.Product.Format.Tables.First(t => t.Columns.Any(c => c.Header == header));
                        TableSnapshot has = one.Project.Edits.Current.Tables[table.TableId];
                        ColumnDraft look = TableSheetDraft.For(table).Columns.First(c => c.Header == header);
                        Say(header + "'s look", look.ChoiceList != null, "format " + (look.NumberFormat ?? "none") + ", list " + (look.ChoiceList ?? "none") + ", width " + look.Width);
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
            foreach (string ours in new[] { OurSheet, LongSheet })
            {
                string source = Path.Combine(copies, Made, ours);
                Dictionary<string, List<int>> breaks = BreaksOf(source);
                var pages = breaks.Select(f => new { f.Key, f.Value, Pdf = PdfOf(source, f.Key) }).Select(f => new { f.Key, f.Value, Pages = f.Pdf == null ? 0 : PagesOf(f.Pdf) }).ToList();
                Say(ours + ": our PDF of each form", pages.Count == 3 && pages.All(f => f.Pages == f.Value.Count + 1) && (ours == OurSheet || pages.Any(f => f.Pages > 1)),
                    string.Join(", ", pages.Select(f => f.Key + " " + f.Pages + " page(s), new ones at the rows " + string.Join(" and ", f.Value.DefaultIfEmpty(0)))));
            }

            // The watch, on this very program in Excel's place.
            foreach (var one in new[] { ("dialog", "showed a dialog"), ("quit", "ended by itself"), ("hang", "was over") })
            {
                string words;
                try { using (HiddenExcel.Of(typeof(Program).Assembly.Location, "fake " + one.Item1, 6, copies)) words = "nothing stopped it"; }
                catch (StopException stop) { words = stop.Message; }
                Say("the watch on a program that comes to: " + one.Item1, words.Contains(one.Item2), words);
            }
            string names = DialogWords.Wrong();
            Say("the words of a dialog, on a made-up one", names == null, names ?? "the known ones are told, and no name, account or file");
            string choice = Traces.Wrong(copies);
            Say("the choice of the lines that an ended Excel leaves, on made-up ones", choice == null, choice ?? "ours alone, and none where one of the user's stands beside them");
            var lines = new Traces.OfExcel().Lines();
            Line("       Excel's files to recover now: " + lines.Count(l => Traces.IsOurs(l, copies)) + " line(s) of these copies, " + lines.Count(l => !Traces.IsOurs(l, copies)) + " of others. Only counted, nothing was changed.");
            Line("       Excel's add-ins now: " + Traces.AddIns(out string starts) + ". " + starts + ".");

            // The proof of safe mode, on a program with .NET in it, which is this one, and on one of Windows without it.
            string own = SafeMode.Wrong(System.Diagnostics.Process.GetCurrentProcess().Id, out _);
            Say("the proof of safe mode, on a program with .NET", own != null, own ?? "nothing was found in it");
            using (var plain = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ping.exe", "-n 4 127.0.0.1") { UseShellExecute = false, CreateNoWindow = true }))
            {
                System.Threading.Thread.Sleep(700);
                string none = SafeMode.Wrong(plain.Id, out string looked);
                Say("and on one without it", none == null, none ?? looked);
                plain.WaitForExit(10000);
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
