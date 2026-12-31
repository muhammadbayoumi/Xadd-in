using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using mbi.platform.editing;
using mbi.platform.modules;
using mbi.platform.projects;
using mbi.project.file;
using Xunit;

namespace Project.File.Tests
{
    /// <summary>
    /// The copies of unsaved work on the real disk (#1956, section 4.4): every cell comes back as it was, a running program's copies are left alone, and
    /// no moment is without a whole one. When a project keeps one is <c>RecoveryTests</c>' in the core.
    /// </summary>
    public sealed class RecoveryFolderTests : IDisposable, IModuleLog
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), "mbi-copies-" + Guid.NewGuid().ToString("N"), "Unsaved");
        private readonly List<string> _logged = new List<string>();
        private readonly List<RecoveryFolder> _made = new List<RecoveryFolder>();
        private static readonly DateTimeOffset Now = new DateTimeOffset(2026, 12, 27, 10, 42, 7, TimeSpan.FromHours(3)).AddTicks(1234567);

        private RecoveryFolder Program()
        {
            var made = new RecoveryFolder(_folder, this);
            _made.Add(made);
            return made;
        }

        private string[] Files() => !Directory.Exists(_folder) ? new string[0] : Directory.GetFiles(_folder, "*.copy", SearchOption.AllDirectories).OrderBy(f => f).ToArray();

        private static RecoveryCopy Copy(string mark = "P1", int minutes = 0, FileVersion version = null) => new RecoveryCopy("DuctX", "Tower A", null, Now.AddMinutes(minutes),
            new ProjectFileContent(new[] { new TableContent("piles", "DuctX_Piles", 4, new[] { "Mark" }, new[] { new[] { CellValue.FromText(mark) } }) }), version,
            new Dictionary<string, IReadOnlyDictionary<string, string>>());

        private static string MarkOf(RecoveryCopy copy) => copy.Content.Tables.Single().Rows.Single().Single().Text;

        private static async Task Kept(RecoveryFolder program, string id, RecoveryCopy copy) => Assert.Null(await program.KeepAsync(id, copy));

        // What an .xlsx would refuse or change: a text of any length, half a pair of letters, headers that are blank or alike, a table that begins elsewhere.
        [Fact]
        public async Task Every_cell_comes_back_as_it_was()
        {
            var tables = new[]
            {
                new TableContent("piles", "DuctX_Piles", 17, new[] { "Mark", "", "mark", "Mark", " Mine\n" }, new[]
                {
                    new[] { CellValue.FromText(new string('x', 40000) + "\u0000\uD800\u0627\r\n"), CellValue.FromNumber(0.1 + 0.2), CellValue.FromBoolean(true), CellValue.FromError(2042), CellValue.Empty },
                    new[] { CellValue.FromText(""), CellValue.FromNumber(-1.7976931348623157E+308), CellValue.FromBoolean(false), CellValue.FromError(2007), CellValue.FromText(" ") },
                }),
                new TableContent("settings", "DuctX_Settings", 4, new[] { "Cover" }, new CellValue[0][]),
            };
            // A newer version's file with a table missing, a formula that has no saved value, a question, and dates from 1904.
            ProjectFileRead read = new Book().Length("<c r=\"B5\"><f>A1*2</f></c>").Property("DuctX.FileFormat", "<vt:i4>9</vt:i4>").Property("DuctX.OpenQuestions", "<vt:lpwstr>{was}</vt:lpwstr>")
                .Change(Book.Workbook, "filterPrivacy=\"1\"", "filterPrivacy=\"1\" date1904=\"1\"").Read();
            Assert.NotNull(read.ReadOnlyReason);
            var names = new Dictionary<string, IReadOnlyDictionary<string, string>>
            {
                ["piles"] = new Dictionary<string, string> { ["P1"] = "P9", ["P2\u001F1"] = "P2\u001F2" }, ["settings"] = new Dictionary<string, string>(),
            };
            var version = new DiskVersion("abc", read) { Tried = "def" };
            await Kept(Program(), "a", new RecoveryCopy("DuctX", "Tower A", @"C:\Jobs\برج أ.xlsx", Now, new ProjectFileContent(tables, null, "{now}", true), version, names, true));
            _made[0].Dispose();

            RecoveryCopy back = (await Program().TakeOverAsync()).Single().Value;
            Assert.Equal(("DuctX", "Tower A", @"C:\Jobs\برج أ.xlsx", Now, Now.Offset), (back.Product, back.Name, back.Path, back.KeptAt, back.KeptAt.Offset));
            Same(tables, back.Content.Tables);
            Assert.Equal(("{now}", true, null), (back.Content.OpenQuestions, back.Content.Date1904, back.Content.Results));
            var was = Assert.IsType<DiskVersion>(back.Version);
            Assert.Equal(("abc", "def"), (was.Hash, was.Tried));
            Same(read.Tables, was.Content.Tables);
            Assert.Equal((FileOutcome.Read, "settings", "piles Length 5 NoSavedValue", read.ReadOnlyReason, "{was}", true), (was.Content.Outcome, was.Content.Missing.Single(),
                was.Content.Unread.Select(u => u.TableId + " " + u.Header + " " + u.SheetRow + " " + u.Reason).Single(), was.Content.ReadOnlyReason, was.Content.OpenQuestions, was.Content.Date1904));
            Assert.Equal("P9", back.Names["piles"]["p1"]);
            Assert.Equal((2, 0), (back.Names["piles"].Count, back.Names["settings"].Count));
            Assert.True(back.IsFileOther);

            void Same(IReadOnlyList<TableContent> these, IReadOnlyList<TableContent> those)
            {
                Assert.Equal(these.Select(t => (t.TableId, t.ExcelName, t.HeaderRow, t.Rows.Count)), those.Select(t => (t.TableId, t.ExcelName, t.HeaderRow, t.Rows.Count)));
                Assert.All(these.Zip(those, (a, b) => (a, b)), t => Assert.True(t.a.HoldsWhat(t.b)));
            }
        }

        [Fact]
        public async Task A_running_programs_copies_are_left_and_an_ended_ones_are_taken_over()
        {
            RecoveryFolder first = Program(), second = Program();
            Assert.Empty(await first.TakeOverAsync());
            Assert.False(Directory.Exists(_folder));
            await Kept(first, "a", Copy("P1"));
            await Kept(first, "b", Copy("P2", 5));
            Assert.Empty(await second.TakeOverAsync());
            Assert.Empty(await first.TakeOverAsync());

            first.Dispose();
            Assert.Equal("The program is ending.", await first.KeepAsync("a", Copy("P3")));
            Assert.Equal(new[] { "b P2", "a P1" }, (await second.TakeOverAsync()).Select(c => c.Key + " " + MarkOf(c.Value)));

            // They are the second one's now, under the same ids: the first one's folder is gone, and a third program finds nothing.
            Assert.Single(Directory.GetDirectories(_folder));
            Assert.Empty(await Program().TakeOverAsync());
            Assert.Null(await second.ForgetAsync("a"));
            await Kept(second, "b", Copy("P5"));
            second.Dispose();
            Assert.Equal("b P5", (await Program().TakeOverAsync()).Select(c => c.Key + " " + MarkOf(c.Value)).Single());
            Assert.Empty(_logged);
        }

        [Fact]
        public async Task A_copy_takes_the_place_of_the_one_before_it_and_nothing_is_left_of_one_let_go()
        {
            RecoveryFolder program = Program();
            for (int i = 1; i <= 12; i++) await Kept(program, "a", Copy("P" + i));
            await Kept(program, "ab", Copy("Q"));
            Assert.Equal(2, Files().Length);
            Assert.Null(await program.ForgetAsync("a"));
            Assert.Null(await program.ForgetAsync("a"));
            Assert.Null(await program.ForgetAsync("never"));
            Assert.StartsWith("ab-", Path.GetFileName(Files().Single()));
            Assert.Null(await program.ForgetAsync("ab"));
            program.Dispose();
            Assert.Empty(Directory.GetDirectories(_folder));
        }

        // The program ended as it wrote, so the newest is half a copy: the one before it counts. A newer version's, or a broken one alone, stays and is said.
        [Theory]
        [InlineData("half")]
        [InlineData("empty")]
        [InlineData("changed")]
        [InlineData("hash")]
        [InlineData("no version")]
        [InlineData("newer")]
        public async Task The_newest_whole_copy_counts(string what)
        {
            RecoveryFolder program = Program();
            await Kept(program, "a", Copy("P1"));
            byte[] whole = System.IO.File.ReadAllBytes(Files().Single());
            string newest = Files().Single().Replace("00000001", "00000002");
            byte[] broken = whole.ToArray();
            if (what == "changed") broken[broken.Length - 9] ^= 1;
            if (what == "hash") broken[20] ^= 1;
            if (what == "no version") broken[8] = 0;
            if (what == "newer") broken[8] = 2;
            System.IO.File.WriteAllBytes(newest, what == "half" ? whole.Take(whole.Length / 2).ToArray() : what == "empty" ? new byte[0] : broken);
            System.IO.File.Copy(newest, newest.Replace("a-00000002", "c-00000001"));
            program.Dispose();

            // An older one is no stand-in for the newer version's: that is the work the user did last.
            RecoveryFolder next = Program();
            IReadOnlyList<KeyValuePair<string, RecoveryCopy>> found = await next.TakeOverAsync();
            Assert.Contains(Files(), f => Path.GetFileName(f) == "c-00000001.copy");
            if (what == "newer")
            {
                Assert.Empty(found);
                Assert.Equal((2, 3), (_logged.Count(m => m.Contains("A newer version wrote it.")), Files().Length));
                return;
            }
            Assert.Equal("a P1", found.Select(c => c.Key + " " + MarkOf(c.Value)).Single());
            Assert.Contains("It was not written whole.", Assert.Single(_logged));

            // The broken one went as the whole one before it was taken over, and is not said again at each start.
            Assert.Equal(new[] { "a-00000001.copy", "c-00000001.copy" }, Files().Select(Path.GetFileName).OrderBy(f => f));
            await Kept(next, "a", Copy("P4"));
            next.Dispose();
            Assert.Equal("P4", MarkOf((await Program().TakeOverAsync()).Single().Value));
        }

        // Two generations are there, since the program ended between them, and a virus scanner reads one of them after the start.
        [Theory]
        [InlineData(2, 200)]
        [InlineData(1, 200)]
        [InlineData(2, 5000)]
        [InlineData(1, 5000)]
        public async Task An_older_copy_never_stands_in_for_the_newest(int held, int milliseconds)
        {
            RecoveryFolder program = Program();
            await Kept(program, "a", Copy("P1"));
            string first = Files().Single(), newest = first.Replace("00000001", "00000002");
            byte[] older = System.IO.File.ReadAllBytes(first);
            await Kept(program, "a", Copy("P2"));
            System.IO.File.WriteAllBytes(first, older);
            program.Dispose();

            RecoveryFolder next = Program();
            Task<IReadOnlyList<KeyValuePair<string, RecoveryCopy>>> taking;
            var scanner = new FileStream(held == 1 ? first : newest, FileMode.Open, FileAccess.Read, held == 1 ? FileShare.Read : FileShare.None);
            using (scanner)
            {
                taking = next.TakeOverAsync();
                if (milliseconds > 1500) Assert.Empty(await taking);
                else await Task.Delay(milliseconds);
            }
            if (milliseconds > 1500)
            {
                // Both are where they were, and the next program has the newest.
                Assert.Contains("stays where it is", Assert.Single(_logged));
                Assert.Contains("from '" + (held == 1 ? first : newest) + "'", _logged.Single());
                Assert.Equal(2, Files().Length);
                taking = Program().TakeOverAsync();
            }
            Assert.Equal("a P2", (await taking).Select(c => c.Key + " " + MarkOf(c.Value)).Single());
            Assert.Single(Files());
        }

        // A virus scanner holds the copy as it is let go. However the program ends after that, the work the user saved or threw away does not come back.
        [Theory]
        [InlineData("the next call")]
        [InlineData("the end")]
        [InlineData("the next program")]
        public async Task What_was_let_go_and_held_never_comes_back(string goesBy)
        {
            RecoveryFolder program = Program();
            await Kept(program, "a", Copy());
            using (new FileStream(Files().Single(), FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                Assert.Null(await program.ForgetAsync("a"));
                Assert.Equal(2, Files().Length);
                if (goesBy == "the next program") program.Dispose();
            }
            if (goesBy == "the next call") Assert.Null(await program.ForgetAsync("b"));
            if (goesBy == "the end") program.Dispose();
            if (goesBy == "the next program") Assert.Empty(await Program().TakeOverAsync());
            Assert.Empty(Files());
            Assert.Empty(_logged);
        }

        // The disk is full halfway: no part of a copy is left to fill it further, and the one before it stands.
        [Fact]
        public async Task A_copy_that_could_not_be_written_leaves_nothing_of_itself()
        {
            var disk = new FullDisk();
            var program = new RecoveryFolder(_folder, this, disk);
            _made.Add(program);
            await Kept(program, "a", Copy("P1"));
            disk.IsFull = true;
            Assert.Equal("There is not enough space.", await program.KeepAsync("a", Copy("P2")));
            Assert.Equal("There is not enough space.", await program.KeepAsync("b", Copy("P3")));
            Assert.Equal((12, "a-00000001.copy"), (disk.Tries, Path.GetFileName(Files().Single())));

            // Held too, so nothing can say that it is gone: that is told, and it goes once it can.
            using (new FileStream(Files().Single(), FileMode.Open, FileAccess.Read, FileShare.Read)) Assert.Equal("There is not enough space.", await program.ForgetAsync("a"));
            Assert.Single(Files());
            Assert.Null(await program.ForgetAsync("a"));
            Assert.Empty(Files());
        }

        // The user saves while a scanner holds the copy, types on, saves and types on: the newest counts each time, and what is kept again is not let go once more.
        [Fact]
        public async Task A_copy_that_is_kept_again_after_it_was_let_go_stays()
        {
            RecoveryFolder program = Program();
            await Kept(program, "a", Copy("P1"));
            using (new FileStream(Files().Single(), FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                Assert.Null(await program.ForgetAsync("a"));
                await Kept(program, "a", Copy("P2"));
                Assert.Null(await program.ForgetAsync("a"));
                await Kept(program, "a", Copy("P3"));
                Assert.Equal(2, Files().Length);
            }
            await Kept(program, "b", Copy("P4"));
            program.Dispose();
            Assert.Equal(new[] { "a P3", "b P4" }, (await Program().TakeOverAsync()).Select(c => c.Key + " " + MarkOf(c.Value)).OrderBy(c => c));
        }

        [Theory]
        [InlineData("memory")]
        [InlineData("locked")]
        [InlineData("missing")]
        [InlineData("broken")]
        public async Task One_unreadable_copy_is_named_and_does_not_stop_the_others(string failure)
        {
            RecoveryFolder program = Program();
            await Kept(program, "a", Copy());
            string path = Files().Single();
            if (failure == "memory")
            {
                // A failed allocation says nothing about whether the newest copy is whole.
                path = Path.Combine(Path.GetDirectoryName(path), "a-00000002.copy");
                System.IO.File.WriteAllBytes(path, RecoveryForm.Write(Copy("P3")));
            }
            await Kept(program, "b", Copy("P2"));
            program.Dispose();

            byte[] Read(string file)
            {
                if (file != path) return System.IO.File.ReadAllBytes(file);
                if (failure == "memory") throw new OutOfMemoryException();
                if (failure == "missing") throw new DirectoryNotFoundException();
                if (failure == "locked") throw new IOException();
                return new byte[0];
            }

            using (var next = new RecoveryFolder(_folder, this, WindowsDisk.Instance, Read))
            {
                Assert.Equal("b", Assert.Single(await next.TakeOverAsync()).Key);
                Assert.Contains(path, Assert.Single(_logged));
                Assert.Equal(_logged, next.RecoveryWarnings);
                Assert.Contains("Restart the program", _logged.Single());
                if (failure == "memory") Assert.Contains("memory", _logged.Single());
                Assert.True(System.IO.File.Exists(path));
                var restored = Assert.Single(await Program().TakeOverAsync());
                Assert.Equal("a", restored.Key);
                Assert.Equal(failure == "memory" ? "P3" : "P1", MarkOf(restored.Value));
            }
        }

        [Fact]
        public async Task Running_out_of_memory_reporting_a_warning_keeps_the_copies_already_moved()
        {
            using (var program = Program())
            {
                await Kept(program, "a", Copy());
                await Kept(program, "b", Copy());
            }
            _throwOnWarning = true;
            using var next = new RecoveryFolder(_folder, this, WindowsDisk.Instance,
                file => Path.GetFileName(file).StartsWith("b-") ? throw new OutOfMemoryException() : System.IO.File.ReadAllBytes(file));
            Assert.Equal("a", Assert.Single(await next.TakeOverAsync()).Key);
            Assert.Single(_logged);
        }

        [Theory]
        [InlineData(true, false)]
        [InlineData(false, false)]
        [InlineData(false, true)]
        public async Task A_retry_keeps_the_first_warning_and_skips_a_copy_that_needed_too_much_memory(bool taken, bool memory)
        {
            using (var program = Program())
            {
                await Kept(program, "a", Copy());
                await Kept(program, "b", Copy());
            }
            int passes = 0, reads = 0;
            string[] ListCopies(string folder) => ++passes > 1 && taken ? Array.Empty<string>() : Directory.GetFiles(folder, "*.copy");
            byte[] Read(string file)
            {
                if (Path.GetFileName(file).StartsWith("a-"))
                {
                    reads++;
                    if (memory) throw new OutOfMemoryException();
                    return Array.Empty<byte>();
                }
                if (passes == 1) throw new IOException();
                return System.IO.File.ReadAllBytes(file);
            }
            using var next = new RecoveryFolder(_folder, this, WindowsDisk.Instance, Read, ListCopies);
            var found = await next.TakeOverAsync();
            Assert.Equal(2, passes);
            Assert.Equal(taken ? 0 : 1, found.Count);
            if (memory) Assert.Equal(1, reads);
            Assert.Contains("a-00000001.copy", Assert.Single(next.RecoveryWarnings));
            Assert.Equal(next.RecoveryWarnings, _logged);
        }

        [Fact]
        public async Task A_folder_that_runs_out_of_memory_keeps_the_first_and_last_results()
        {
            foreach (string id in new[] { "a", "b", "c" })
            {
                using var program = Program();
                await Kept(program, id, Copy(id));
            }
            var listed = new List<string>();
            string[] ListCopies(string folder)
            {
                string[] files = Directory.GetFiles(folder, "*.copy");
                listed.Add(files.Single());
                if (listed.Count == 2) throw new OutOfMemoryException();
                return files;
            }
            using var next = new RecoveryFolder(_folder, this, WindowsDisk.Instance, listCopies: ListCopies);
            var found = await next.TakeOverAsync();
            Assert.Equal(3, listed.Count);
            Assert.Equal(new[] { listed[0], listed[2] }.Select(f => Path.GetFileName(f).Substring(0, 1)).OrderBy(id => id),
                found.Select(c => MarkOf(c.Value)).OrderBy(id => id));
            Assert.Contains(Path.GetDirectoryName(listed[1]), Assert.Single(next.RecoveryWarnings));
            Assert.True(System.IO.File.Exists(listed[1]));
        }

        [Fact]
        public async Task Another_projects_retry_holds_the_lock_until_the_old_copy_is_gone()
        {
            var disk = new FullDisk();
            using var program = new RecoveryFolder(_folder, this, disk);
            await Kept(program, "a", Copy());
            using (new FileStream(Files().Single(), FileMode.Open, FileAccess.Read, FileShare.Read))
                Assert.Null(await program.ForgetAsync("a"));

            using var deleting = new ManualResetEventSlim();
            using var proceed = new ManualResetEventSlim();
            disk.Deleting = () => { deleting.Set(); Assert.True(proceed.Wait(5000)); };
            var retry = Task.Run(async () =>
            {
                try { await Kept(program, "b", Copy("P2")); }
                finally { deleting.Set(); }
            });
            Assert.True(deleting.Wait(5000));
            bool entered;
            try
            {
                object gate = typeof(RecoveryFolder).GetField("_toGo", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(program);
                entered = Monitor.TryEnter(gate);
                if (entered) Monitor.Exit(gate);
            }
            finally { proceed.Set(); }
            Assert.Same(retry, await Task.WhenAny(retry, Task.Delay(5000)));
            await retry;
            Assert.False(entered);
            await Kept(program, "a", Copy("P3"));
            program.Dispose();
            Assert.Equal(new[] { "P2", "P3" }, (await Program().TakeOverAsync()).Select(c => MarkOf(c.Value)).OrderBy(m => m));
        }

        private sealed class FullDisk : IProjectDisk
        {
            internal Action Deleting;
            internal bool IsFull;
            internal int Tries;

            public void WriteNew(string path, byte[] bytes, Action made)
            {
                if (!IsFull)
                {
                    WindowsDisk.Instance.WriteNew(path, bytes, made);
                    return;
                }
                Tries++;
                System.IO.File.WriteAllBytes(path, bytes.Take(bytes.Length / 2).ToArray());
                throw new IOException("There is not enough space.");
            }

            public bool Exists(string path) => throw new NotSupportedException();
            public bool HasRoot(string path) => throw new NotSupportedException();
            public bool IsReadOnly(string path) => throw new NotSupportedException();
            public byte[] Read(string path, int most) => throw new NotSupportedException();
            public void Replace(string file, string over, string backup) => throw new NotSupportedException();
            public void Move(string file, string to) => throw new NotSupportedException();
            public void Delete(string path)
            {
                Deleting?.Invoke();
                System.IO.File.Delete(path);
            }
            public Task Pause(int milliseconds) => throw new NotSupportedException();
        }

        [Fact]
        public async Task A_folder_that_cannot_be_made_is_said()
        {
            string inTheWay = Path.Combine(Path.GetDirectoryName(_folder), "file");
            Directory.CreateDirectory(Path.GetDirectoryName(_folder));
            System.IO.File.WriteAllText(inTheWay, "x");
            using (var nowhere = new RecoveryFolder(Path.Combine(inTheWay, "Unsaved"), this))
            {
                Assert.False(string.IsNullOrEmpty(await nowhere.KeepAsync("a", Copy())));
                Assert.Empty(await nowhere.TakeOverAsync());
                Assert.Null(await nowhere.ForgetAsync("a"));
            }
            Assert.Throws<ArgumentException>(() => new RecoveryFolder("Unsaved", this));
            Assert.Throws<ArgumentNullException>(() => new RecoveryFolder(_folder, null));
        }

        void IModuleLog.Info(string message) => _logged.Add(message);
        private bool _throwOnWarning;
        void IModuleLog.Warning(string message)
        {
            _logged.Add(message);
            if (_throwOnWarning) throw new OutOfMemoryException();
        }
        void IModuleLog.Error(string message, Exception exception) => _logged.Add(message);

        public void Dispose()
        {
            foreach (RecoveryFolder program in _made) program.Dispose();
            string made = Path.GetDirectoryName(_folder);
            if (Directory.Exists(made)) Directory.Delete(made, true);
        }
    }
}
