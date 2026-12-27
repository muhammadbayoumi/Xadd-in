using System;
using System.Threading;
using System.Threading.Tasks;
using mbi.platform;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.rebarx.ui;
using mbi.window.pages;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// RebarX's entry type (plan #310, part R1). The host's descriptor that names it, with the same id and capability, came
    /// with part R5; guard G6 (Modules.Tests' CatalogueResolutionTests) holds the two halves to each other (design 2.1,
    /// 2.2.5), and Modules.Tests' EntryModuleTests holds what "open" does with the host's shell.
    /// </summary>
    public class ModuleTests
    {
        [Fact]
        public void The_module_says_who_it_is()
        {
            ModuleIdentity identity = new RebarXModule().Identity;

            Assert.Equal("rebarx", identity.Id);
            Assert.Equal("RebarX", identity.DisplayName);
            Assert.Equal(typeof(RebarXModule).Assembly.GetName().Version, identity.Version);
            Assert.Equal(new[] { ModuleContract.Major, ModuleContract.Minor }, new[] { identity.ContractMajor, identity.ContractMinor });
            Assert.Equal(new[] { "rebarx.core" }, identity.CapabilityIds);
        }

        /// <summary>The host constructs the entry type by its name, so it is public, not abstract, with a public constructor that takes nothing (design 2.2.2).</summary>
        [Fact]
        public void The_host_can_construct_it_by_name()
        {
            Type type = Type.GetType("mbi.rebarx.ui.RebarXModule, mbi.rebarx.ui", throwOnError: true);

            Assert.True(type.IsPublic && !type.IsAbstract);
            Assert.IsAssignableFrom<IModule>(Activator.CreateInstance(type));
        }

        /// <summary>The button's command is "open", the one the host's descriptor names; R4 gives the others.</summary>
        [Fact]
        public async Task Open_is_the_buttons_command_and_a_press_before_the_host_is_refused()
        {
            var module = new RebarXModule();

            Assert.Equal("open", RebarXModule.OpenCommand);
            await Assert.ThrowsAsync<InvalidOperationException>(() => module.RunEntryAsync(new EntryContext("open", null, IntPtr.Zero), CancellationToken.None));
            await Assert.ThrowsAsync<ArgumentNullException>(() => module.RunEntryAsync(null, CancellationToken.None));
            Assert.Throws<ArgumentNullException>(() => module.Initialize(null));
        }

        /// <summary>The web window takes RebarX's product from the module, so the add-in names no type of RebarX (#2391).</summary>
        [Fact]
        public void The_module_gives_its_product_once_the_host_has_initialised_it()
        {
            var module = new RebarXModule();
            var paged = Assert.IsAssignableFrom<IPagedProduct>(module);
            Assert.Null(paged.Product);
            Assert.Throws<InvalidOperationException>(() => paged.CreatePages(null, null));

            module.Initialize(new Host());

            Assert.Equal("rebarx", paged.Product.Id);
            Assert.Same(paged.Product, paged.Product);
        }

        private sealed class Host : IModuleHost
        {
            public IModuleLog Log => null;
            public IDialogs Dialogs => null;
            public IUiDispatcher Ui => null;
            public IShell Shell => null;
            public CancellationToken ShutdownToken => CancellationToken.None;
            public Version HostVersion { get; } = new Version(1, 0, 1, 0);

            public bool TryGetService<T>(out T service) where T : class
            {
                service = null;
                return false;
            }
        }
    }
}
