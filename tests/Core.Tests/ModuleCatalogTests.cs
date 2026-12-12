using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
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

        // Guard G12 (design 2.3.2 and 2.9) checks the package in a release; G12Tests runs its script and holds each row to
        // this catalogue (#305, item 1). CI cannot build the add-in, which needs Office's build targets, so a reference
        // that does not ship an assembly would first show in a release, where G12 fails it. This finds it on the pull
        // request. Each catalogue assembly and the platform needs a project reference that is copy-local, since only a
        // copy-local reference is published (design 2.3.1: "all three as Copy Local ProjectReferences"), and under no
        // condition, so the Release build has it too. The project is read as XML: a reference in a comment is not one.
        [Fact]
        public void The_add_in_references_the_project_of_every_catalogue_assembly_and_of_the_platform_copy_local_and_unconditionally()
        {
            string addin = Path.Combine(RepoRoot(), "mbiXaddin", "mbiXaddin.csproj");
            string[] shipped = ModuleCatalog.All.SelectMany(m => m.Assemblies).Concat(new[] { ModuleCatalog.PlatformAssembly }).ToArray();

            string[] problems = ShippingReferenceProblems(File.ReadAllText(addin), Path.GetDirectoryName(addin), shipped);

            Assert.True(problems.Length == 0, string.Join(" ", problems));
        }

        [Fact]
        public void The_reference_reader_flags_a_reference_in_a_comment_one_not_copy_local_and_one_under_a_condition()
        {
            const string planted =
                "<Project xmlns=\"http://schemas.microsoft.com/developer/msbuild/2003\">\n"
                + "  <ItemGroup>\n"
                + "    <!-- <ProjectReference Include=\"..\\modules\\stationx\\mbi.stationx.ui\\mbi.stationx.ui.csproj\"><Private>True</Private></ProjectReference> -->\n"
                + "    <ProjectReference Include=\"..\\modules\\stationx\\mbi.stationx.core\\mbi.stationx.core.csproj\"><Private>False</Private></ProjectReference>\n"
                + "  </ItemGroup>\n"
                + "  <ItemGroup Condition=\"'$(Configuration)' == 'Debug'\">\n"
                + "    <ProjectReference Include=\"..\\platform\\mbi.platform\\mbi.platform.csproj\"><Private>True</Private></ProjectReference>\n"
                + "  </ItemGroup>\n"
                + "</Project>";

            string[] problems = ShippingReferenceProblems(planted, Path.Combine(RepoRoot(), "mbiXaddin"),
                new[] { "mbi.stationx.ui", "mbi.stationx.core", "mbi.platform" });

            Assert.Equal(new[]
            {
                "mbi.stationx.ui has no project reference.",
                "mbi.stationx.core's project reference is not copy-local (<Private>True</Private>).",
                "mbi.platform's project reference is under a condition.",
            }, problems);
        }

        // What keeps each assembly from shipping through the project's references: no reference, one that is not
        // copy-local, or one under a condition. A reference counts for the assembly its project builds.
        private static string[] ShippingReferenceProblems(string project, string folder, IEnumerable<string> shipped)
        {
            XElement[] references = XDocument.Parse(project).Root.Descendants().Where(e => e.Name.LocalName == "ProjectReference").ToArray();
            var problems = new List<string>();
            foreach (string assembly in shipped)
            {
                XElement[] its = references.Where(r => string.Equals(
                    AssemblyNameOf(Path.GetFullPath(Path.Combine(folder, ((string)r.Attribute("Include") ?? "").Replace('\\', Path.DirectorySeparatorChar)))),
                    assembly, StringComparison.OrdinalIgnoreCase)).ToArray();
                if (its.Length == 0)
                {
                    problems.Add(assembly + " has no project reference.");
                    continue;
                }
                foreach (XElement reference in its)
                {
                    XElement copyLocal = reference.Elements().FirstOrDefault(e => e.Name.LocalName == "Private");
                    if (copyLocal == null || !string.Equals(copyLocal.Value.Trim(), "True", StringComparison.OrdinalIgnoreCase))
                        problems.Add(assembly + "'s project reference is not copy-local (<Private>True</Private>).");
                    if (reference.AncestorsAndSelf().Append(copyLocal).Any(e => e?.Attribute("Condition") != null))
                        problems.Add(assembly + "'s project reference is under a condition.");
                }
            }
            return problems.ToArray();
        }

        private static string[] Sorted(IEnumerable<string> names)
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
