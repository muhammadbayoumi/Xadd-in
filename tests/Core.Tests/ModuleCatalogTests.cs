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
            Assert.False(stationX.HasPages);
        }

        // Plan #310, part R5: RebarX's group beside StationX's, by the pattern the Module tab study sets (#180), dark until
        // R4 lands (the owner, 2026-12-19, #310 -7864497125).
        [Fact]
        public void RebarX_is_described_as_StationX_is_and_stays_dark()
        {
            ModuleDescriptor rebarX = ModuleCatalog.RebarX;

            Assert.Equal("rebarx", rebarX.Id);
            Assert.Equal("RebarX", rebarX.DisplayName);
            Assert.Equal("mbi.rebarx.ui", rebarX.AssemblyName);
            Assert.Equal("mbi.rebarx.ui.RebarXModule", rebarX.EntryTypeName);
            Assert.Equal(new[] { "mbi.rebarx.ui", "mbi.rebarx.core", "mbi.rebarx.project", "mbi.rebarx.pages" }, rebarX.Assemblies);
            Assert.Equal(1, rebarX.ContractMajor);
            Assert.Equal("grpRebarX", rebarX.GroupControl);
            EntryCommandDescriptor open = Assert.Single(rebarX.Commands);
            Assert.Equal(("open", "btnRebarX", "rebarx.core"), (open.CommandId, open.ButtonControl, open.CapabilityId));
            CapabilityDescriptor core = Assert.Single(rebarX.Capabilities);
            Assert.Equal(("rebarx.core", LicenseTier.Free), (core.Id, core.DefaultMinTier));
            Assert.Equal(ModuleReleaseStage.Dark, rebarX.Stage);
            Assert.Equal(1500000, rebarX.SizeBudgetBytes);
            Assert.Equal(new[] { "grpRebarX", "btnRebarX" }, rebarX.OwnedControls);
            Assert.True(rebarX.HasPages);
        }

        [Fact]
        public void The_catalogue_holds_StationX_then_RebarX()
        {
            Assert.Equal(new[] { ModuleCatalog.StationX, ModuleCatalog.RebarX }, ModuleCatalog.All);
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
                Assert.DoesNotContain(name, ModuleCatalog.PlatformAssemblies.Concat(ModuleCatalog.WebWindowAssemblies), StringComparer.OrdinalIgnoreCase);
            });
            Assert.Empty(ModuleCatalog.WebWindowAssemblies.Intersect(ModuleCatalog.PlatformAssemblies, StringComparer.OrdinalIgnoreCase));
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
            Assert.Equal(ModuleCatalog.WindowCoreAssembly, AssemblyNameOf(Path.Combine(root, "platform", "mbi.window.core", "mbi.window.core.csproj")));
            Assert.Equal(ModuleCatalog.ProjectCoreAssembly, AssemblyNameOf(Path.Combine(root, "platform", "mbi.project.core", "mbi.project.core.csproj")));
            Assert.Equal(ModuleCatalog.ProjectFileAssembly, AssemblyNameOf(Path.Combine(root, "platform", "mbi.project.file", "mbi.project.file.csproj")));
            Assert.Contains(ModuleCatalog.ProjectFileAssembly, ModuleCatalog.PlatformAssemblies);
            Assert.Equal(ModuleCatalog.DrawingCoreAssembly, AssemblyNameOf(Path.Combine(root, "platform", "mbi.drawing.core", "mbi.drawing.core.csproj")));
            Assert.Equal(ModuleCatalog.WindowPagesAssembly, AssemblyNameOf(Path.Combine(root, "platform", "mbi.window.pages", "mbi.window.pages.csproj")));
            Assert.All(ModuleCatalog.WebWindowAssemblies, name => Assert.Equal(name, AssemblyNameOf(Path.Combine(root, "platform", name, name + ".csproj"))));
        }

        // Guard G12 (design 2.3.2 and 2.9) checks the package in a release; G12Tests runs its script and holds each row to
        // this catalogue (#305, item 1). CI cannot build the add-in, which needs Office's build targets, so a reference
        // that does not ship an assembly would first show in a release, where G12 fails it. This finds it on the pull
        // request. Each catalogue assembly, the platform and the web window need one project reference in the plain shape the reader below
        // describes: copy-local, since only a copy-local reference is published (design 2.3.1: "all three as Copy Local
        // ProjectReferences"), and under no condition, so the Release build has it too. The project is read as XML, so a
        // reference in a comment is not one. Only the add-in's own file is read: what a file it imports does to a
        // reference is G12's to find in a release.
        [Fact]
        public void The_add_in_references_the_project_of_every_catalogue_assembly_of_the_platform_and_of_the_web_window_copy_local_and_unconditionally()
        {
            string addin = Path.Combine(RepoRoot(), "mbiXaddin", "mbiXaddin.csproj");
            string[] shipped = ModuleCatalog.All.SelectMany(m => m.Assemblies)
                .Concat(ModuleCatalog.PlatformAssemblies).Concat(ModuleCatalog.WebWindowAssemblies).ToArray();

            string[] problems = ShippingReferenceProblems(File.ReadAllText(addin), Path.GetDirectoryName(addin), shipped);

            Assert.True(problems.Length == 0, string.Join(" ", problems));
        }

        // The rest of what the web window needs in a release (#2674): WebView2's two assemblies, and its loader for each Excel,
        // which is no reference, so it ships as SQLite.Interop.dll does. Each is one item, in an ItemGroup directly under <Project>,
        // with no condition anywhere, or a release would open no window. The packages' folder has the version packages.config lists.
        [Fact]
        public void The_add_in_ships_WebView2_s_two_assemblies_and_both_its_loaders_unconditionally()
        {
            string root = RepoRoot();
            string version = (string)XDocument.Load(Path.Combine(root, "mbiXaddin", "packages.config")).Root.Elements("package")
                .Single(p => (string)p.Attribute("id") == "Microsoft.Web.WebView2").Attribute("version");
            string folder = @"..\packages\Microsoft.Web.WebView2." + version + @"\";
            string Dll(string name) => "Reference(Include=" + name + ") HintPath=" + folder + @"lib\net462\" + name + ".dll, Private=True";
            string Loader(string path) => "Content(Include=" + folder + path + ") Link=" + path + ", CopyToOutputDirectory=PreserveNewest, PublishState=Include";

            XElement project = XDocument.Load(Path.Combine(root, "mbiXaddin", "mbiXaddin.csproj")).Root;
            string[] found = project.Descendants()
                .Where(e => e.Attributes().Any(a => a.Value.Contains("WebView2", StringComparison.OrdinalIgnoreCase)))
                .Select(e => e.Name.LocalName + "(" + string.Join(", ", e.Attributes().Select(a => a.Name.LocalName + "=" + a.Value)) + ") "
                             + string.Join(", ", e.Elements().Select(m => m.Name.LocalName + (m.HasAttributes ? "(" + m.FirstAttribute + ")" : "") + "=" + m.Value.Trim()))
                             + (e.Parent.Name.LocalName == "ItemGroup" && !e.Parent.HasAttributes && e.Parent.Parent == project ? "" : ", not in an unconditional ItemGroup directly under <Project>"))
                .ToArray();

            Assert.Equal(new[]
            {
                Dll("Microsoft.Web.WebView2.Core"), Dll("Microsoft.Web.WebView2.WinForms"),
                Loader(@"runtimes\win-x64\native\WebView2Loader.dll"), Loader(@"runtimes\win-x86\native\WebView2Loader.dll"),
            }, found);
        }

        private const string CoreInclude = @"..\modules\stationx\mbi.stationx.core\mbi.stationx.core.csproj";
        private const string PlainCore = "<ProjectReference Include=\"" + CoreInclude + "\"><Name>mbi.stationx.core</Name><Private>True</Private></ProjectReference>";
        private const string DebugOnly = " Condition=\"'$(Configuration)' == 'Debug'\"";

        // The plain reference passes, with or without the project GUID that Visual Studio writes. Every other shape fails
        // with what keeps it from shipping (#308's two tests reviews).
        public static IEnumerable<object[]> PlantedReferences()
        {
            string Its(string what) => "mbi.stationx.core's project reference " + what;
            string Group(string items) => "<ItemGroup>" + items + "</ItemGroup>";
            string[] none = new string[0];
            string[] conditional = { Its("is under a condition.") };
            string[] placed = { Its("is not in an ItemGroup directly under <Project>.") };
            string[] notCopyLocal = { Its("does not set <Private>True</Private>.") };

            yield return Planted("plain", Group(PlainCore), none);
            yield return Planted("plain, with its project GUID",
                Group(PlainCore.Replace("<Private>", "<Project>{00000000-0000-0000-0000-000000000000}</Project><Private>")), none);
            yield return Planted("in a comment", Group("<!-- " + PlainCore + " -->"), new[] { "mbi.stationx.core has no project reference." });
            yield return Planted("twice", Group(PlainCore + PlainCore), new[] { "mbi.stationx.core has 2 project references; it ships through one." });
            yield return Planted("in an ItemGroup under a condition", "<ItemGroup" + DebugOnly + ">" + PlainCore + "</ItemGroup>", conditional);
            yield return Planted("under a condition of its own", Group(PlainCore.Replace("<ProjectReference ", "<ProjectReference" + DebugOnly + " ")), conditional);
            yield return Planted("with its Private under a condition", Group(PlainCore.Replace("<Private>", "<Private" + DebugOnly + ">")), conditional);
            yield return Planted("in the Otherwise of a Choose",
                "<Choose><When Condition=\"'$(Configuration)' == 'Release'\" /><Otherwise>" + Group(PlainCore) + "</Otherwise></Choose>", placed);
            yield return Planted("in a Target", "<Target Name=\"ModuleReferences\">" + Group(PlainCore) + "</Target>", placed);
            yield return Planted("not copy-local", Group(PlainCore.Replace("<Private>True", "<Private>False")), notCopyLocal);
            yield return Planted("without Private", Group(PlainCore.Replace("<Private>True</Private>", "")), notCopyLocal);
            yield return Planted("with a second Private, False", Group(PlainCore.Replace("</Private>", "</Private><Private>False</Private>")),
                new[] { Its("has metadata other than one each of Name, Project and Private: Private."), notCopyLocal[0] });
            yield return Planted("with ReferenceOutputAssembly false",
                Group(PlainCore.Replace("</Private>", "</Private><ReferenceOutputAssembly>false</ReferenceOutputAssembly>")),
                new[] { Its("has metadata other than one each of Name, Project and Private: ReferenceOutputAssembly.") });
            yield return Planted("with metadata written as an attribute",
                Group(PlainCore.Replace("<ProjectReference ", "<ProjectReference ReferenceOutputAssembly=\"false\" ")),
                new[] { Its("has attributes other than Include: ReferenceOutputAssembly.") });
            yield return Planted("with ProjectReference defaults",
                Group(PlainCore) + "<ItemDefinitionGroup><ProjectReference><ReferenceOutputAssembly>false</ReferenceOutputAssembly></ProjectReference></ItemDefinitionGroup>",
                new[] { "The project sets ProjectReference defaults in an ItemDefinitionGroup, which every reference takes." });
            yield return Planted("updated after it is declared",
                Group(PlainCore) + Group("<ProjectReference Update=\"" + CoreInclude + "\"><Private>False</Private></ProjectReference>"),
                new[] { "The project changes a project reference after declaring it (Update=\"" + CoreInclude + "\")." });
            yield return Planted("removed after it is declared", Group(PlainCore) + Group("<ProjectReference Remove=\"" + CoreInclude + "\" />"),
                new[] { "The project changes a project reference after declaring it (Remove=\"" + CoreInclude + "\")." });
        }

        private static object[] Planted(string shape, string body, string[] problems) => new object[] { shape, body, problems };

        [Theory]
        [MemberData(nameof(PlantedReferences))]
        public void The_reference_reader_passes_only_the_plain_shape(string shape, string body, string[] expected)
        {
            string project = "<Project xmlns=\"http://schemas.microsoft.com/developer/msbuild/2003\">" + body + "</Project>";

            string[] problems = ShippingReferenceProblems(project, Path.Combine(RepoRoot(), "mbiXaddin"), new[] { "mbi.stationx.core" });

            Assert.True(expected.SequenceEqual(problems),
                shape + ": expected [" + string.Join(" | ", expected) + "], found [" + string.Join(" | ", problems) + "].");
        }

        // What keeps each assembly from shipping through the project's references. An assembly ships through one project
        // reference in the plain shape: an item of an ItemGroup directly under <Project>; no condition on that group, the
        // reference or its metadata; no attribute but Include; at most one Name, Project and Private each, written as
        // elements; and <Private>True</Private>. Any other shape is one MSBuild could build without the assembly in the
        // Release output, or one this reader cannot vouch for: MSBuild takes the last of two Privates, and leaves out a
        // reference with ReferenceOutputAssembly false, one inside a Target, and one in a branch of a Choose that the
        // configuration does not take (#308's tests re-review). Nor may the project set ProjectReference defaults, or
        // update or remove a project reference, since either reaches a plain one.
        private static string[] ShippingReferenceProblems(string project, string folder, IEnumerable<string> shipped)
        {
            XElement root = XDocument.Parse(project).Root;
            XElement[] references = root.Descendants().Where(e => e.Name.LocalName == "ProjectReference").ToArray();
            string[] knownMetadata = { "Name", "Project", "Private" };
            var problems = new List<string>();
            foreach (string assembly in shipped)
            {
                XElement[] its = references.Where(r => string.Equals(BuiltBy(r, folder), assembly, StringComparison.OrdinalIgnoreCase)).ToArray();
                if (its.Length != 1)
                {
                    problems.Add(assembly + (its.Length == 0 ? " has no project reference." : " has " + its.Length + " project references; it ships through one."));
                    continue;
                }
                XElement reference = its[0];
                XElement group = reference.Parent;
                XElement[] metadata = reference.Elements().ToArray();
                string[] names = metadata.Select(e => e.Name.LocalName).ToArray();
                string[] attributes = reference.Attributes().Select(a => a.Name.LocalName).Where(n => n != "Include" && n != "Condition").ToArray();
                string[] unknown = names.Where((name, i) => !knownMetadata.Contains(name) || Array.IndexOf(names, name) < i).Distinct().ToArray();
                XElement copyLocal = metadata.LastOrDefault(e => e.Name.LocalName == "Private");

                if (group.Name.LocalName != "ItemGroup" || group.Parent != root)
                    problems.Add(assembly + "'s project reference is not in an ItemGroup directly under <Project>.");
                if (metadata.Append(reference).Append(group).Any(e => e.Attribute("Condition") != null))
                    problems.Add(assembly + "'s project reference is under a condition.");
                if (attributes.Length > 0)
                    problems.Add(assembly + "'s project reference has attributes other than Include: " + string.Join(", ", attributes) + ".");
                if (unknown.Length > 0)
                    problems.Add(assembly + "'s project reference has metadata other than one each of Name, Project and Private: " + string.Join(", ", unknown) + ".");
                if (copyLocal == null || !string.Equals(copyLocal.Value.Trim(), "True", StringComparison.OrdinalIgnoreCase))
                    problems.Add(assembly + "'s project reference does not set <Private>True</Private>.");
            }
            if (references.Any(r => r.Parent.Name.LocalName == "ItemDefinitionGroup"))
                problems.Add("The project sets ProjectReference defaults in an ItemDefinitionGroup, which every reference takes.");
            foreach (XAttribute change in references.Select(r => r.Attribute("Update") ?? r.Attribute("Remove")).Where(a => a != null))
                problems.Add("The project changes a project reference after declaring it (" + change.Name.LocalName + "=\"" + change.Value + "\").");
            return problems.ToArray();
        }

        // The assembly a reference's project builds, or null for an item with no Include or a project that is not there.
        private static string BuiltBy(XElement reference, string folder)
        {
            string include = (string)reference.Attribute("Include");
            if (include == null)
                return null;
            string project = Path.GetFullPath(Path.Combine(folder, include.Replace('\\', Path.DirectorySeparatorChar)));
            return File.Exists(project) ? AssemblyNameOf(project) : null;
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
            Assert.True(ModuleCatalog.OwnsControl("grpRebarX"));
            Assert.True(ModuleCatalog.OwnsControl("btnRebarX"));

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
            Assert.Same(ModuleCatalog.RebarX, ModuleCatalog.Find("rebarx"));
            Assert.Null(ModuleCatalog.Find("RebarX"));
            Assert.Null(ModuleCatalog.Find("pilex"));
            Assert.Null(ModuleCatalog.Find(null));
        }

        [Fact]
        public void A_module_finds_a_capability_by_its_exact_id_and_none_it_does_not_declare()
        {
            // G18 checks each command's capability through this lookup.
            var core = new CapabilityDescriptor("x.core", LicenseTier.Free);
            var paid = new CapabilityDescriptor("x.paid", LicenseTier.Premium);
            var module = new ModuleDescriptor("x", "X", "for x", "mbi.x.ui", "mbi.x.ui.XModule", new string[0], 1, "grpX",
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

            Assert.Throws<ArgumentNullException>(() => new ModuleDescriptor(null, "X", "for x", "mbi.x", "mbi.x.M", none, 1, "grpX", commands, capabilities, ModuleReleaseStage.Dark, 1));
            Assert.Throws<ArgumentNullException>(() => new ModuleDescriptor("x", "X", "for x", null, "mbi.x.M", none, 1, "grpX", commands, capabilities, ModuleReleaseStage.Dark, 1));
            Assert.Throws<ArgumentNullException>(() => new ModuleDescriptor("x", "X", "for x", "mbi.x", "mbi.x.M", null, 1, "grpX", commands, capabilities, ModuleReleaseStage.Dark, 1));
            Assert.Throws<ArgumentNullException>(() => new ModuleDescriptor("x", "X", "for x", "mbi.x", "mbi.x.M", none, 1, null, commands, capabilities, ModuleReleaseStage.Dark, 1));
            Assert.Throws<ArgumentNullException>(() => new ModuleDescriptor("x", "X", "for x", "mbi.x", "mbi.x.M", none, 1, "grpX", null, capabilities, ModuleReleaseStage.Dark, 1));
            Assert.Throws<ArgumentNullException>(() => new EntryCommandDescriptor("open", null, "x.core"));
            Assert.Throws<ArgumentNullException>(() => new CapabilityDescriptor(null, LicenseTier.Free));
        }

        [Fact]
        public void PurposePhrase_Null_Throws()
        {
            var commands = new[] { new EntryCommandDescriptor("open", "btnX", "x.core") };
            var capabilities = new[] { new CapabilityDescriptor("x.core", LicenseTier.Free) };
            var none = new string[0];

            ArgumentNullException thrown = Assert.Throws<ArgumentNullException>(
                () => new ModuleDescriptor("x", "X", null, "mbi.x", "mbi.x.M", none, 1, "grpX", commands, capabilities, ModuleReleaseStage.Dark, 1));

            Assert.Equal("purposePhrase", thrown.ParamName);
        }

        [Fact]
        public void StationX_PurposePhrase_IsTheApprovedPhrase()
        {
            // The words the owner approved on 2026-12-09 for the ready row (row 9) of the Module tab study (#180).
            Assert.Equal("for bridge geometry along a road", ModuleCatalog.StationX.PurposePhrase);
        }

        // The ready sentence is the module's name, a comma, the phrase and the full stop, so the phrase must not bring
        // a capital, a full stop of its own or white space at either end.
        [Fact]
        public void EveryModule_PurposePhrase_FitsTheReadySentence()
        {
            Assert.All(ModuleCatalog.All, module =>
            {
                string phrase = module.PurposePhrase;

                Assert.NotEmpty(phrase);
                Assert.Equal(phrase, phrase.Trim());
                Assert.False(phrase.EndsWith(".", StringComparison.Ordinal));
                Assert.True(char.IsLower(phrase[0]));
            });
        }
    }
}
