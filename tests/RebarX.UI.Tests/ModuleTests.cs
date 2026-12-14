using System;
using System.Threading;
using System.Threading.Tasks;
using mbi.platform.modules;
using mbi.rebarx.ui;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// RebarX's entry type (plan #310, part R1). The host's descriptor that names it, with the same id and capability,
    /// comes with part R5, where guard G6 holds the two halves to each other (design 2.1, 2.2.5).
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

        [Fact]
        public async Task A_press_is_refused_until_RebarX_has_its_button()
        {
            var module = new RebarXModule();

            await Assert.ThrowsAsync<NotSupportedException>(() => module.RunEntryAsync(new EntryContext("open", null, IntPtr.Zero), CancellationToken.None));
            await Assert.ThrowsAsync<ArgumentNullException>(() => module.RunEntryAsync(null, CancellationToken.None));
            Assert.Throws<ArgumentNullException>(() => module.Initialize(null));
        }
    }
}
