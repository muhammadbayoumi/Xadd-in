using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading.Tasks;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.projects;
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

            /// <summary>Only the first half of a new file reaches the disk.</summary>
            internal bool HalfWritten;

            /// <summary>The names the last Replace was asked for, done or not.</summary>
            internal (string File, string Backup) Asked;

            /// <summary>What happens while the save pauses; null for nothing.</summary>
            internal Func<Task> WhilePaused;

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

            public bool HasRoot(string path) => !Gone && path[0] != 'Z';

            public bool IsReadOnly(string path) => ReadOnly.Contains(path);

            public byte[] Read(string path, int most) => Call("Read", () => Files.TryGetValue(path, out byte[] file) ? file.Length > most ? null : file : throw new FileNotFoundException());

            public void WriteNew(string path, byte[] bytes, Action made) => Call("WriteNew", () => { if (Files.ContainsKey(path)) throw Error(80); Files.Add(path, HalfWritten ? bytes.Take(bytes.Length / 2).ToArray() : bytes); made(); });

            public void Replace(string file, string over, string backup)
            {
                Asked = (file, backup);
                Call("Replace", () => Done(file, over, backup));
            }

            private void Done(string file, string over, string backup)
            {
                if (!Files.ContainsKey(over)) throw new FileNotFoundException();
                if (!Files.ContainsKey(file)) throw new FileNotFoundException();
                Files[backup] = Files[over];
                Files[over] = Files[file];
                Files.Remove(file);
            }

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
                return WhilePaused == null ? Task.CompletedTask : WhilePaused();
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

            // Nor by Save as, where the user said yes to a file that is there already and heard nothing of a newer version.
            saved = Save(store, Path1, Content("mine"), null, over: true);
            Assert.Equal(FileProblem.NewerVersion, saved.Problem);
            Assert.Same(newer, disk.Files.Single().Value);

            // Nor where the newer version saved the same values meanwhile.
            FileVersion known;
            (disk, store, known) = Opened("theirs");
            disk.Files[Path1] = newer;
            Assert.Equal(FileProblem.NewerVersion, Save(store, Path1, Content("mine"), known).Problem);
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
                var store = new ProjectFileStore(Book.Format(), disk, (ProjectFormat format, ProjectFileContent content, out string reason) => { reason = null; return ProjectFileWriter.Write(format, change(content)); });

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
        public void A_file_marked_read_only_a_file_and_a_folder_one_may_not_write_in_are_told_apart()
        {
            var (disk, store, version) = Opened();
            disk.Before = (name, number) => name == "WriteNew" ? new UnauthorizedAccessException() : null;
            ProjectFileSaved saved = Save(store, Path1, Content("new"), version);
            Assert.Equal((FileProblem.NotAllowed, "You may not write in the folder of 'Tower A.xlsx'. Save the project in another folder."), (saved.Problem, saved.Reason));

            // The save wrote in the folder just now, so only the file is closed to it.
            disk.Before = (name, number) => name == "Replace" ? new UnauthorizedAccessException() : null;
            saved = Save(store, Path1, Content("new"), version);
            Assert.Equal((FileProblem.NotAllowed, "You may not change 'Tower A.xlsx'. Save the project under another name."), (saved.Problem, saved.Reason));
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
            Assert.Contains("longer than Windows takes", saved.Reason);

            // And a stick that was pulled out is no folder that is gone either.
            Assert.Equal(FileProblem.DriveGone, Save(store, @"Z:\Projects\Tower A.xlsx", Content("new"), null).Problem);
        }

        // Windows can take the old file away and then fail to bring the new one (error 1177).
        [Fact]
        public void An_old_file_Windows_had_taken_away_already_is_put_back()
        {
            var (disk, store, version) = Opened();
            disk.Before = (name, number) =>
            {
                if (name != "Replace") return null;
                disk.Files.Add(disk.Asked.Backup, disk.Files[Path1]);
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

            Assert.Contains("The project is kept in '" + Path.GetFileName(saved.Left) + "' in the same folder.", saved.Reason);
            Assert.Equal("new", MarkIn(disk.Files[saved.Left]));
            KeyValuePair<string, byte[]> old = disk.Files.Single(f => f.Key != saved.Left);
            Assert.Equal("old", MarkIn(old.Value));
            Assert.Contains("The file that was there is kept in '" + Path.GetFileName(old.Key) + "' in the same folder. To open it, give it the ending .xlsx.", saved.Reason);
        }

        [Fact]
        public void A_drive_that_goes_away_shows_no_file_and_so_nothing_is_deleted()
        {
            var (disk, store, version) = Opened();
            disk.Before = (name, number) => { if (name == "Replace") disk.Gone = true; return disk.Gone && name != "Exists" ? Error(64) : null; };

            ProjectFileSaved saved = Save(store, Path1, Content("new"), version);

            Assert.Equal(FileProblem.DriveGone, saved.Problem);
            Assert.DoesNotContain("Delete", disk.Calls);
            // The disk shows nothing, so the save says only what may be.
            Assert.Contains("The project may be in '" + Path.GetFileName(saved.Left) + "' in the same folder.", saved.Reason);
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

            // And where the network stays away a while, what is there afterwards is known for RebarX's own, not another program's.
            (disk, store, version) = Opened();
            disk.After = (name, number) => { if (name == "Replace") disk.Gone = true; return disk.Gone ? Error(64) : null; };
            Assert.Equal(FileProblem.DriveGone, Save(store, Path1, Content("new"), version).Problem);
            disk.Gone = false;
            disk.After = (name, number) => null;
            Assert.Equal(FileProblem.None, Save(store, Path1, Content("newer"), version).Problem);
            Assert.Equal("newer", MarkIn(disk.Files[Path1]));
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
            string[] calls;
            {
                var (disk, store, version) = Opened();
                Save(store, Path1, Content("new"), version);
                calls = disk.Calls.ToArray();
            }
            Assert.Equal("Exists Read WriteNew Exists Exists Read Replace Delete Read Delete", string.Join(" ", calls));

            Exception[] errors = { Error(32), Error(112), Error(64), Error(5), Error(1176), new UnauthorizedAccessException(), new FileNotFoundException(), new DirectoryNotFoundException() };
            int failed = 0, saves = 0;
            foreach (Exception error in errors)
                foreach (bool after in new[] { false, true })
                    foreach (bool forGood in new[] { false, true })
                        for (int at = 1; at <= calls.Length; at++)
                        {
                            var (disk, store, version) = Opened();
                            int from = at;
                            bool met = false;
                            Func<string, int, Exception> fail = (name, number) =>
                            {
                                bool now = forGood ? number >= from : number == from;
                                met |= now;
                                return now ? error : null;
                            };
                            if (after) disk.After = fail;
                            else disk.Before = fail;

                            ProjectFileSaved saved = Save(store, Path1, Content("new"), version);
                            string where = error.GetType().Name + " " + error.HResult.ToString("X") + ", call " + at + " " + calls[at - 1] + (after ? " after" : " before") + (forGood ? " for good" : "") + ": " + saved.Problem + " " + saved.Reason;
                            Assert.True(met, where);
                            failed++;

                            // The project, whole, where it is said to be; and the old file, unless the new one has its place.
                            string there = disk.Files.TryGetValue(Path1, out byte[] file) ? MarkIn(file) : null;
                            string[] own = disk.Files.Keys.Where(f => f != Path1).ToArray();
                            if (saved.Problem == FileProblem.None)
                            {
                                saves++;
                                Assert.True(there == "new" && saved.Reason == null, where);
                            }
                            else
                            {
                                Assert.False(string.IsNullOrEmpty(saved.Reason), where);
                                Assert.True(there == "old" || there == "new" || own.Any(f => MarkIn(disk.Files[f]) == "old"), where + ": the old file is lost");
                                if (!forGood) Assert.True(there == "old" || there == "new", where);
                            }

                            // No file of the save's own stays without its name being said.
                            Assert.True(own.All(f => f == saved.Left || (saved.Reason ?? "").Contains("'" + Path.GetFileName(f) + "'")), where + ": left " + string.Join(", ", own));
                        }
            Assert.Equal(8 * 2 * 2 * 10, failed);
            Assert.InRange(saves, 40, failed - 40);
        }

        // ---- another program at the same moment

        // A formula with no saved value is #N/A in the tables, as the error is that stood there. The save does not go over it.
        [Fact]
        public void A_formula_with_no_saved_value_is_not_the_error_that_was_there()
        {
            var (disk, store, _) = Opened();
            disk.Files[Path1] = new Book().Length("<c r=\"B5\" t=\"e\"><v>#N/A</v></c>").Save().ToArray();
            FileVersion version = Open(store, Path1).Version;
            byte[] theirs = disk.Files[Path1] = new Book().Length("<c r=\"B5\"><f>NA()</f></c>").Save().ToArray();

            Assert.Equal(FileProblem.Changed, Save(store, Path1, Content("mine"), version).Problem);
            Assert.Same(theirs, disk.Files.Single().Value);
        }

        // While the save waits for the program that holds the file, that program saves it.
        [Fact]
        public void What_another_program_saves_while_the_save_waits_for_it_is_kept()
        {
            var (disk, store, version) = Opened();
            byte[] theirs = Bytes("theirs");
            bool held = true;
            disk.Before = (name, number) => name == "Replace" && held ? Error(32) : null;
            disk.WhilePaused = () =>
            {
                held = false;
                disk.Files[Path1] = theirs;
                return Task.CompletedTask;
            };

            ProjectFileSaved saved = Save(store, Path1, Content("mine"), version);

            Assert.Equal((FileProblem.Changed, null), (saved.Problem, saved.Left));
            Assert.Same(theirs, disk.Files.Single().Value);
        }

        // Between the last look at the file and the moment the new one takes its place.
        [Fact]
        public void What_another_program_saves_at_the_very_last_moment_is_put_back()
        {
            var (disk, store, version) = Opened();
            byte[] theirs = Bytes("theirs");
            int replaced = 0;
            disk.Before = (name, number) => { if (name == "Replace" && ++replaced == 1) disk.Files[Path1] = theirs; return null; };

            ProjectFileSaved saved = Save(store, Path1, Content("mine"), version);

            Assert.Equal((FileProblem.Changed, null), (saved.Problem, saved.Left));
            Assert.Contains("under another name", saved.Reason);
            Assert.Same(theirs, disk.Files.Single().Value);

            // Where it cannot be put back, both are there, and both are named.
            (disk, store, version) = Opened();
            replaced = 0;
            disk.Before = (name, number) =>
            {
                if (name != "Replace") return null;
                if (++replaced > 1) return Error(5);
                disk.Files[Path1] = theirs;
                return null;
            };
            saved = Save(store, Path1, Content("mine"), version);

            Assert.Equal(FileProblem.Changed, saved.Problem);
            Assert.Same(theirs, disk.Files[saved.Left]);
            Assert.Equal("mine", MarkIn(disk.Files[Path1]));
            Assert.Contains("'Tower A.xlsx' now holds this project. What the other one saved is kept in '" + Path.GetFileName(saved.Left) + "'", saved.Reason);

            // And where the other program saves once more while its first is put back, that one is kept too.
            (disk, store, version) = Opened();
            byte[] again = Bytes("theirs again");
            replaced = 0;
            disk.Before = (name, number) => { if (name == "Replace") disk.Files[Path1] = ++replaced == 1 ? theirs : again; return null; };
            saved = Save(store, Path1, Content("mine"), version);

            Assert.Equal(FileProblem.Changed, saved.Problem);
            Assert.Same(theirs, disk.Files[Path1]);
            Assert.Same(again, disk.Files[saved.Left]);
            Assert.Contains("'" + Path.GetFileName(saved.Left) + "'", saved.Reason);
        }

        // Two projects on one file, which a window opened by two paths can bring: the second to save meets a change, not its own work.
        [Fact]
        public void Two_projects_on_one_file_do_not_take_each_others_saves_for_their_own()
        {
            var (disk, store, first) = Opened();
            FileVersion second = Open(store, Path1).Version;

            Assert.Equal(FileProblem.None, Save(store, Path1, Content("first"), first).Problem);
            Assert.Equal(FileProblem.Changed, Save(store, Path1, Content("second"), second).Problem);
            Assert.Equal("first", MarkIn(disk.Files.Single().Value));
        }

        // The program that holds the file moves it away while the save waits, so there is nothing to set aside.
        [Fact]
        public void A_held_file_that_is_then_moved_away_leaves_nothing_to_name()
        {
            var (disk, store, version) = Opened();
            bool held = true;
            disk.Before = (name, number) => name == "Replace" && held ? Error(32) : null;
            disk.WhilePaused = () => { held = false; disk.Files.Remove(Path1); return Task.CompletedTask; };

            ProjectFileSaved saved = Save(store, Path1, Content("new"), version);

            Assert.Equal((FileProblem.None, null), (saved.Problem, saved.Left));
            Assert.Equal("new", MarkIn(disk.Files.Single().Value));
        }

        // Two saves of one project: the first waits for a held file, and the second does not overtake it.
        [Fact]
        public async Task A_later_save_is_the_one_that_stays()
        {
            var (disk, store, version) = Opened();
            var free = new TaskCompletionSource<object>();
            bool held = true;
            disk.Before = (name, number) => name == "Replace" && held ? Error(32) : null;
            disk.WhilePaused = () => free.Task;

            Task<ProjectFileSaved> first = store.SaveAsync(Path1, Content("first"), version), second = store.SaveAsync(Path1, Content("second"), version);
            Assert.False(first.IsCompleted || second.IsCompleted);
            held = false;
            free.SetResult(null);

            Assert.Equal((FileProblem.None, FileProblem.None), ((await first).Problem, (await second).Problem));
            Assert.Equal("second", MarkIn(disk.Files.Single().Value));
        }

        // Its bytes are there already, so nothing has to take anything's place, though Excel holds the file.
        [Fact]
        public void A_project_saved_again_unchanged_asks_for_nothing()
        {
            var (disk, store, version) = Opened("same");
            disk.Before = (name, number) => name == "Replace" || name == "WriteNew" ? Error(32) : null;

            ProjectFileSaved saved = Save(store, Path1, Content("same"), version);

            Assert.Equal((FileProblem.None, null), (saved.Problem, saved.Left));
            Assert.NotNull(saved.Version);
            Assert.Single(disk.Files);
        }

        // The drive goes while the new file is half written: what is left of it is no project, and is not called one.
        [Fact]
        public void A_half_written_file_is_not_said_to_hold_the_project()
        {
            var (disk, store, version) = Opened();
            disk.HalfWritten = true;
            disk.After = (name, number) => { if (name == "WriteNew") disk.Gone = true; return disk.Gone ? Error(64) : null; };

            ProjectFileSaved saved = Save(store, Path1, Content("new"), version);

            Assert.Equal(FileProblem.DriveGone, saved.Problem);
            Assert.Null(MarkIn(disk.Files[saved.Left]));
            Assert.DoesNotContain("is kept", saved.Reason);
            Assert.Contains("is left in '" + Path.GetFileName(saved.Left) + "' in the same folder. It is of no use", saved.Reason);
            Assert.Equal("old", MarkIn(disk.Files[Path1]));
        }

        private static ProjectFileContent WithLogos(string data) => new ProjectFileContent(Content("old").Tables, projectData: data);

        private const string Logos = "<logos xmlns='urn:mbi:project' version='1'/>", Declared = "<?xml version='1.0' encoding='utf-16'?>";

        [Fact]
        public void Logos_another_program_changed_are_not_written_over()
        {
            var (disk, store, version) = Opened();
            byte[] theirs = ProjectFileWriter.Write(Book.Format(), WithLogos(Logos));
            disk.Files[Path1] = theirs;
            Assert.Equal(FileProblem.Changed, Save(store, Path1, Content("new"), version).Problem);
            Assert.Same(theirs, disk.Files[Path1]);
        }

        [Fact]
        public void A_save_that_loses_the_logos_is_not_a_save()
        {
            var (disk, _, version) = Opened();
            byte[] old = disk.Files[Path1];
            var store = new ProjectFileStore(Book.Format(), disk, (ProjectFormat format, ProjectFileContent content, out string reason) =>
                { reason = null; return ProjectFileWriter.Write(format, new ProjectFileContent(content.Tables)); });
            ProjectFileSaved saved = Save(store, Path1, WithLogos(Logos), version);
            Assert.Equal(FileProblem.Other, saved.Problem);
            Assert.Contains("did not read back", saved.Reason);
            Assert.Empty(disk.Calls);
            Assert.Same(old, disk.Files[Path1]);
        }

        [Fact]
        public void Logos_that_came_from_excel_with_a_declaration_are_saved()
        {
            var (disk, store, version) = Opened();
            var saved = Save(store, Path1, WithLogos(Declared + Logos), version);
            Assert.Equal(FileProblem.None, saved.Problem);
            Assert.Equal(FileProblem.None, Save(store, Path1, Content("new"), saved.Version).Problem);
        }

        // This store wrote both files, but one now stands where the other was.
        [Fact]
        public void A_file_put_in_another_projects_place_is_a_change_there()
        {
            const string path2 = @"C:\Projects\Tower B.xlsx";
            var (disk, store, version) = Opened();
            FileVersion b = Save(store, path2, Content("B"), null).Version;
            Assert.Equal(FileProblem.None, Save(store, Path1, Content("A"), version).Problem);
            disk.Files[path2] = disk.Files[Path1];

            Assert.Equal(FileProblem.Changed, Save(store, path2, Content("B2"), b).Problem);
            Assert.Equal("A", MarkIn(disk.Files[path2]));
        }

        [Fact]
        public void A_new_file_that_cannot_be_cleared_away_after_a_failure_is_named()
        {
            var (disk, store, version) = Opened();
            disk.Before = (name, number) => name == "Replace" ? Error(5) : name == "Delete" ? new UnauthorizedAccessException() : null;

            ProjectFileSaved saved = Save(store, Path1, Content("new"), version);

            Assert.Equal("new", MarkIn(disk.Files[saved.Left]));
            Assert.Contains("'" + Path.GetFileName(saved.Left) + "'", saved.Reason);
        }

        // ---- the save's own files

        // Windows takes 259 letters. A path that is taken for the project is taken for the files beside it, or a project would open and never save.
        [Theory]
        [InlineData("A.xlsx")]
        [InlineData("P1.xlsx")]
        [InlineData("Tower A.xlsx")]
        [InlineData("A tower with a long name indeed.xlsx")]
        public void The_files_of_a_save_have_names_no_longer_than_the_projects(string name)
        {
            string path = @"C:\Projects\" + name;
            var disk = new FakeDisk();
            var store = new ProjectFileStore(Book.Format(), disk);
            FileVersion version = Save(store, path, Content("P1"), null).Version;
            for (int i = 0; i < 40; i++)
            {
                version = Save(store, path, Content("P" + i), version).Version;
                foreach (string own in new[] { Path.GetFileName(disk.Asked.File), Path.GetFileName(disk.Asked.Backup) })
                {
                    Assert.InRange(own.Length, 6, name.Length);
                    Assert.StartsWith("~", own);
                    Assert.EndsWith(".tmp", own);
                }
                Assert.NotEqual(disk.Asked.File, disk.Asked.Backup);
            }
            Assert.Single(disk.Files);
        }

        [Fact]
        public void A_file_of_somebody_elses_with_such_a_name_is_left_alone()
        {
            var disk = new FakeDisk();
            var store = new ProjectFileStore(Book.Format(), disk);
            const string path = @"C:\Projects\A.xlsx";
            FileVersion version = Save(store, path, Content("P1"), null).Version;

            // All but four of the names a save can take here.
            byte[] theirs = { 1 };
            foreach (char letter in "0123456789abcdefghijklmnopqrstuv") disk.Files.Add(@"C:\Projects\~" + letter + ".tmp", theirs);
            for (int i = 0; i < 20; i++)
            {
                ProjectFileSaved saved = Save(store, path, Content("P" + i), version);
                Assert.True(saved.Problem == FileProblem.None, saved.Reason);
                version = saved.Version;
                Assert.Equal(32, disk.Files.Count(f => ReferenceEquals(f.Value, theirs)));
                Assert.Equal(33, disk.Files.Count);
            }

            // With every name taken the save says so, and still takes none.
            foreach (char letter in "wxyz") disk.Files.Add(@"C:\Projects\~" + letter + ".tmp", theirs);
            ProjectFileSaved full = Save(store, path, Content("last"), version);
            Assert.Contains("names like '~a.tmp'", full.Reason);
            Assert.Equal((36, 37), (disk.Files.Count(f => ReferenceEquals(f.Value, theirs)), disk.Files.Count));

            // Nor where one is free for the new file and none for the old one.
            disk.Files.Remove(@"C:\Projects\~z.tmp");
            full = Save(store, path, Content("last"), version);
            Assert.Contains("names like '~a.tmp'", full.Reason);
            Assert.Equal((35, 36, null), (disk.Files.Count(f => ReferenceEquals(f.Value, theirs)), disk.Files.Count, full.Left));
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

            // A file held for a moment is waited for here too.
            disk.Files[Path1] = Bytes("P1");
            int left = 2;
            disk.Before = (name, number) => left-- > 0 ? Error(32) : null;
            Assert.Equal(FileProblem.None, Open(store, Path1).Problem);

            disk.Before = (name, number) => Error(32);
            Assert.Equal(FileProblem.Held, Open(store, Path1).Problem);
            Assert.EndsWith("then open it again.", Open(store, Path1).Reason);
        }

        [Fact]
        public void A_path_with_no_folder_is_the_callers_mistake()
        {
            var store = new ProjectFileStore(Book.Format());
            Assert.Throws<ArgumentException>(() => Open(store, "Tower A.xlsx"));
            foreach (string path in new[] { @"C:\Projects\", @"C:\Projects\Pile 1:50.xlsx", @"C:\Projects\Piles?.xlsx", @"sub\Tower A.xlsx", @"\Tower A.xlsx", "C:Tower A.xlsx" })
                Assert.Throws<ArgumentException>(() => Save(store, path, Content("x"), null));
            Assert.Throws<ArgumentNullException>(() => Save(store, Path1, null, null));
            Assert.Throws<ArgumentNullException>(() => new ProjectFileStore(null));
        }

        // ---- on Windows' own disk

        // A folder of the test's own, emptied and taken away after it.
        private static void InAFolder(Action<string> test)
        {
            string folder = Path.Combine(Path.GetTempPath(), "PFT-" + Guid.NewGuid().ToString("N").Substring(0, 12));
            Directory.CreateDirectory(folder);
            try
            {
                test(folder);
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

        private static string MarkAt(ProjectFileStore store, string path)
        {
            ProjectFileOpened opened = Open(store, path);
            Assert.True(opened.Problem == FileProblem.None, opened.Problem + " " + opened.Reason);
            return opened.Version.Content.Tables[0].Rows[0][0].Text;
        }

        [Fact]
        public void On_a_real_disk_a_save_goes_through_and_a_held_or_read_only_file_stays_as_it_was() => InAFolder(folder =>
        {
            string path = Path.Combine(folder, "Tower A.xlsx");
            var store = new ProjectFileStore(Book.Format());
            FileVersion version = Save(store, path, Content("P1"), null).Version;
            version = Save(store, path, Content("P2"), version).Version;
            Assert.Equal("P2", MarkAt(store, path));

            // As Excel holds a workbook it has open: others may read what it saved last, and nobody may take its place.
            using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.Read))
            {
                Assert.Equal("P2", MarkAt(store, path));
                Assert.Equal(FileProblem.Held, Save(store, path, Content("P3"), version).Problem);
            }
            System.IO.File.SetAttributes(path, FileAttributes.ReadOnly);
            Assert.Equal(FileProblem.ReadOnlyFile, Save(store, path, Content("P3"), version).Problem);
            System.IO.File.SetAttributes(path, FileAttributes.Normal);
            Assert.Equal("P2", MarkAt(store, path));
            Assert.Equal(new[] { path }, Directory.GetFiles(folder));

            Assert.Equal(FileProblem.FolderGone, Save(store, Path.Combine(folder, "gone", "Tower A.xlsx"), Content("P3"), null).Problem);
        });

        // While the save waits, the program that holds the file saves it and lets go, as Excel does.
        [Fact]
        public void On_a_real_disk_what_the_holder_saves_meanwhile_is_kept() => InAFolder(folder =>
        {
            string path = Path.Combine(folder, "Tower A.xlsx");
            var store = new ProjectFileStore(Book.Format());
            FileVersion version = Save(store, path, Content("old"), null).Version;
            Task<ProjectFileSaved> saving;
            using (var holder = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.Read))
            {
                saving = store.SaveAsync(path, Content("mine"), version);
                byte[] theirs = Bytes("theirs");
                holder.SetLength(0);
                holder.Write(theirs, 0, theirs.Length);
            }
            ProjectFileSaved saved = saving.GetAwaiter().GetResult();

            Assert.Equal(FileProblem.Changed, saved.Problem);
            Assert.Equal("theirs", MarkAt(store, path));
            Assert.Equal(new[] { path }, Directory.GetFiles(folder));
        });

        [Fact]
        public void Windows_keeps_the_old_file_under_the_backups_name_and_moves_onto_none() => InAFolder(folder =>
        {
            string a = Path.Combine(folder, "a"), b = Path.Combine(folder, "b"), c = Path.Combine(folder, "c");
            bool made = false;
            WindowsDisk.Instance.WriteNew(a, new byte[] { 1 }, () => made = true);
            WindowsDisk.Instance.WriteNew(b, new byte[] { 2 }, () => { });
            Assert.True(made);
            Assert.Throws<IOException>(() => WindowsDisk.Instance.WriteNew(a, new byte[] { 3 }, () => throw new InvalidOperationException()));

            WindowsDisk.Instance.Replace(b, a, c);
            Assert.Equal((2, 1, false), (System.IO.File.ReadAllBytes(a)[0], System.IO.File.ReadAllBytes(c)[0], System.IO.File.Exists(b)));

            Assert.Throws<IOException>(() => WindowsDisk.Instance.Move(a, c));
            Assert.Equal((2, 1), (System.IO.File.ReadAllBytes(a)[0], System.IO.File.ReadAllBytes(c)[0]));
        });

        // A company's folder: people may change its files, and not who may. Windows then refuses a plain replacing, though the save can be done.
        [Fact]
        public void In_a_folder_where_one_may_write_and_not_give_rights_a_project_is_saved_again_and_again() => InAFolder(folder =>
        {
            var info = new DirectoryInfo(folder);
            DirectorySecurity rights = info.GetAccessControl();
            rights.SetAccessRuleProtection(true, false);
            foreach (SecurityIdentifier who in new[] { WindowsIdentity.GetCurrent().User, new SecurityIdentifier("S-1-3-4") })
                rights.AddAccessRule(new FileSystemAccessRule(who, FileSystemRights.Modify, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
            info.SetAccessControl(rights);

            string path = Path.Combine(folder, "Tower A.xlsx");
            var store = new ProjectFileStore(Book.Format());
            FileVersion version = null;
            foreach (string mark in new[] { "P1", "P2", "P3" })
            {
                ProjectFileSaved saved = Save(store, path, Content(mark), version);
                Assert.True(saved.Problem == FileProblem.None, saved.Problem + " " + saved.Reason);
                version = saved.Version;
            }
            Assert.Equal("P3", MarkAt(store, path));
            Assert.Equal(new[] { path }, Directory.GetFiles(folder));
        });
    }
}
