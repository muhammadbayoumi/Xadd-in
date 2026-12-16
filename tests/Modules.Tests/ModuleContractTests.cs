using System;
using System.Collections.Generic;
using System.IO;
using mbi.platform.modules;
using Xunit;

namespace Modules.Tests
{
    /// <summary>
    /// The module contract's own types (design 2.2.2, 2.4.3), and guard G10's truth table: the host loads a module only
    /// when it was built for the same major and a minor no newer than the host's (design 2.6.6; MS 5.6).
    /// </summary>
    public class ModuleContractTests
    {
        [Theory]
        [InlineData(ModuleContract.Major, ModuleContract.Minor, true)]
        [InlineData(ModuleContract.Major, ModuleContract.Minor + 1, false)]
        [InlineData(ModuleContract.Major, int.MaxValue, false)]
        [InlineData(ModuleContract.Major - 1, ModuleContract.Minor, false)]
        [InlineData(ModuleContract.Major + 1, ModuleContract.Minor, false)]
        [InlineData(ModuleContract.Major - 1, ModuleContract.Minor + 1, false)]
        [InlineData(ModuleContract.Major + 1, ModuleContract.Minor + 1, false)]
        [InlineData(int.MinValue, ModuleContract.Minor, false)]
        [InlineData(int.MaxValue, ModuleContract.Minor, false)]
        public void A_module_is_compatible_only_with_the_same_major_and_a_minor_no_newer_than_the_hosts(int major, int minor, bool expected)
        {
            Assert.Equal(expected, ModuleContract.IsCompatible(major, minor));
        }

        [Fact]
        public void The_contract_is_version_1_0()
        {
            // The StationX descriptor is written against contract major 1 (design 2.2.1); a bump is a reviewed change.
            Assert.Equal(1, ModuleContract.Major);
            Assert.Equal(0, ModuleContract.Minor);
        }

        [Fact]
        public void The_host_gives_a_module_its_shell_as_the_per_module_facade_and_never_the_host()
        {
            // Design 2.2.3 and 3.5.1 (H1 task 8, #303): a module reaches its window through IModuleHost.Shell, typed as the
            // facade, so no cast reaches the host's CloseAll or Shutdown.
            var shell = typeof(IModuleHost).GetProperty("Shell");
            Assert.NotNull(shell);
            Assert.Equal(typeof(mbi.platform.hosting.IShell), shell.PropertyType);
            Assert.Null(shell.SetMethod);
            Assert.False(typeof(mbi.platform.hosting.IShellHost).IsAssignableFrom(typeof(mbi.platform.hosting.IShell)));
        }

        [Fact]
        public void The_operation_names_a_failure_is_reported_under_are_fixed_and_each_is_its_own()
        {
            // The host tells an entry failure, which the failure table gives a dialog (design 2.4.4), from a shutdown or a
            // listener failure by these names, and telemetry carries them; renaming one is a change to the contract.
            Assert.Equal("load", ModuleOperations.Load);
            Assert.Equal("initialize", ModuleOperations.Initialize);
            Assert.Equal("state-changed", ModuleOperations.StateChanged);
            Assert.Equal("entry:", ModuleOperations.EntryPrefix);
            Assert.Equal("shutdown:", ModuleOperations.ShutdownPrefix);
            Assert.Equal("entry:open", ModuleOperations.ForEntry("open"));
            Assert.Equal("shutdown:excel-closing", ModuleOperations.ForShutdown("excel-closing"));

            var names = new[] { ModuleOperations.Load, ModuleOperations.Initialize, ModuleOperations.StateChanged, ModuleOperations.EntryPrefix, ModuleOperations.ShutdownPrefix };
            Assert.Equal(names.Length, new HashSet<string>(names).Count);
        }

        [Fact]
        public void An_identity_keeps_what_it_was_given_and_its_own_copy_of_the_capability_list()
        {
            var capabilities = new List<string> { "stationx.core" };
            var identity = new ModuleIdentity("stationx", "StationX", new Version(1, 0, 1, 78), 1, 0, capabilities);
            capabilities.Add("stationx.later");

            Assert.Equal("stationx", identity.Id);
            Assert.Equal("StationX", identity.DisplayName);
            Assert.Equal(new Version(1, 0, 1, 78), identity.Version);
            Assert.Equal(1, identity.ContractMajor);
            Assert.Equal(0, identity.ContractMinor);
            Assert.Equal(new[] { "stationx.core" }, identity.CapabilityIds);
            Assert.Throws<NotSupportedException>(() => ((IList<string>)identity.CapabilityIds).Add("stationx.more"));
        }

        [Fact]
        public void An_identity_needs_an_id_a_name_a_version_and_a_capability_list()
        {
            var version = new Version(1, 0);
            var none = new string[0];

            Assert.Equal("id", Assert.Throws<ArgumentNullException>(() => new ModuleIdentity(null, "StationX", version, 1, 0, none)).ParamName);
            Assert.Equal("displayName", Assert.Throws<ArgumentNullException>(() => new ModuleIdentity("stationx", null, version, 1, 0, none)).ParamName);
            Assert.Equal("version", Assert.Throws<ArgumentNullException>(() => new ModuleIdentity("stationx", "StationX", null, 1, 0, none)).ParamName);
            Assert.Equal("capabilityIds", Assert.Throws<ArgumentNullException>(() => new ModuleIdentity("stationx", "StationX", version, 1, 0, null)).ParamName);
        }

        [Fact]
        public void An_entry_context_keeps_its_command_its_workbook_and_the_window_the_press_came_from()
        {
            var workbook = new WorkbookRef("book-1", "Alignment.xlsx");
            var context = new EntryContext("open", workbook, new IntPtr(42));

            Assert.Equal("open", context.CommandId);
            Assert.Same(workbook, context.Workbook);
            Assert.Equal(new IntPtr(42), context.OwnerWindow);
            Assert.Equal("book-1", workbook.Key);
            Assert.Equal("Alignment.xlsx", workbook.DisplayName);
        }

        [Fact]
        public void An_entry_context_needs_a_command_and_may_have_no_workbook()
        {
            Assert.Null(new EntryContext("open", null, IntPtr.Zero).Workbook);
            Assert.Equal("commandId", Assert.Throws<ArgumentNullException>(() => new EntryContext(null, null, IntPtr.Zero)).ParamName);
        }

        [Fact]
        public void A_workbook_reference_needs_a_key_and_a_name()
        {
            Assert.Equal("key", Assert.Throws<ArgumentNullException>(() => new WorkbookRef(null, "Alignment.xlsx")).ParamName);
            Assert.Equal("displayName", Assert.Throws<ArgumentNullException>(() => new WorkbookRef("book-1", null)).ParamName);
        }

        [Fact]
        public void A_load_result_is_a_module_or_a_reason_with_the_exception_that_gave_it()
        {
            var module = new HealthyModule();
            ModuleLoadResult loaded = ModuleLoadResult.Loaded(module);
            Assert.Same(module, loaded.Module);
            Assert.Equal(ModuleFailureReason.None, loaded.Failure);
            Assert.Null(loaded.ExceptionType);
            Assert.Null(loaded.Exception);

            var missing = new FileNotFoundException("not found");
            ModuleLoadResult failed = ModuleLoadResult.Failed(ModuleFailureReason.AssemblyMissing, missing);
            Assert.Null(failed.Module);
            Assert.Equal(ModuleFailureReason.AssemblyMissing, failed.Failure);
            Assert.Equal("System.IO.FileNotFoundException", failed.ExceptionType);
            Assert.Same(missing, failed.Exception);

            ModuleLoadResult refused = ModuleLoadResult.Failed(ModuleFailureReason.NotAModule, null);
            Assert.Null(refused.ExceptionType);
            Assert.Null(refused.Exception);
        }

        [Fact]
        public void A_load_result_cannot_be_an_empty_success_or_a_failure_without_a_reason()
        {
            Assert.Throws<ArgumentNullException>(() => ModuleLoadResult.Loaded(null));
            Assert.Throws<ArgumentException>(() => ModuleLoadResult.Failed(ModuleFailureReason.None, new InvalidOperationException()));
        }
    }
}
