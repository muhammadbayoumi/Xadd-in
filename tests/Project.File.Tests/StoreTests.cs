using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.project.file;
using Xunit;

namespace Project.File.Tests
{
    /// <summary>
    /// Opening and saving a project's file (#1956, section 4.3 of its design). A made-up disk fails each of its calls in turn, in the ways
    /// Windows was measured to (study/save-check.cs): whatever fails, the old file or the new one is there, whole.
    /// </summary>
    public class StoreTests
    {
        private const string Path1 = @"C:\Projects\Tower A.xlsx";

        private static ProjectFileContent Content(string mark, double length = 10, ProjectFileResults results = null, string questions = null) => new ProjectFileContent(new[]
        {
            new TableContent("piles", "Mbi_Piles", 4, new[] { "Mark", "Length", "Note" }, new[] { new[] { CellValue.FromText(mark), CellValue.FromNumber(length), CellValue.Empty } }),
            new TableContent("settings", "Mbi_Settings", 4, new[] { "Cover", "Code" }, new[] { new[] { CellValue.FromNumber(75), CellValue.Empty } }),
        }, results, questions);

        private static byte[] Bytes(string mark) => ProjectFileWriter.Write(Book.Format(), Content(mark));

        // The made-up disk never pauses, so the answer is there at once.
        private static ProjectFileSaved Save(ProjectFileStore store, string path, ProjectFileContent content, FileVersion version, bool over = false) =>
            store.SaveAsync(path, content, version, over).GetAwaiter().GetResult();

        private static ProjectFileOpened Open(ProjectFileStore store, string path) => store.OpenAsync(path).GetAwaiter().GetResult();

        // The first pile's mark in a file, or null where it is no whole project.
        private static string MarkIn(byte[] file)
        {
            ProjectFileRead read = ProjectFileReader.Read(new MemoryStream(file), Book.Format());
            return read.Outcome == FileOutcome.Read ? read.Tables[0].Rows[0][0].Text : null;
        }

        private static Exception Error(int code) => new IOException("Windows says " + code + ".", unchecked((int)0x80070000) | code);

        /// <summary>A disk in memory. A call is refused, or half done and then refused, as a test asks.</summary>
        private sealed class FakeDisk : IProjectDisk
        {
            internal readonly Dictionary<string, byte[]> Files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            internal readonly HashSet<string> ReadOnly = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            internal readonly List<string> Calls = new List<string>();
            internal int Waited;

            /// <summary>Asked before each call, with its name and its number; what it gives is thrown.</summary>
            internal Func<string, int, Exception> Before = (call, number) => null;

            /// <summary>Asked after each call was done; what it gives is thrown, so the answer is lost.</summary>
            internal Func<string, int, Exception> After = (call, number) => null;

            /// <summary>The drive is gone: nothing answers, and no file seems to be there.</summary>
            internal bool Gone;

            private T Call<T>(string name, Func<T> call)
            {
                Calls.Add(name);
                int number = Calls.Count;
                if (Gone && name != "Exists") throw Error(53);
                Exception error = Before(name, number);
                if (error != null) throw error;
                T result = call();
                error = After(name, number);
                return error == null ? result : throw error;
            }

            private void Call(string name, Action call) => Call<object>(name, () => { call(); return null; });

            // Windows does not fail here: where it cannot tell, it says that nothing is there.
            public bool Exists(string path)
            {
                try
                {
                    return Call("Exists", () => !Gone && Files.ContainsKey(path));
                }
                catch (Exception)
                {
                    return false;
                }
            }

            public bool IsReadOnly(string path) => ReadOnly.Contains(path);

            public byte[] Read(string path, int most) => Call("Read", () => Files.TryGetValue(path, out byte[] file) ? file.Length > most ? null : file : throw new FileNotFoundException());

            public void WriteNew(string path, byte[] bytes) => Call("WriteNew", () => { if (Files.ContainsKey(path)) throw Error(80); Files.Add(path, bytes); });

            public void Replace(string file, string over, string backup) => Call("Replace", () =>
            {
                if (!Files.ContainsKey(over)) throw new FileNotFoundException();
                if (!Files.ContainsKey(file)) throw new FileNotFoundException();
                Files[backup] = Files[over];
                Files[over] = Files[file];
                Files.Remove(file);
            });

            public void Move(string file, string to) => Call("Move", () =>
            {
                if (Files.ContainsKey(to)) throw Error(183);
                if (!Files.ContainsKey(file)) throw new FileNotFoundException();
                Files.Add(to, Files[file]);
                Files.Remove(file);
            });

            public void Delete(string path) => Call("Delete", () => Files.Remove(path));

            public Task Pause(int milliseconds)
            {
                Waited += milliseconds;
                return Task.CompletedTask;
            }
        }

        private static (FakeDisk Disk, ProjectFileStore Store, FileVersion Version) Opened(string mark = "old")
        {
            var disk = new FakeDisk();
            disk.Files[Path1] = Bytes(mark);
            var store = new ProjectFileStore(Book.Format(), disk);
            FileVersion version = Open(store, Path1).Version;
            disk.Calls.Clear();
            return (disk, store, version);
        }

        // ---- what goes well

        [Fact]
        public void A_new_file_is_saved_and_saved_again_and_nothing_is_left_beside_it()
        {
            var disk = new FakeDisk();
            var store = new ProjectFileStore(Book.Format(), disk);

            ProjectFileSaved first = Save(store, Path1, Content("P1"), null);
            Assert.Equal((FileProblem.None, null, null, null), (first.Problem, first.Reason, first.ResultsReason, first.Left));
            Assert.Equal("P1", MarkIn(disk.Files[Path1]));
            Assert.Equal("P1", first.Version.Content.Tables[0].Rows[0][0].Text);

            ProjectFileSaved second = Save(store, Path1, Content("P2", questions: "q"), first.Version);
            Assert.Equal(FileProblem.None, second.Problem);
            Assert.Equal("P2", MarkIn(disk.Files[Path1]));
            Assert.Equal("q", Open(store, Path1).Version.Content.OpenQuestions);
            Assert.Single(disk.Files);
        }

        [Fact]
        public void A_file_that_was_moved_away_is_written_anew()
        {
            var (disk, store, version) = Opened();
            disk.Files.Clear();

            Assert.Equal(FileProblem.None, Save(store, Path1, Content("new"), version).Problem);
            Assert.Equal("new", MarkIn(disk.Files.Single().Value));
        }

        [Fact]
        public void A_file_held_for_a_moment_is_waited_for()
        {
            var (disk, store, version) = Opened();
            int left = 3;
            disk.Before = (call, number) => call == "Replace" && left-- > 0 ? Error(32) : null;

            Assert.Equal(FileProblem.None, Save(store, Path1, Content("new"), version).Problem);
            Assert.Equal("new", MarkIn(disk.Files.Single().Value));
            Assert.Equal(350, disk.Waited);
        }

        // Excel saves other bytes though nothing was changed in it.
        [Fact]
        public void A_file_saved_again_with_the_same_values_is_no_change()
        {
            var (disk, store, version) = Opened();
            disk.Files[Path1] = Repacked(disk.Files[Path1]);
            Assert.Equal(FileProblem.None, Save(store, Path1, Content("new"), version).Problem);
            Assert.Equal("new", MarkIn(disk.Files.Single().Value));
        }

        private static byte[] Repacked(byte[] file)
        {
            using (var to = new MemoryStream())
            {
                using (var from = new ZipArchive(new MemoryStream(file), ZipArchiveMode.Read))
                using (var zip = new ZipArchive(to, ZipArchiveMode.Create, true))
                    foreach (ZipArchiveEntry part in from.Entries)
                        using (Stream a = part.Open())
                        using (Stream b = zip.CreateEntry(part.FullName, CompressionLevel.NoCompression).Open()) a.CopyTo(b);
                return to.ToArray();
            }
        }

        // ---- what is not saved over

        [Fact]
        public void A_file_another_program_changed_is_not_saved_over()
        {
            foreach (byte[] now in new[] { Bytes("theirs"), ProjectFileWriter.Write(Book.Format(), Content("old", 10.000000000000002)), ProjectFileWriter.Write(Book.Format(), Content("old", questions: "theirs")), Encoding.UTF8.GetBytes("no workbook") })
            {
                var (disk, store, version) = Opened();
                disk.Files[Path1] = now;

                ProjectFileSaved saved = Save(store, Path1, Content("mine"), version);

                Assert.Equal(FileProblem.Changed, saved.Problem);
                Assert.Contains("under another name", saved.Reason);
                Assert.Same(now, disk.Files.Single().Value);
            }
        }

        [Fact]
        public void A_file_the_project_has_not_met_goes_only_where_the_user_said_so()
        {
            var (disk, store, version) = Opened("theirs");

            Assert.Equal(FileProblem.AlreadyThere, Save(store, Path1, Content("mine"), null).Problem);
            Assert.Equal("theirs", MarkIn(disk.Files.Single().Value));
            Assert.Equal(FileProblem.None, Save(store, Path1, Content("mine"), null, over: true).Problem);
            Assert.Equal("mine", MarkIn(disk.Files.Single().Value));
        }

        [Fact]
        public void A_file_of_a_newer_version_is_never_saved_over()
        {
            var disk = new FakeDisk();
            byte[] newer = ProjectFileWriter.Write(Book.Format(9), Content("theirs"));
            disk.Files[Path1] = newer;
            var store = new ProjectFileStore(Book.Format(), disk);
            FileVersion version = Open(store, Path1).Version;

            ProjectFileSaved saved = Save(store, Path1, Content("mine"), version);

            Assert.Equal(FileProblem.NewerVersion, saved.Problem);
            Assert.EndsWith("Save the project under another name.", saved.Reason);
            Assert.Same(newer, disk.Files.Single().Value);
        }

        [Fact]
        public void What_no_file_can_hold_is_said_before_the_disk_is_touched()
        {
            var (disk, store, version) = Opened();
            ProjectFileSaved saved = Save(store, Path1, Content(new string('x', 40000)), version);

            Assert.Equal(FileProblem.Content, saved.Problem);
            Assert.Contains("40,000", saved.Reason);
            Assert.Empty(disk.Calls);
        }

        // A header or an error the file has another name for is no reason to refuse the save.
        [Fact]
        public void What_a_file_names_in_its_own_way_is_saved()
        {
            var disk = new FakeDisk();
            var odd = new ProjectFileContent(new[]
            {
                new TableContent("piles", "Mbi_Piles", 2, new[] { "Mark", "mark", "" }, new[] { new[] { CellValue.FromError(2045), CellValue.FromNumber(6.34364036E-06), CellValue.FromNumber(1.0 / 3) }, new CellValue[3], new CellValue[3] }),
                Content("x").Tables[1],
            });
            Assert.Equal(FileProblem.None, Save(new ProjectFileStore(Book.Format(), disk), Path1, odd, null).Problem);
        }

        private sealed class Hasher : IContentHasher
        {
            public string Sha256Hex(string text) => new string('a', 64);
        }

        // Section 4.2: the inputs are saved all the same.
        [Fact]
        public void Results_that_cannot_stand_beside_the_tables_do_not_stop_the_project()
        {
            ResultSheetSet Sheets(string table) => new ResultSheetSet(new ResultStamp("DuctX results", DateTimeOffset.Now, "1.0", 1, "Tower A.xlsx", "Written by DuctX."),
                new[] { new ResultSheet("Results", new[] { new ResultBlock("Results", null, new ResultTable(table, new[] { new ResultColumn("Mark", ResultColumnKind.Text) }, new[] { new[] { CellValue.FromText("R1") } })) }) });
            var disk = new FakeDisk();
            var store = new ProjectFileStore(Book.Format(), disk);

            ProjectFileSaved with = Save(store, Path1, Content("P1", results: new ProjectFileResults(Sheets("Mbi_Results"), new string('b', 64), new Hasher())), null);
            Assert.Equal((FileProblem.None, null), (with.Problem, with.ResultsReason));

            // A table of the project has the result table's name.
            ProjectFileSaved without = Save(store, Path1, Content("P2", results: new ProjectFileResults(Sheets("Mbi_Piles"), new string('b', 64), new Hasher())), with.Version);
            Assert.Equal(FileProblem.None, without.Problem);
            Assert.Contains("'Results' cannot stand", without.ResultsReason);
            Assert.Equal("P2", MarkIn(disk.Files.Single().Value));
        }

        // The new file is read back before the old one goes: a value lost on the way is found while the old file still stands.
        [Fact]
        public void A_file_that_does_not_read_back_as_the_project_takes_no_ones_place()
        {
            var wrong = new Func<ProjectFileContent, ProjectFileContent>[]
            {
                c => Content("other"), c => Content("new", 10.5), c => Content("new", questions: "q"), c => new ProjectFileContent(c.Tables, null, null, true),
                c => new ProjectFileContent(new[] { new TableContent("piles", "Mbi_Piles", 4, new[] { "Mark", "Length", "Note" }, new CellValue[0][]), c.Tables[1] }),
                c => new ProjectFileContent(new[] { new TableContent("piles", "Mbi_Piles", 4, new[] { "Mark", "Length", "Other" }, c.Tables[0].Rows), c.Tables[1] }),
            };
            foreach (Func<ProjectFileContent, ProjectFileContent> change in wrong)
            {
                var (disk, _, version) = Opened();
                var store = new ProjectFileStore(Book.Format(), disk, (ProjectFileFormat format, ProjectFileContent content, out string reason) => { reason = null; return ProjectFileWriter.Write(format, change(content)); });

                ProjectFileSaved saved = Save(store, Path1, Content("new"), version);

                Assert.Equal(FileProblem.Other, saved.Problem);
                Assert.Contains("did not read back", saved.Reason);
                Assert.Empty(disk.Calls);
                Assert.Equal("old", MarkIn(disk.Files.Single().Value));
            }
        }

        // ---- what fails

        public static IEnumerable<object[]> Failures() => new[]
        {
            new object[] { 32, FileProblem.Held, "Close it there" }, new object[] { 112, FileProblem.DiskFull, "is full" }, new object[] { 53, FileProblem.DriveGone, "does not answer" },
            new object[] { 64, FileProblem.DriveGone, "does not answer" }, new object[] { 362, FileProblem.OnlineOnly, "online only" }, new object[] { 1117, FileProblem.Other, "Windows says 1117." },
        };

        [Theory]
        [MemberData(nameof(Failures))]
        public void Each_failure_has_its_own_sentence_and_costs_nothing(int code, FileProblem problem, string word)
        {
            foreach (string call in new[] { "WriteNew", "Replace" })
            {
                var (disk, store, version) = Opened();
                disk.Before = (name, number) => name == call ? Error(code) : null;

                ProjectFileSaved saved = Save(store, Path1, Content("new"), version);

                Assert.Equal((problem, null, null), (saved.Problem, saved.Version, saved.Left));
                Assert.Contains(word, saved.Reason);
                Assert.Contains("'Tower A.xlsx'", saved.Reason);
                Assert.Equal("old", MarkIn(disk.Files.Single().Value));
                Assert.Equal(problem == FileProblem.Held && call == "Replace" ? 1500 : 0, disk.Waited);
            }
        }

        [Fact]
        public void A_file_marked_read_only_and_a_folder_one_may_not_write_in_are_told_apart()
        {
            var (disk, store, version) = Opened();
            disk.Before = (name, number) => name == "Replace" ? new UnauthorizedAccessException() : null;
            Assert.Equal(FileProblem.NotAllowed, Save(store, Path1, Content("new"), version).Problem);
            disk.ReadOnly.Add(Path1);
            Assert.Equal(FileProblem.ReadOnlyFile, Save(store, Path1, Content("new"), version).Problem);
            Assert.Equal("old", MarkIn(disk.Files.Single().Value));
        }

        // .NET Framework says of a path that is too long that its folder is gone (measured).
        [Fact]
        public void A_path_that_is_too_long_is_not_called_a_folder_that_is_gone()
        {
            var disk = new FakeDisk { Before = (name, number) => name == "WriteNew" ? new DirectoryNotFoundException() : null };
            var store = new ProjectFileStore(Book.Format(), disk);
            Assert.Equal(FileProblem.FolderGone, Save(store, Path1, Content("new"), null).Problem);

            ProjectFileSaved saved = Save(store, @"C:\" + new string('d', 250) + @"\Tower A.xlsx", Content("new"), null);
            Assert.Equal(FileProblem.PathTooLong, saved.Problem);
            Assert.Contains("has 266 letters", saved.Reason);
        }

        // Windows can take the old file away and then fail to bring the new one (error 1177).
        [Fact]
        public void An_old_file_Windows_had_taken_away_already_is_put_back()
        {
            var (disk, store, version) = Opened();
            disk.Before = (name, number) =>
            {
                if (name != "Replace") return null;
                string backup = disk.Files.Keys.Single(f => f.EndsWith(".new.tmp", StringComparison.Ordinal)).Replace(".new.", ".old.");
                disk.Files.Add(backup, disk.Files[Path1]);
                disk.Files.Remove(Path1);
                return Error(1177);
            };

            ProjectFileSaved saved = Save(store, Path1, Content("new"), version);

            Assert.Equal((FileProblem.Other, null), (saved.Problem, saved.Left));
            Assert.Equal(Path1, disk.Files.Single().Key);
            Assert.Equal("old", MarkIn(disk.Files[Path1]));

            // And where it cannot be, both files stay, and the new one is named.
            Func<string, int, Exception> half = disk.Before;
            disk.Before = (name, number) => name == "Move" ? Error(5) : half(name, number);
            saved = Save(store, Path1, Content("new"), version);

            Assert.Contains("'" + Path.GetFileName(saved.Left) + "' in the same folder", saved.Reason);
            Assert.Equal("new", MarkIn(disk.Files[saved.Left]));
            Assert.Equal("old", MarkIn(disk.Files.Single(f => f.Key != saved.Left).Value));
        }

        [Fact]
        public void A_drive_that_goes_away_shows_no_file_and_so_nothing_is_deleted()
        {
            var (disk, store, version) = Opened();
            disk.Before = (name, number) => { if (name == "Replace") disk.Gone = true; return disk.Gone && name != "Exists" ? Error(64) : null; };

            ProjectFileSaved saved = Save(store, Path1, Content("new"), version);

            Assert.Equal(FileProblem.DriveGone, saved.Problem);
            Assert.DoesNotContain("Delete", disk.Calls);
            Assert.Equal("old", MarkIn(disk.Files[Path1]));
            Assert.Equal("new", MarkIn(disk.Files[saved.Left]));
        }

        [Fact]
        public void A_save_whose_answer_alone_was_lost_is_a_save()
        {
            var (disk, store, version) = Opened();
            disk.After = (name, number) => name == "Replace" ? Error(64) : null;

            Assert.Equal(FileProblem.None, Save(store, Path1, Content("new"), version).Problem);
            Assert.Equal("new", MarkIn(disk.Files.Single().Value));
        }

        [Fact]
        public void An_old_file_that_cannot_be_cleared_away_is_named_and_the_project_is_saved()
        {
            var (disk, store, version) = Opened();
            disk.Before = (name, number) => name == "Delete" ? new UnauthorizedAccessException() : null;

            ProjectFileSaved saved = Save(store, Path1, Content("new"), version);

            Assert.Equal(FileProblem.None, saved.Problem);
            Assert.Equal("new", MarkIn(disk.Files[Path1]));
            Assert.Equal("old", MarkIn(disk.Files[saved.Left]));
        }

        // Every call of a save, refused before it is done or its answer lost after, once or for good, with each kind of error.
        [Fact]
        public void Whatever_call_fails_a_whole_project_is_at_its_place_or_beside_it_and_nothing_stays_unsaid()
        {
            int calls;
            {
                var (disk, store, version) = Opened();
                Save(store, Path1, Content("new"), version);
                calls = disk.Calls.Count;
            }
            Exception[] errors = { Error(32), Error(112), Error(64), Error(5), Error(1176), new UnauthorizedAccessException(), new FileNotFoundException(), new DirectoryNotFoundException() };
            int tried = 0, saves = 0;
            foreach (Exception error in errors)
                foreach (bool after in new[] { false, true })
                    foreach (bool forGood in new[] { false, true })
                        for (int at = 1; at <= calls + 1; at++)
                        {
                            var (disk, store, version) = Opened();
                            int from = at;
                            Func<string, int, Exception> fail = (name, number) => (forGood ? number >= from : number == from) ? error : null;
                            if (after) disk.After = fail;
                            else disk.Before = fail;

                            ProjectFileSaved saved = Save(store, Path1, Content("new"), version);
                            string where = error.GetType().Name + " " + error.HResult.ToString("X") + ", call " + at + (after ? " after" : " before") + (forGood ? " for good" : "");
                            string[] own = disk.Files.Keys.Where(f => f != Path1).ToArray();
                            tried++;

                            if (saved.Problem == FileProblem.None)
                            {
                                saves++;
                                Assert.True(MarkIn(disk.Files[Path1]) == "new", where);
                                Assert.True(own.Length == 0 || own.Single() == saved.Left, where);
                                continue;
                            }
                            Assert.False(string.IsNullOrEmpty(saved.Reason), where);
                            string there = disk.Files.TryGetValue(Path1, out byte[] file) ? MarkIn(file) : null;
                            Assert.True(there == "old" || there == "new" || own.Any(f => MarkIn(disk.Files[f]) == "old"), where + ": the old file is lost");
                            if (forGood) continue;

                            // An error that came once leaves the old file at its place, and no file that is not named.
                            Assert.True(there == "old" || there == "new", where);
                            Assert.True(own.All(f => f == saved.Left), where + ": left " + string.Join(", ", own));
                        }
            // Is it there, what does it hold, write, replace, clear the old one away.
            Assert.Equal((5, 192), (calls, tried));
            Assert.InRange(saves, 20, tried - 20);
        }

        // ---- opening

        [Fact]
        public void A_file_that_does_not_open_says_why()
        {
            var disk = new FakeDisk();
            var store = new ProjectFileStore(Book.Format(), disk);
            Assert.Equal((FileProblem.FileGone, null), (Open(store, Path1).Problem, Open(store, Path1).Version));
            Assert.Contains("moved, renamed or deleted", Open(store, Path1).Reason);

            disk.Files[Path1] = Encoding.UTF8.GetBytes("Mark,Length");
            ProjectFileOpened opened = Open(store, Path1);
            Assert.Equal(FileProblem.NotReadable, opened.Problem);
            Assert.Contains("not an .xlsx", opened.Reason);

            disk.Before = (name, number) => Error(32);
            Assert.Equal(FileProblem.Held, Open(store, Path1).Problem);
            Assert.EndsWith("then open it again.", Open(store, Path1).Reason);
        }

        [Fact]
        public void A_path_with_no_folder_is_the_callers_mistake()
        {
            var store = new ProjectFileStore(Book.Format());
            Assert.Throws<ArgumentException>(() => Open(store, "Tower A.xlsx"));
            Assert.Throws<ArgumentException>(() => Save(store, @"C:\Projects\", Content("x"), null));
            Assert.Throws<ArgumentNullException>(() => Save(store, Path1, null, null));
            Assert.Throws<ArgumentNullException>(() => new ProjectFileStore(null));
        }

        // ---- on Windows' own disk

        [Fact]
        public void On_a_real_disk_a_save_goes_through_and_a_held_or_read_only_file_stays_as_it_was()
        {
            string folder = Path.Combine(Path.GetTempPath(), "Project.File.Tests-" + Guid.NewGuid().ToString("N")), path = Path.Combine(folder, "Tower A.xlsx");
            Directory.CreateDirectory(folder);
            try
            {
                var store = new ProjectFileStore(Book.Format());
                FileVersion version = Save(store, path, Content("P1"), null).Version;
                version = Save(store, path, Content("P2"), version).Version;
                Assert.Equal("P2", Open(store, path).Version.Content.Tables[0].Rows[0][0].Text);

                // As Excel holds a workbook it has open: others may read what it saved last, and nobody may take its place.
                using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.Read))
                {
                    Assert.Equal("P2", Open(store, path).Version.Content.Tables[0].Rows[0][0].Text);
                    Assert.Equal(FileProblem.Held, Save(store, path, Content("P3"), version).Problem);
                }
                System.IO.File.SetAttributes(path, FileAttributes.ReadOnly);
                Assert.Equal(FileProblem.ReadOnlyFile, Save(store, path, Content("P3"), version).Problem);
                System.IO.File.SetAttributes(path, FileAttributes.Normal);
                Assert.Equal("P2", Open(store, path).Version.Content.Tables[0].Rows[0][0].Text);
                Assert.Equal(new[] { path }, Directory.GetFiles(folder));

                Assert.Equal(FileProblem.FolderGone, Save(store, Path.Combine(folder, "gone", "Tower A.xlsx"), Content("P3"), null).Problem);
                ProjectFileSaved far = Save(store, Path.Combine(folder, new string('n', 255 - folder.Length) + ".xlsx"), Content("P3"), null);
                Assert.True(far.Problem == FileProblem.None || far.Problem == FileProblem.PathTooLong, far.Problem + " " + far.Reason);
            }
            finally
            {
                foreach (string file in Directory.GetFiles(folder))
                {
                    System.IO.File.SetAttributes(file, FileAttributes.Normal);
                    System.IO.File.Delete(file);
                }
                Directory.Delete(folder);
            }
        }
    }
}
