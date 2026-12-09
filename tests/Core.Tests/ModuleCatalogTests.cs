using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Core.Modules;
using Xunit;

namespace Core.Tests
{
    /// <summary>
    /// Guard G18 (design 2.9): the catalogue is consistent, with lowercase unique ids, declared capabilities and
    /// <c>mbi.</c> assembly names. And the pure half of guard G4 (design 2.5.5): each owned control has one owner across
    /// the catalogue. Each rule reads <see cref="ModuleCatalog.All"/>, so a module added later is held to it unchanged.
    /// </summary>
    public class ModuleCatalogTests
    {
        private static readonly Regex LowercaseId = new Regex("^[a-z][a-z0-9]*$");

        [Fact]
        public void StationX_is_described_as_design_2_2_1_says()
        {
            ModuleDescriptor stationX = ModuleCatalog.StationX;

            Assert.Equal("stationx", stationX.Id);
            Assert.Equal("StationX", stationX.DisplayName);
            Assert.Equal("mbi.stationx.ui", stationX.AssemblyName);
            Assert.Equal("mbi.stationx.ui.StationXModule", stationX.EntryTypeName);
            Assert.Equal(new[] { "mbi.stationx.ui", "mbi.stationx.core" }, stationX.Assemblies);
            Assert.Equal(1, stationX.ContractMajor);
            Assert.Equal("grpStationX", stationX.GroupControl);
            EntryCommandDescriptor open = Assert.Single(stationX.Commands);
            Assert.Equal(("open", "btnStationX", "stationx.core"), (open.CommandId, open.ButtonControl, open.CapabilityId));
            CapabilityDescriptor core = Assert.Single(stationX.Capabilities);
            Assert.Equal(("stationx.core", LicenseTier.Free), (core.Id, core.DefaultMinTier));
            Assert.Equal(ModuleReleaseStage.Dark, stationX.Stage);
            Assert.Equal(1500000, stationX.SizeBudgetBytes);
            Assert.Equal(new[] { "grpStationX", "btnStationX" }, stationX.OwnedControls);
            Assert.Same(stationX, Assert.Single(ModuleCatalog.All));
        }

        [Fact]
        public void G18_ids_are_lowercase_and_unique()
        {
            Assert.All(ModuleCatalog.All, module => Assert.Matches(LowercaseId, module.Id));
            Assert.Equal(ModuleCatalog.All.Count, ModuleCatalog.All.Select(m => m.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        }

        [Fact]
        public void G18_every_command_needs_a_capability_its_module_declares_and_each_is_declared_once()
        {
            Assert.All(ModuleCatalog.All, module =>
            {
                Assert.NotEmpty(module.Commands);
                Assert.All(module.Commands, command => Assert.NotNull(module.FindCapability(command.CapabilityId)));
                Assert.Equal(module.Capabilities.Count, module.Capabilities.Select(c => c.Id).Distinct(StringComparer.Ordinal).Count());
                Assert.Equal(module.Commands.Count, module.Commands.Select(c => c.CommandId).Distinct(StringComparer.Ordinal).Count());
            });
        }

        [Fact]
        public void G18_every_assembly_is_an_mbi_assembly_that_belongs_to_one_module_and_is_not_the_platform()
        {
            string[] assemblies = ModuleCatalog.All.SelectMany(m => m.Assemblies).ToArray();

            Assert.All(assemblies, name =>
            {
                Assert.StartsWith("mbi.", name, StringComparison.Ordinal);
                Assert.NotEqual(ModuleCatalog.PlatformAssembly, name, StringComparer.OrdinalIgnoreCase);
            });
            Assert.Equal(assemblies.Length, assemblies.Distinct(StringComparer.OrdinalIgnoreCase).Count());
            Assert.All(ModuleCatalog.All, module => Assert.Equal(module.AssemblyName, module.Assemblies[0]));
        }

        // The projects under modules/<id>/ decide which DLLs a module ships; the catalogue's list is what the start-up audit
        // allows and the release step checks. Held equal here, so a project added to a module cannot be missed by both.
        [Fact]
        public void G18_a_module_s_assemblies_are_the_ones_its_folder_s_projects_build_and_the_platform_is_named_as_its_project()
        {
            string root = RepoRoot();

            Assert.All(ModuleCatalog.All, module =>
            {
                string folder = Path.Combine(root, "modules", module.Id);
                Assert.True(Directory.Exists(folder), "No folder for module '" + module.Id + "' under modules/.");
                string[] built = Directory.GetFiles(folder, "*.csproj", SearchOption.AllDirectories).Select(AssemblyNameOf).ToArray();

                Assert.Equal(Sorted(built), Sorted(module.Assemblies));
            });
            Assert.Equal(ModuleCatalog.PlatformAssembly, AssemblyNameOf(Path.Combine(root, "platform", "mbi.platform", "mbi.platform.csproj")));
        }

        private static string[] Sorted(System.Collections.Generic.IEnumerable<string> names)
            => names.Select(n => n.ToLowerInvariant()).OrderBy(n => n, StringComparer.Ordinal).ToArray();

        private static string AssemblyNameOf(string project)
        {
            Match declared = Regex.Match(File.ReadAllText(project), "<AssemblyName>\\s*([^<\\s]+)\\s*</AssemblyName>");
            return declared.Success ? declared.Groups[1].Value : Path.GetFileNameWithoutExtension(project);
        }

        private static string RepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "mbiXaddin.slnx")))
                dir = dir.Parent;

            Assert.True(dir != null, "Could not locate the repository root from " + AppContext.BaseDirectory);
            return dir.FullName;
        }

        [Fact]
        public void G4_each_owned_control_has_one_owner_across_the_catalogue()
        {
            string[] owned = ModuleCatalog.All.SelectMany(m => m.OwnedControls).ToArray();

            Assert.Equal(owned.Length, owned.Distinct(StringComparer.Ordinal).Count());
        }

        [Fact]
        public void A_module_owns_its_group_and_every_entry_button_and_nothing_else()
        {
            Assert.True(ModuleCatalog.OwnsControl("grpStationX"));
            Assert.True(ModuleCatalog.OwnsControl("btnStationX"));

            Assert.False(ModuleCatalog.OwnsControl("btnSubscription"));
            Assert.False(ModuleCatalog.OwnsControl("GRPSTATIONX"));
            Assert.False(ModuleCatalog.OwnsControl(""));
            Assert.False(ModuleCatalog.OwnsControl(null));
        }

        [Fact]
        public void A_module_is_found_by_its_exact_id_only()
        {
            Assert.Same(ModuleCatalog.StationX, ModuleCatalog.Find("stationx"));
            Assert.Null(ModuleCatalog.Find("StationX"));
            Assert.Null(ModuleCatalog.Find("rebarx"));
            Assert.Null(ModuleCatalog.Find(null));
        }

        [Fact]
        public void A_module_finds_a_capability_by_its_exact_id_and_none_it_does_not_declare()
        {
            // G18 checks each command's capability through this lookup.
            var core = new CapabilityDescriptor("x.core", LicenseTier.Free);
            var paid = new CapabilityDescriptor("x.paid", LicenseTier.Premium);
            var module = new ModuleDescriptor("x", "X", "mbi.x.ui", "mbi.x.ui.XModule", new string[0], 1, "grpX",
                new[] { new EntryCommandDescriptor("open", "btnX", "x.paid") }, new[] { core, paid }, ModuleReleaseStage.Dark, 1);

            Assert.Same(core, module.FindCapability("x.core"));
            Assert.Same(paid, module.FindCapability("x.paid"));
            Assert.Null(module.FindCapability("x.missing"));
            Assert.Null(module.FindCapability("X.PAID"));
            Assert.Null(module.FindCapability(null));
        }

        [Fact]
        public void A_descriptor_refuses_a_missing_field()
        {
            var commands = new[] { new EntryCommandDescriptor("open", "btnX", "x.core") };
            var capabilities = new[] { new CapabilityDescriptor("x.core", LicenseTier.Free) };
            var none = new string[0];

            Assert.Throws<ArgumentNullException>(() => new ModuleDescriptor(null, "X", "mbi.x", "mbi.x.M", none, 1, "grpX", commands, capabilities, ModuleReleaseStage.Dark, 1));
            Assert.Throws<ArgumentNullException>(() => new ModuleDescriptor("x", "X", null, "mbi.x.M", none, 1, "grpX", commands, capabilities, ModuleReleaseStage.Dark, 1));
            Assert.Throws<ArgumentNullException>(() => new ModuleDescriptor("x", "X", "mbi.x", "mbi.x.M", null, 1, "grpX", commands, capabilities, ModuleReleaseStage.Dark, 1));
            Assert.Throws<ArgumentNullException>(() => new ModuleDescriptor("x", "X", "mbi.x", "mbi.x.M", none, 1, null, commands, capabilities, ModuleReleaseStage.Dark, 1));
            Assert.Throws<ArgumentNullException>(() => new ModuleDescriptor("x", "X", "mbi.x", "mbi.x.M", none, 1, "grpX", null, capabilities, ModuleReleaseStage.Dark, 1));
            Assert.Throws<ArgumentNullException>(() => new EntryCommandDescriptor("open", null, "x.core"));
            Assert.Throws<ArgumentNullException>(() => new CapabilityDescriptor(null, LicenseTier.Free));
        }
    }
}
