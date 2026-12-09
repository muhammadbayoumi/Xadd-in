using System;
using System.Globalization;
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

        // Guard G12 (design 2.3.2 and 2.9) is a step in release.yml. It fails a release when a catalogue assembly or the
        // platform is missing from the package, has no digest, or is over its budget (D-M9). The budgets live in the
        // workflow (#127, M1 part (b)), and these tests hold that table to the catalogue, so a module's assemblies or its
        // budget cannot change in one place only (#305, item 1).
        [Fact]
        public void G12_the_release_step_budgets_each_module_s_assemblies_as_the_catalogue_lists_them_and_the_platform()
        {
            G12Row[] rows = G12Rows();

            Assert.All(ModuleCatalog.All, module =>
            {
                G12Row row = Assert.Single(rows, r => r.Name == module.Id);
                Assert.Equal(Sorted(module.Assemblies), Sorted(row.Assemblies));
                Assert.Equal(module.SizeBudgetBytes, row.Bytes);
            });
            G12Row platform = Assert.Single(rows, r => r.Name == ModuleCatalog.PlatformAssembly);
            Assert.Equal(new[] { ModuleCatalog.PlatformAssembly }, platform.Assemblies);
            Assert.Equal(ModuleCatalog.All.Count + 1, rows.Length);
        }

        [Fact]
        public void G12_runs_once_the_package_is_built_and_before_a_dry_run_stops_or_a_release_is_created()
        {
            string workflow = ReleaseWorkflow();

            int package = StepAt(workflow, "Package");
            int g12 = StepAt(workflow, G12Step);

            Assert.True(package < g12, "G12 reads the package's size, so it must run after the Package step.");
            Assert.True(g12 < StepAt(workflow, "Stop here (dry run)"), "A dry run stops before G12, so no dry run would run it.");
            Assert.True(g12 < StepAt(workflow, "Create the release in every delivery repo"), "G12 runs after the release is created.");
        }

        // CI cannot build the add-in, which needs Office's build targets, so a missing reference would first show in a
        // release, where G12 fails it. This finds it on the pull request.
        [Fact]
        public void The_add_in_references_the_project_of_every_catalogue_assembly_and_of_the_platform()
        {
            string addin = Path.Combine(RepoRoot(), "mbiXaddin", "mbiXaddin.csproj");
            string folder = Path.GetDirectoryName(addin);
            string[] referenced = Regex.Matches(File.ReadAllText(addin), "<ProjectReference\\s+Include=\"([^\"]+)\"")
                .Cast<Match>()
                .Select(m => AssemblyNameOf(Path.GetFullPath(Path.Combine(folder, m.Groups[1].Value.Replace('\\', Path.DirectorySeparatorChar)))))
                .ToArray();

            string[] shipped = ModuleCatalog.All.SelectMany(m => m.Assemblies).Concat(new[] { ModuleCatalog.PlatformAssembly }).ToArray();
            Assert.Empty(Sorted(shipped).Except(Sorted(referenced), StringComparer.Ordinal));
        }

        private const string G12Step = "Guard - G12, the module assemblies are packaged within their budgets";

        private sealed class G12Row
        {
            public string Name;
            public string[] Assemblies;
            public long Bytes;
        }

        // One row of the step's $budgets table: @{ Row = '<module id or the platform>'; Assemblies = @('<name>', ...); Bytes = <n> }.
        private static readonly Regex G12RowShape = new Regex(
            "@\\{\\s*Row\\s*=\\s*'(?<name>[^']+)'\\s*;\\s*Assemblies\\s*=\\s*@\\((?<assemblies>[^)]*)\\)\\s*;\\s*Bytes\\s*=\\s*(?<bytes>\\d+)\\s*\\}");

        private static G12Row[] G12Rows()
        {
            string workflow = ReleaseWorkflow();
            int start = StepAt(workflow, G12Step);
            int next = workflow.IndexOf("\n      - name: ", start + 1, StringComparison.Ordinal);
            int open = workflow.IndexOf("\n          $budgets = @(\n", start, StringComparison.Ordinal);
            int close = open < 0 ? -1 : workflow.IndexOf("\n          )\n", open, StringComparison.Ordinal);
            Assert.True(open >= 0 && close >= 0 && (next < 0 || close < next),
                "G12 has no $budgets table, opened by '$budgets = @(' and closed by ')' on lines of their own.");
            string table = workflow.Substring(open, close - open);

            G12Row[] rows = G12RowShape.Matches(table).Cast<Match>().Select(m => new G12Row
            {
                Name = m.Groups["name"].Value,
                Assemblies = m.Groups["assemblies"].Value.Split(',').Select(a => a.Trim().Trim('\'')).Where(a => a.Length > 0).ToArray(),
                Bytes = long.Parse(m.Groups["bytes"].Value, CultureInfo.InvariantCulture),
            }).ToArray();

            // A row in another shape would be one that G12 checks and these tests never read.
            Assert.True(Regex.Matches(table, "@\\{").Count == rows.Length,
                "A row of G12's $budgets table is not written as @{ Row = '<name>'; Assemblies = @('<name>', ...); Bytes = <n> }.");
            return rows;
        }

        private static string ReleaseWorkflow()
            => File.ReadAllText(Path.Combine(RepoRoot(), ".github", "workflows", "release.yml")).Replace("\r\n", "\n");

        // The step whose name is exactly this, so a step named after it, or one that only begins the same way, is not taken.
        private static int StepAt(string workflow, string name)
        {
            int at = workflow.IndexOf("\n      - name: " + name + "\n", StringComparison.Ordinal);
            Assert.True(at >= 0, "release.yml has no step named '" + name + "'.");
            return at;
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
