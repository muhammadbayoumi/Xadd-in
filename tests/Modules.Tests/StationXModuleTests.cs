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
    /// StationX's entry type (design 2.2.2; H1 task 8, #303). Its "open" command opens StationX's window through the host's
    /// shell for the press's workbook, the owner's answer of 2026-12-16 on #643 («Open its window (Recommended)»). The
    /// content stays empty until StationX's screens. The tests name the type by string, as the host does, so nothing here
    /// compiles against a type that does not exist yet.
    /// </summary>
    public class StationXModuleTests
    {
        private const string TypeName = "mbi.stationx.ui.StationXModule, mbi.stationx.ui";

        private static IModule NewModule() => (IModule)Activator.CreateInstance(Type.GetType(TypeName, throwOnError: true));

        private static EntryContext Press(WorkbookRef workbook) => new EntryContext("open", workbook, new IntPtr(42));

        [Fact]
        public void The_host_can_construct_it_by_name_and_it_says_who_it_is()
        {
            Type type = Type.GetType(TypeName, throwOnError: true);
            Assert.True(type.IsPublic && !type.IsAbstract && type.IsSealed);

            ModuleIdentity identity = NewModule().Identity;
            Assert.Equal("stationx", identity.Id);
            Assert.Equal("StationX", identity.DisplayName);
            Assert.Equal(type.Assembly.GetName().Version, identity.Version);
            Assert.Equal(new[] { ModuleContract.Major, ModuleContract.Minor }, new[] { identity.ContractMajor, identity.ContractMinor });
            Assert.Equal(new[] { "stationx.core" }, identity.CapabilityIds);
        }

        [Fact]
        public async Task Open_asks_the_shell_for_StationXs_window_on_the_presss_workbook()
        {
            var shell = new RecordingShell();
            IModule module = NewModule();
            module.Initialize(new FakeHost { Shell = shell });
            var book = new WorkbookRef("wb-1", "Book1");

            await module.RunEntryAsync(Press(book), CancellationToken.None);
            await module.RunEntryAsync(Press(book), CancellationToken.None);

            Assert.Equal(2, shell.Opens.Count);
            Assert.All(shell.Opens, open => Assert.Same(book, open.Workbook));
            Assert.All(shell.Opens, open => Assert.Equal("stationx", open.Factory.ContentId));
            Assert.Null(shell.Opens[0].Factory.Glyph);
        }

        [Fact]
        public async Task The_content_is_empty_until_StationXs_screens()
        {
            var shell = new RecordingShell();
            IModule module = NewModule();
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
        public async Task A_refusal_or_a_failure_of_the_shell_reaches_the_runtime()
        {
            // The runtime contains an entry's failure (ring 1); the module neither swallows nor rewords it.
            var refusal = new AnchorRefusedException(AnchorRefusal.ProtectedView);
            IModule module = NewModule();
            module.Initialize(new FakeHost { Shell = new RecordingShell { Throw = refusal } });

            var thrown = await Assert.ThrowsAsync<AnchorRefusedException>(() => module.RunEntryAsync(Press(null), CancellationToken.None));
            Assert.Same(refusal, thrown);
        }

        [Fact]
        public async Task A_press_needs_a_context_a_host_and_a_known_command()
        {
            IModule module = NewModule();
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
