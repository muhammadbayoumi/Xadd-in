using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using mbi.platform.hosting;
using mbi.platform.modules;
using Xunit;

namespace Modules.Tests
{
    /// <summary>
    /// The entry types of StationX and RebarX (design 2.2.2). Each one's "open" command opens its module's window through
    /// the host's shell for the press's workbook: StationX's on the owner's answer of 2026-12-16 on #643 («Open its window
    /// (Recommended)», H1 task 8, #303), RebarX's as part R5 of plan #310 (the owner, 2026-12-19, #310 -7864497125). Both
    /// contents stayed empty until the module's screens; StationX's still does, and RebarX's holds R4's tree (#310), which
    /// RebarX.UI.Tests' WindowContentTests cover. The tests name each type by string, as the host
    /// does, so nothing here compiles against a module's types.
    /// </summary>
    public class EntryModuleTests
    {
        private const string StationX = "mbi.stationx.ui.StationXModule, mbi.stationx.ui";

        private const string RebarX = "mbi.rebarx.ui.RebarXModule, mbi.rebarx.ui";

        /// <summary>Each entry type, with the id and name its identity must give.</summary>
        public static TheoryData<string, string, string> Identities => new TheoryData<string, string, string>
        {
            { StationX, "stationx", "StationX" },
            { RebarX, "rebarx", "RebarX" },
        };

        /// <summary>Each entry type by the name the host constructs it by.</summary>
        public static TheoryData<string> TypeNames => new TheoryData<string> { StationX, RebarX };

        private static IModule NewModule(string typeName) => (IModule)Activator.CreateInstance(Type.GetType(typeName, throwOnError: true));

        private static EntryContext Press(WorkbookRef workbook) => new EntryContext("open", workbook, new IntPtr(42));

        [Theory]
        [MemberData(nameof(Identities))]
        public void The_host_can_construct_it_by_name_and_it_says_who_it_is(string typeName, string id, string name)
        {
            Type type = Type.GetType(typeName, throwOnError: true);
            Assert.True(type.IsPublic && !type.IsAbstract && type.IsSealed);

            ModuleIdentity identity = NewModule(typeName).Identity;
            Assert.Equal(id, identity.Id);
            Assert.Equal(name, identity.DisplayName);
            Assert.Equal(type.Assembly.GetName().Version, identity.Version);
            Assert.Equal(new[] { ModuleContract.Major, ModuleContract.Minor }, new[] { identity.ContractMajor, identity.ContractMinor });
            Assert.Equal(new[] { id + ".core" }, identity.CapabilityIds);
        }

        [Theory]
        [MemberData(nameof(TypeNames))]
        public async Task Open_asks_the_shell_for_the_modules_window_on_the_presss_workbook(string typeName)
        {
            var shell = new RecordingShell();
            IModule module = NewModule(typeName);
            module.Initialize(new FakeHost { Shell = shell });
            var book = new WorkbookRef("wb-1", "Book1");

            await module.RunEntryAsync(Press(book), CancellationToken.None);
            await module.RunEntryAsync(Press(book), CancellationToken.None);

            Assert.Equal(2, shell.Opens.Count);
            Assert.All(shell.Opens, open => Assert.Same(book, open.Workbook));
            Assert.All(shell.Opens, open => Assert.Equal(module.Identity.Id, open.Factory.ContentId));
            Assert.Null(shell.Opens[0].Factory.Glyph);
        }

        [Fact]
        public async Task The_content_is_empty_until_the_modules_screens()
        {
            var shell = new RecordingShell();
            IModule module = NewModule(StationX);
            module.Initialize(new FakeHost { Shell = shell });
            await module.RunEntryAsync(Press(new WorkbookRef("wb-1", "Book1")), CancellationToken.None);

            IShellContentFactory factory = shell.Opens[0].Factory;
            using (IShellContent first = factory.Create(null))
            using (IShellContent second = factory.Create(null))
            {
                Assert.NotSame(first, second);
                Assert.Empty(first.Content.Groups);
                Assert.Empty(first.Content.Tabs);
                Assert.Empty(first.Content.StatusItems);
                Assert.Null(first.CreatePageBody("any"));
                Assert.Null(first.CreateTabBody("any"));
            }
        }

        [Fact]
        public async Task RebarXs_content_is_made_anew_for_each_window_and_a_host_without_a_reader_opens_on_its_first_page()
        {
            // R4 step 1 (#310): with no reader, RebarX finds none of its tables, so the window opens on "No RebarX element".
            var shell = new RecordingShell();
            IModule module = NewModule(RebarX);
            module.Initialize(new FakeHost { Shell = shell });
            await module.RunEntryAsync(Press(new WorkbookRef("wb-1", "Book1")), CancellationToken.None);

            IShellContentFactory factory = shell.Opens[0].Factory;
            using (IShellContent first = factory.Create(null))
            using (IShellContent second = factory.Create(null))
            {
                Assert.NotSame(first, second);
                Assert.Equal("no-element", Assert.Single(Assert.Single(Assert.Single(first.Content.Groups).Elements).Pages).Id);
                Assert.Empty(first.Content.Tabs);
                Assert.Null(first.CreatePageBody("no-element"));
                Assert.Null(first.CreateTabBody("any"));
            }
        }

        [Theory]
        [MemberData(nameof(TypeNames))]
        public async Task A_refusal_or_a_failure_of_the_shell_reaches_the_runtime(string typeName)
        {
            // The runtime contains an entry's failure (ring 1); the module neither swallows nor rewords it.
            var refusal = new AnchorRefusedException(AnchorRefusal.ProtectedView);
            IModule module = NewModule(typeName);
            module.Initialize(new FakeHost { Shell = new RecordingShell { Throw = refusal } });

            var thrown = await Assert.ThrowsAsync<AnchorRefusedException>(() => module.RunEntryAsync(Press(null), CancellationToken.None));
            Assert.Same(refusal, thrown);
        }

        [Theory]
        [MemberData(nameof(TypeNames))]
        public async Task A_press_needs_a_context_a_host_and_a_known_command(string typeName)
        {
            IModule module = NewModule(typeName);
            Assert.Throws<ArgumentNullException>(() => module.Initialize(null));
            await Assert.ThrowsAsync<InvalidOperationException>(() => module.RunEntryAsync(Press(null), CancellationToken.None));

            var shell = new RecordingShell();
            module.Initialize(new FakeHost { Shell = shell });
            await Assert.ThrowsAsync<ArgumentNullException>(() => module.RunEntryAsync(null, CancellationToken.None));
            await Assert.ThrowsAsync<NotSupportedException>(
                () => module.RunEntryAsync(new EntryContext("write", null, IntPtr.Zero), CancellationToken.None));
            Assert.Empty(shell.Opens);

            module.Shutdown();
        }

        /// <summary>An <see cref="IShell"/> that records each open, or throws what it is given.</summary>
        private sealed class RecordingShell : IShell
        {
            public List<(IShellContentFactory Factory, WorkbookRef Workbook)> Opens { get; } = new List<(IShellContentFactory, WorkbookRef)>();

            public Exception Throw { get; set; }

            public void OpenOrActivate(IShellContentFactory factory, WorkbookRef workbook)
            {
                if (Throw != null) throw Throw;
                Opens.Add((factory, workbook));
            }
        }
    }
}
