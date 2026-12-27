using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
            await Kept(Program(), "a", new RecoveryCopy("DuctX", "Tower A", @"C:\Jobs\برج أ.xlsx", Now, new ProjectFileContent(tables, null, "{now}", true), version, names));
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
        [InlineData("newer")]
        public async Task The_newest_whole_copy_counts(string what)
        {
            RecoveryFolder program = Program();
            await Kept(program, "a", Copy("P1"));
            byte[] whole = System.IO.File.ReadAllBytes(Files().Single());
            string newest = Files().Single().Replace("00000001", "00000002");
            byte[] broken = whole.ToArray();
            if (what == "changed") broken[broken.Length - 9] ^= 1;
            if (what == "newer") broken[8] = 2;
            System.IO.File.WriteAllBytes(newest, what == "half" ? whole.Take(whole.Length / 2).ToArray() : what == "empty" ? new byte[0] : broken);
            System.IO.File.Copy(newest, newest.Replace("a-00000002", "c-00000001"));
            program.Dispose();

            RecoveryFolder next = Program();
            Assert.Equal("a P1", (await next.TakeOverAsync()).Select(c => c.Key + " " + MarkOf(c.Value)).Single());
            Assert.Contains("No copy of it can be read.", Assert.Single(_logged));
            Assert.Contains(Files(), f => Path.GetFileName(f) == "c-00000001.copy");
            await Kept(next, "a", Copy("P4"));
            next.Dispose();
            Assert.Equal("P4", MarkOf((await Program().TakeOverAsync()).Single().Value));
        }

        [Fact]
        public async Task A_file_held_for_a_moment_is_waited_for_and_a_folder_that_cannot_be_made_is_said()
        {
            RecoveryFolder program = Program();
            await Kept(program, "a", Copy());
            Task<string> gone;
            using (new FileStream(Files().Single(), FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                gone = program.ForgetAsync("a");
                await Task.Delay(120);
                Assert.False(gone.IsCompleted);
            }
            Assert.Null(await gone);
            Assert.Empty(Files());

            string inTheWay = Path.Combine(Path.GetDirectoryName(_folder), "file");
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
        void IModuleLog.Warning(string message) => _logged.Add(message);
        void IModuleLog.Error(string message, Exception exception) => _logged.Add(message);

        public void Dispose()
        {
            foreach (RecoveryFolder program in _made) program.Dispose();
            string made = Path.GetDirectoryName(_folder);
            if (Directory.Exists(made)) Directory.Delete(made, true);
        }
    }
}
