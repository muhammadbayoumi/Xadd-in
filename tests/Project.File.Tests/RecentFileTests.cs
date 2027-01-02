using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using mbi.platform.modules;
using mbi.platform.projects;
using mbi.project.file;
using Xunit;

namespace Project.File.Tests
{
    /// <summary>The list of recently used project files on the real disk.</summary>
    public sealed class RecentFileTests : IDisposable, IModuleLog
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), "mbi-recent-" + Guid.NewGuid().ToString("N"), "Recent");
        private readonly object _logGate = new object();
        private readonly List<string> _warnings = new List<string>();
        private readonly List<string> _errors = new List<string>();
        private static readonly DateTimeOffset Now = new DateTimeOffset(2027, 1, 2, 10, 42, 7, TimeSpan.FromHours(2)).AddTicks(1234567);

        [Fact]
        public async Task Nothing_there_gives_an_empty_list_and_makes_no_folder()
        {
            var file = new RecentFile(_folder, this);
            Assert.Empty(await file.ReadAsync());
            Assert.False(Directory.Exists(_folder));
            AssertNoLogs();

            Assert.Throws<ArgumentException>(() => new RecentFile(null, this));
            Assert.Throws<ArgumentException>(() => new RecentFile("   ", this));
            Assert.Throws<ArgumentException>(() => new RecentFile("Recent", this));
            Assert.Throws<ArgumentNullException>(() => new RecentFile(_folder, null));
            await Assert.ThrowsAsync<ArgumentNullException>(() => file.ChangeAsync(null));
        }

        [Fact]
        public async Task A_change_round_trips_for_a_second_instance_and_leaves_only_list_and_lock()
        {
            var arabic = new RecentProject("DuctX", @"D:\Jobs\برج أ.xlsx", Now);
            var special = new RecentProject("PipeY", "D:\\A & B\\<Tower \"1\">.xlsx", new DateTimeOffset(2026, 11, 5, 8, 15, 30, TimeSpan.FromHours(-5)).AddTicks(9876543));

            IReadOnlyList<RecentProject> firstWrite = await new RecentFile(_folder, this).ChangeAsync(_ => new[] { arabic });
            Assert.Single(firstWrite);
            Assert.Equal(new[] { "recent.lock", "recent.xml" }, FolderFiles());

            IReadOnlyList<RecentProject> secondWrite = await new RecentFile(_folder, this).ChangeAsync(all => RecentProjects.With(all, special));
            Assert.Equal(2, secondWrite.Count);
            Assert.Equal(new[] { "recent.lock", "recent.xml" }, FolderFiles());

            IReadOnlyList<RecentProject> read = await new RecentFile(_folder, this).ReadAsync();
            Assert.Equal(2, read.Count);
            Assert.Equal((arabic.Product, arabic.Path, arabic.UsedAt, arabic.UsedAt.Ticks, arabic.UsedAt.Offset),
                (read[0].Product, read[0].Path, read[0].UsedAt, read[0].UsedAt.Ticks, read[0].UsedAt.Offset));
            Assert.Equal((special.Product, special.Path, special.UsedAt, special.UsedAt.Ticks, special.UsedAt.Offset),
                (read[1].Product, read[1].Path, read[1].UsedAt, read[1].UsedAt.Ticks, read[1].UsedAt.Offset));
            AssertNoLogs();
        }

        [Theory]
        [InlineData("damaged")]
        [InlineData("empty")]
        [InlineData("wrong-root")]
        [InlineData("too-large")]
        public async Task Unreadable_or_oversized_file_gives_empty_list_and_one_warning_then_recovers(string kind)
        {
            Directory.CreateDirectory(_folder);
            string listPath = Path.Combine(_folder, "recent.xml");
            if (kind == "damaged") System.IO.File.WriteAllText(listPath, "<recent><project");
            else if (kind == "empty") System.IO.File.WriteAllBytes(listPath, Array.Empty<byte>());
            else if (kind == "wrong-root") System.IO.File.WriteAllText(listPath, "<other />");
            else System.IO.File.WriteAllText(listPath, // one byte over the limit, and a whole list but for that
                "<recent><project product=\"DuctX\" path=\"D:\\A\\Big.xlsx\" used=\"2027-01-02T10:42:00.0000000+02:00\" /></recent>".PadRight(1048576 + 1));

            var file = new RecentFile(_folder, this);
            Assert.Empty(await file.ReadAsync());
            AssertSafeWarnings(1);
            Assert.Equal("The list of recent projects could not be read, so it begins anew.", _warnings.Single());

            var row = new RecentProject("DuctX", @"D:\A\Tower A.xlsx", Now);
            IReadOnlyList<RecentProject> saved = await file.ChangeAsync(all => RecentProjects.With(all, row));
            Assert.NotNull(saved);
            Assert.Equal(row.Path, Assert.Single(saved).Path);

            int warningsAfterWrite = _warnings.Count;
            IReadOnlyList<RecentProject> readBack = await new RecentFile(_folder, this).ReadAsync();
            Assert.Equal((row.Product, row.Path, row.UsedAt, row.UsedAt.Offset),
                (readBack.Single().Product, readBack.Single().Path, readBack.Single().UsedAt, readBack.Single().UsedAt.Offset));
            AssertSafeWarnings(warningsAfterWrite, row.Path, "Tower A.xlsx");
        }

        [Fact]
        public async Task Bad_rows_are_skipped_and_unknown_attributes_and_elements_are_passed_over()
        {
            Directory.CreateDirectory(_folder);
            System.IO.File.WriteAllText(Path.Combine(_folder, "recent.xml"),
                "<recent version=\"9\">"
                + "<project product=\"DuctX\" path=\"D:\\A\\First.xlsx\" used=\"2027-01-02T10:42:00.0000000+02:00\" extra=\"1\" />"
                + "<project product=\"DuctX\" used=\"2027-01-02T10:42:00.0000000+02:00\" />"
                + "<project product=\"   \" path=\"D:\\A\\Blank.xlsx\" used=\"2027-01-02T10:42:00.0000000+02:00\" />"
                + "<project product=\"DuctX\" path=\"D:\\A\\BadTime.xlsx\" used=\"not-a-time\" />"
                + "<unknown foo=\"bar\" />"
                + "<project product=\"PipeY\" path=\"D:\\A\\Second.xlsx\" used=\"2027-01-02T11:00:00.0000000+02:00\"><child /></project>"
                + "</recent>");

            IReadOnlyList<RecentProject> rows = await new RecentFile(_folder, this).ReadAsync();
            Assert.Equal(new[] { @"D:\A\First.xlsx", @"D:\A\Second.xlsx" }, rows.Select(r => r.Path).ToArray());
            AssertNoLogs();
        }

        [Fact]
        public async Task Two_instances_making_twenty_changes_each_at_once_keep_all_forty_rows()
        {
            var first = new RecentFile(_folder, this);
            var second = new RecentFile(_folder, this);

            Task runFirst = Task.Run(async () =>
            {
                for (int i = 0; i < 20; i++)
                {
                    var row = new RecentProject("DuctX", @"D:\A\D" + i + ".xlsx", Now.AddMinutes(i));
                    await UntilItIsIn(first, row);
                }
            });
            Task runSecond = Task.Run(async () =>
            {
                for (int i = 0; i < 20; i++)
                {
                    var row = new RecentProject("PipeY", @"D:\B\P" + i + ".xlsx", Now.AddMinutes(i));
                    await UntilItIsIn(second, row);
                }
            });

            await Task.WhenAll(runFirst, runSecond);
            IReadOnlyList<RecentProject> allRows = await new RecentFile(_folder, this).ReadAsync();
            Assert.Equal(40, allRows.Count);
            Assert.Equal(20, allRows.Count(r => r.Product == "DuctX"));
            Assert.Equal(20, allRows.Count(r => r.Product == "PipeY"));
            Assert.Empty(_errors);
        }

        // On a slow machine the other one can hold the lock through all the tries. The answer null says that nothing was changed.
        private static async Task UntilItIsIn(RecentFile file, RecentProject row)
        {
            for (int i = 0; i < 20; i++) if (await file.ChangeAsync(all => RecentProjects.With(all, row)) != null) return;
            Assert.Fail("The lock was never free.");
        }

        [Fact]
        public async Task Lock_held_briefly_lets_the_change_through_and_held_always_returns_null_unchanged()
        {
            var original = new RecentProject("DuctX", @"D:\A\Original.xlsx", Now);
            var added = new RecentProject("DuctX", @"D:\A\Added.xlsx", Now.AddMinutes(1));
            var blocked = new RecentProject("DuctX", @"D:\A\Blocked.xlsx", Now.AddMinutes(2));
            var file = new RecentFile(_folder, this);
            Assert.NotNull(await file.ChangeAsync(_ => new[] { original }));

            string lockPath = Path.Combine(_folder, "recent.lock");
            string listPath = Path.Combine(_folder, "recent.xml");

            Task<IReadOnlyList<RecentProject>> changing;
            using (new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
            {
                changing = file.ChangeAsync(all => RecentProjects.With(all, added));
                await Task.Delay(200);
            }
            IReadOnlyList<RecentProject> wentThrough = await changing;
            Assert.NotNull(wentThrough);
            Assert.Equal(2, wentThrough.Count);
            AssertNoLogs();

            byte[] before = System.IO.File.ReadAllBytes(listPath);
            using (new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
            {
                Assert.Null(await file.ChangeAsync(all => RecentProjects.With(all, blocked)));
            }
            Assert.Equal(before, System.IO.File.ReadAllBytes(listPath));
            AssertSafeWarnings(1, original.Path, added.Path, blocked.Path, "Original.xlsx", "Added.xlsx", "Blocked.xlsx");
            Assert.Equal("The list of recent projects could not be saved: IOException", _warnings.Single());
        }

        [Fact]
        public async Task Replace_failure_returns_null_keeps_old_list_and_leftover_new_does_not_block_next_change()
        {
            var first = new RecentProject("DuctX", @"D:\A\First.xlsx", Now);
            var second = new RecentProject("DuctX", @"D:\A\Second.xlsx", Now.AddMinutes(1));
            Assert.NotNull(await new RecentFile(_folder, this).ChangeAsync(_ => new[] { first }));

            var disk = new FailingDisk { FailReplace = true };
            var failing = new RecentFile(_folder, this, disk);
            Assert.Null(await failing.ChangeAsync(all => RecentProjects.With(all, second)));
            Assert.Equal(6, disk.ReplaceTries);
            Assert.Equal(new[] { 50, 100, 200, 400, 750 }, disk.Pauses.ToArray());
            AssertSafeWarnings(1, first.Path, second.Path, "First.xlsx", "Second.xlsx");
            Assert.Equal("The list of recent projects could not be saved: IOException", _warnings.Single());
            Assert.Equal(first.Path, Assert.Single(await new RecentFile(_folder, this).ReadAsync()).Path);

            System.IO.File.WriteAllText(Path.Combine(_folder, "recent.new"), "leftover");
            IReadOnlyList<RecentProject> saved = await new RecentFile(_folder, this).ChangeAsync(all => RecentProjects.With(all, second));
            Assert.NotNull(saved);
            Assert.Equal(2, saved.Count);
            Assert.Equal(new[] { "recent.lock", "recent.xml" }, FolderFiles());
            Assert.Equal(2, (await new RecentFile(_folder, this).ReadAsync()).Count);
        }

        [Fact]
        public async Task Read_disk_failure_returns_null_with_one_safe_warning()
        {
            var row = new RecentProject("DuctX", @"D:\A\Hidden.xlsx", Now);
            Assert.NotNull(await new RecentFile(_folder, this).ChangeAsync(_ => new[] { row }));

            var disk = new FailingDisk { FailRead = true };
            Assert.Null(await new RecentFile(_folder, this, disk).ReadAsync());
            Assert.Equal(new[] { 50, 100, 200, 400, 750 }, disk.Pauses.ToArray());
            AssertSafeWarnings(1, row.Path, "Hidden.xlsx");
            Assert.Equal("The list of recent projects could not be read: UnauthorizedAccessException", _warnings.Single());
        }

        [Fact]
        public async Task Rows_with_invalid_xml_characters_are_left_out_while_valid_surrogate_pairs_stay()
        {
            var good = new RecentProject("DuctX", @"D:\A\Good.xlsx", Now);
            var loneSurrogate = new RecentProject("DuctX", "D:\\" + (char)0xD800 + ".xlsx", Now.AddMinutes(1));
            var badProduct = new RecentProject("Duct\u0001X", @"D:\A\BadProd.xlsx", Now.AddMinutes(2));
            var wholePair = new RecentProject("DuctX", "D:\\A\\\uD83D\uDCC4.xlsx", Now.AddMinutes(3));

            IReadOnlyList<RecentProject> answer = await new RecentFile(_folder, this).ChangeAsync(_ => new[] { good, loneSurrogate, badProduct, wholePair });
            Assert.Equal(new[] { good.Path, wholePair.Path }, answer.Select(r => r.Path).ToArray());

            IReadOnlyList<RecentProject> read = await new RecentFile(_folder, this).ReadAsync();
            Assert.Equal(new[] { good.Path, wholePair.Path }, read.Select(r => r.Path).ToArray());
            AssertNoLogs();
        }

        [Fact]
        public async Task Exception_from_change_reaches_caller_and_leaves_file_unchanged()
        {
            var original = new RecentProject("DuctX", @"D:\A\Stay.xlsx", Now);
            var file = new RecentFile(_folder, this);
            Assert.NotNull(await file.ChangeAsync(_ => new[] { original }));

            string listPath = Path.Combine(_folder, "recent.xml");
            byte[] before = System.IO.File.ReadAllBytes(listPath);

            var boom = new InvalidOperationException("boom");
            InvalidOperationException caught = await Assert.ThrowsAsync<InvalidOperationException>(() => file.ChangeAsync(_ => { throw boom; }));
            Assert.Same(boom, caught);

            var ioBoom = new IOException("from change");
            IOException ioCaught = await Assert.ThrowsAsync<IOException>(() => file.ChangeAsync(_ => { throw ioBoom; }));
            Assert.Same(ioBoom, ioCaught);

            Assert.Equal(before, System.IO.File.ReadAllBytes(listPath));
            AssertNoLogs();
        }

        [Fact]
        public async Task Twelve_changes_at_once_on_one_object_all_go_through()
        {
            // All the workbooks that are open in the spreadsheet program can be opened with one press.
            var file = new RecentFile(_folder, this);
            IReadOnlyList<RecentProject>[] answers = await Task.WhenAll(Enumerable.Range(0, 12).Select(i =>
                file.ChangeAsync(all => RecentProjects.With(all, new RecentProject("DuctX", @"D:\A\D" + i + ".xlsx", Now.AddMinutes(i))))));
            Assert.All(answers, Assert.NotNull);
            Assert.Equal(12, (await file.ReadAsync()).Count);
            AssertNoLogs();
        }

        [Fact]
        public async Task A_change_waits_for_the_one_of_another_program_and_sees_its_row()
        {
            var mine = new RecentProject("DuctX", @"D:\A\Mine.xlsx", Now);
            var theirs = new RecentProject("PipeY", @"D:\B\Theirs.xlsx", Now.AddMinutes(1));
            var isTheirsAsked = new System.Threading.ManualResetEventSlim();
            bool ranInside = false;
            Task<IReadOnlyList<RecentProject>> other = null;
            await new RecentFile(_folder, this).ChangeAsync(all =>
            {
                other = new RecentFile(_folder, this).ChangeAsync(read =>
                {
                    isTheirsAsked.Set();
                    return RecentProjects.With(read, theirs);
                });
                ranInside = isTheirsAsked.Wait(200);
                return RecentProjects.With(all, mine);
            });
            Assert.False(ranInside, "Two programs changed the list at the same time.");
            Assert.Equal(new[] { theirs.Path, mine.Path }, (await other).Select(row => row.Path));
            AssertNoLogs();
        }

        [Fact]
        public async Task A_read_while_the_list_is_being_replaced_never_finds_it_empty()
        {
            var file = new RecentFile(_folder, this);
            var row = new RecentProject("DuctX", @"D:\A\Stay.xlsx", Now);
            Assert.NotNull(await file.ChangeAsync(_ => new[] { row }));
            Task changing = Task.Run(async () =>
            {
                for (int i = 0; i < 60; i++) await file.ChangeAsync(all => all);
            });
            int empty = 0, reads = 0;
            while (!changing.IsCompleted)
            {
                IReadOnlyList<RecentProject> read = await new RecentFile(_folder, this).ReadAsync();
                reads++;
                if (read != null && read.Count == 0) empty++;
            }
            await changing;
            Assert.True(empty == 0, empty + " of " + reads + " reads were empty.");
        }

        [Fact]
        public async Task A_replacing_that_stopped_half_way_keeps_the_list()
        {
            var row = new RecentProject("DuctX", @"D:\A\Stay.xlsx", Now);
            var file = new RecentFile(_folder, this);
            Assert.NotNull(await file.ChangeAsync(_ => new[] { row }));

            // Windows can stop after the old list got the backup's name and before the new one is in its place.
            System.IO.File.Move(Path.Combine(_folder, "recent.xml"), Path.Combine(_folder, "recent.old"));
            Assert.Equal(row.Path, Assert.Single(await file.ReadAsync()).Path);
            Assert.Equal(2, (await file.ChangeAsync(all => RecentProjects.With(all, new RecentProject("DuctX", @"D:\A\New.xlsx", Now.AddMinutes(1))))).Count);
            Assert.Equal(new[] { "recent.lock", "recent.xml" }, FolderFiles());
            AssertNoLogs();
        }

        [Fact]
        public async Task A_change_that_gives_nothing_is_refused_and_leaves_the_file()
        {
            var file = new RecentFile(_folder, this);
            Assert.NotNull(await file.ChangeAsync(_ => new[] { new RecentProject("DuctX", @"D:\A\Stay.xlsx", Now) }));
            await Assert.ThrowsAsync<InvalidOperationException>(() => file.ChangeAsync(_ => null));
            Assert.Single(await file.ReadAsync());
            AssertNoLogs();
        }

        private string[] FolderFiles() => Directory.GetFiles(_folder).Select(Path.GetFileName).OrderBy(n => n, StringComparer.Ordinal).ToArray();

        private void AssertNoLogs()
        {
            Assert.Empty(_warnings);
            Assert.Empty(_errors);
        }

        private void AssertSafeWarnings(int expectedCount, params string[] forbidden)
        {
            Assert.Empty(_errors);
            Assert.Equal(expectedCount, _warnings.Count);
            string[] disallowed = new[] { _folder, Path.GetDirectoryName(_folder), "recent.xml", "recent.lock", "recent.new", "recent.old" }
                .Concat(forbidden)
                .Where(s => !string.IsNullOrEmpty(s))
                .ToArray();
            foreach (string message in _warnings)
            {
                foreach (string secret in disallowed)
                    Assert.True(message.IndexOf(secret, StringComparison.OrdinalIgnoreCase) < 0, "Warning leaked sensitive text: " + message);
            }
        }

        private sealed class FailingDisk : IProjectDisk
        {
            internal bool FailReplace;
            internal bool FailRead;
            internal int ReplaceTries;
            internal readonly List<int> Pauses = new List<int>();

            public bool Exists(string path) => WindowsDisk.Instance.Exists(path);
            public bool HasRoot(string path) => WindowsDisk.Instance.HasRoot(path);
            public bool IsReadOnly(string path) => WindowsDisk.Instance.IsReadOnly(path);

            public byte[] Read(string path, int most)
            {
                if (FailRead) throw new UnauthorizedAccessException("Access denied: " + path);
                return WindowsDisk.Instance.Read(path, most);
            }

            public void WriteNew(string path, byte[] bytes, Action made) => WindowsDisk.Instance.WriteNew(path, bytes, made);

            public void Replace(string file, string over, string backup)
            {
                if (FailReplace)
                {
                    ReplaceTries++;
                    throw new IOException("Cannot replace " + over);
                }
                WindowsDisk.Instance.Replace(file, over, backup);
            }

            public void Move(string file, string to) => WindowsDisk.Instance.Move(file, to);
            public void Delete(string path) => WindowsDisk.Instance.Delete(path);

            public Task Pause(int milliseconds)
            {
                Pauses.Add(milliseconds);
                return Task.CompletedTask;
            }
        }

        void IModuleLog.Info(string message) { }
        void IModuleLog.Warning(string message) { lock (_logGate) _warnings.Add(message); }
        void IModuleLog.Error(string message, Exception exception) { lock (_logGate) _errors.Add(message); }

        public void Dispose()
        {
            string made = Path.GetDirectoryName(_folder);
            if (Directory.Exists(made)) Directory.Delete(made, true);
        }
    }
}
