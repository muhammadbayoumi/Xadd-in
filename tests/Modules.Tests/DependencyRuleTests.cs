using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Xunit;

namespace Modules.Tests
{
    /// <summary>
    /// Guard G7: the dependency table of design 2.3.1, read from the built assemblies, the net48 binaries the add-in
    /// ships. Each assembly may reference only the columns its row allows, and anything the table does not name fails,
    /// so a new kind of reference (a package, <c>dynamic</c>'s Microsoft.CSharp) is a change to this table that a
    /// reviewer sees, never a silent one.
    ///
    /// The framework's two columns are lists of names, not prefixes. A package can carry a framework name
    /// (System.Memory, System.Data.SQLite, System.Drawing.Common), and a framework assembly outside the lists (WPF's
    /// System.Xaml, System.Web) stands in no column until the table names it.
    ///
    /// Office reaches an assembly two ways, and both are caught: a reference to an interop assembly, and interop types
    /// embedded in the assembly itself, which leave no reference behind (the add-in embeds its own).
    ///
    /// The table's last row, the add-in, is not here: CI cannot build the add-in, so the source guard G1c holds it.
    /// </summary>
    public class DependencyRuleTests
    {
        /// <summary>A referenced assembly, by the table's columns.</summary>
        public enum Column { BaseLibrary, WinFormsAndDrawing, OfficeOrVsto, Platform, WindowCore, WindowWeb, WindowWebView, ProjectCore, ProjectFile, DrawingCore, WindowPages, Core, ModuleProject, ModulePages, Ui, AddIn, CadLibrary, CadAssembly, WebView2, NotInTheTable }

        /// <summary>
        /// One row per production assembly: the columns it may reference. The rows are design 2.3.1's, apart from the
        /// window core's, which milestone 2 (the mbi-window foundation) holds to the base library; the window core's
        /// column, which the platform and each module's ui may reference (H2, #588: the platform hosts the window's data,
        /// #306 part 6, and a module's ui builds it); the project core's, held to the base library so that a project needs no
        /// window and no dispatcher, and its column, which the platform, the web window's messages and each module's ui may reference (#1956 task 1); the project file's, which reads and writes a project's
        /// .xlsx with the base library and the project core alone, and its column, which no assembly may reference yet (#1956 task 3); the drawing core's, which takes
        /// System.Drawing for its value types alone (Color, SizeF: its net8.0 build has no GDI+) and the project core for a row's name,
        /// and its column, which the platform, the CAD assembly, the web window's messages and each module's ui may reference (#1956 task 11); the window's pages, a product's pages as data, which take
        /// the three cores and no control, and their column, which the platform, the web window's messages and each module's ui may reference (#1956); and RebarX's two,
        /// which take StationX's rows: its core, which its own guard (RebarX.Core.Tests' CoreRuleGuardTests) also holds to
        /// the base library, and its ui (plan #310, part R1). A module's Core and Ui are its own: no module references
        /// another's (<see cref="No_assembly_references_another_modules_assemblies"/>). The CAD assembly's row (#1106 T4a)
        /// takes ACadSharp in its own column, so that no other assembly may reference it. The CAD assembly itself has a column
        /// of its own too, which RebarX's ui alone may reference, to export its sheets as DWG and DXF (#1315): a module reaches
        /// ACadSharp only through it.
        /// The web window's messages (mbi.window.web) may take the base library, the three cores and the window's pages (#2107):
        /// they write a product's pages as messages, and a page's table and drawing are types of those. They take no control,
        /// no drawing of the system's, no module and not the platform. Their column is taken by the web window's host alone (mbi.window.webview). That one has
        /// WebView2's column too, so that no other assembly may reference WebView2.
        /// </summary>
        private static readonly Dictionary<string, Column[]> Rows = new Dictionary<string, Column[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["mbi.ratex.core"] = new[] { Column.BaseLibrary },
            ["mbi.ratex.project"] = new[] { Column.BaseLibrary, Column.ProjectCore, Column.Core },
            ["mbi.ratex.pages"] = new[] { Column.BaseLibrary, Column.ProjectCore, Column.WindowCore, Column.WindowPages, Column.Core, Column.ModuleProject },
            ["mbi.rebarx.core"] = new[] { Column.BaseLibrary },
            // RebarX with no window (#1956 task 11): its tables, checks, schedule and sheets as shapes. RebarX's pages and ui alone may reference it.
            ["mbi.rebarx.project"] = new[] { Column.BaseLibrary, Column.ProjectCore, Column.DrawingCore, Column.Core },
            // RebarX's pages as data (#1956 task 11): no control and no platform. RebarX's ui alone may reference it.
            ["mbi.rebarx.pages"] = new[] { Column.BaseLibrary, Column.WindowCore, Column.ProjectCore, Column.DrawingCore, Column.WindowPages, Column.Core, Column.ModuleProject },
            ["mbi.rebarx.ui"] = new[] { Column.BaseLibrary, Column.WinFormsAndDrawing, Column.Platform, Column.WindowCore, Column.ProjectCore, Column.DrawingCore, Column.WindowPages, Column.Core, Column.ModuleProject, Column.ModulePages, Column.CadAssembly },
            ["mbi.stationx.core"] = new[] { Column.BaseLibrary },
            ["mbi.platform"] = new[] { Column.BaseLibrary, Column.WinFormsAndDrawing, Column.WindowCore, Column.ProjectCore, Column.DrawingCore, Column.WindowPages },
            ["mbi.stationx.ui"] = new[] { Column.BaseLibrary, Column.WinFormsAndDrawing, Column.Platform, Column.WindowCore, Column.ProjectCore, Column.DrawingCore, Column.WindowPages, Column.Core },
            ["mbi.window.core"] = new[] { Column.BaseLibrary },
            ["mbi.window.web"] = new[] { Column.BaseLibrary, Column.WindowCore, Column.ProjectCore, Column.DrawingCore, Column.WindowPages },
            ["mbi.window.webview"] = new[] { Column.BaseLibrary, Column.WinFormsAndDrawing, Column.Platform, Column.WindowCore, Column.ProjectCore, Column.WindowWeb, Column.WebView2 },
            ["mbi.project.core"] = new[] { Column.BaseLibrary },
            ["mbi.project.file"] = new[] { Column.BaseLibrary, Column.ProjectCore },
            ["mbi.drawing.core"] = new[] { Column.BaseLibrary, Column.WinFormsAndDrawing, Column.ProjectCore },
            ["mbi.window.pages"] = new[] { Column.BaseLibrary, Column.WindowCore, Column.ProjectCore, Column.DrawingCore },
            ["mbi.cad"] = new[] { Column.BaseLibrary, Column.WinFormsAndDrawing, Column.DrawingCore, Column.CadLibrary },
        };

        public static IEnumerable<object[]> Assemblies() => Rows.Keys.Select(name => new object[] { name });

        [Theory]
        [MemberData(nameof(Assemblies))]
        public void Each_assembly_references_only_what_its_row_allows(string assemblyName)
        {
            Assembly assembly = Assembly.Load(new AssemblyName(assemblyName));

            // The rule is about the binaries the add-in loads, so these must be the .NET Framework 4.8 builds.
            string notTheBuild = FrameworkProblem(assembly);
            Assert.True(notTheBuild == null, assemblyName + " is not the " + NetFramework48 + " build: " + notTheBuild + ".");

            AssemblyName[] references = assembly.GetReferencedAssemblies();
            Assert.NotEmpty(references);

            var broken = references
                .Select(reference => new { Reference = reference, Column = Classify(reference.Name) })
                .Where(found => !Rows[assemblyName].Contains(found.Column))
                .Select(found => found.Reference.Name + " " + found.Reference.Version + " (" + found.Column + ")")
                .Concat(EmbeddedInteropTypes(assembly).Select(type => "embedded interop type " + type.FullName + " (" + Column.OfficeOrVsto + ")"))
                .ToList();

            Assert.True(broken.Count == 0,
                assemblyName + " may reference " + string.Join(", ", Rows[assemblyName]) + " only (design 2.3.1), "
                + "but it references " + string.Join("; ", broken) + ".");
        }

        /// <summary>
        /// A module references no other module's assemblies: RebarX is a module apart from StationX, like it, sharing no
        /// code with it (the owner, #231). The table's Core and Ui columns name any module's, so this holds each to its own:
        /// an assembly built under modules/x/ may reference only the assemblies built there, and one built elsewhere none.
        /// </summary>
        [Theory]
        [MemberData(nameof(Assemblies))]
        public void No_assembly_references_another_modules_assemblies(string assemblyName)
        {
            IEnumerable<string> references = Assembly.Load(new AssemblyName(assemblyName)).GetReferencedAssemblies().Select(r => r.Name);
            List<string> foreign = ForeignReferences(assemblyName, references, ModuleAssemblies());

            Assert.True(foreign.Count == 0, assemblyName + " references another module's " + string.Join("; ", foreign) + ".");
        }

        [Theory]
        [InlineData("mbi.rebarx.ui", "mscorlib;mbi.platform;mbi.rebarx.core", "")]
        [InlineData("mbi.rebarx.ui", "mbi.rebarx.core;mbi.stationx.core", "mbi.stationx.core (module stationx)")]
        [InlineData("mbi.stationx.ui", "mbi.rebarx.project", "mbi.rebarx.project (module rebarx)")]
        [InlineData("mbi.stationx.ui", "MBI.REBARX.CORE", "MBI.REBARX.CORE (module rebarx)")]
        [InlineData("mbi.platform", "mbi.rebarx.core;mbi.stationx.ui", "mbi.rebarx.core (module rebarx); mbi.stationx.ui (module stationx)")]
        public void A_reference_to_another_modules_assembly_is_found(string assemblyName, string references, string expected)
        {
            var moduleOf = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["mbi.rebarx.core"] = "rebarx", ["mbi.rebarx.project"] = "rebarx", ["mbi.rebarx.pages"] = "rebarx", ["mbi.rebarx.ui"] = "rebarx", ["mbi.stationx.core"] = "stationx", ["mbi.stationx.ui"] = "stationx",
            };

            Assert.Equal(expected, string.Join("; ", ForeignReferences(assemblyName, references.Split(';'), moduleOf)));
        }

        [Fact]
        public void The_modules_are_read_from_their_folders()
        {
            Dictionary<string, string> moduleOf = ModuleAssemblies();

            Assert.Equal("rebarx", moduleOf["mbi.rebarx.core"]);
            Assert.Equal("rebarx", moduleOf["mbi.rebarx.project"]);
            Assert.Equal("rebarx", moduleOf["mbi.rebarx.pages"]);
            Assert.Equal("rebarx", moduleOf["mbi.rebarx.ui"]);
            Assert.Equal("ratex", moduleOf["mbi.ratex.core"]);
            Assert.Equal("ratex", moduleOf["mbi.ratex.project"]);
            Assert.Equal("ratex", moduleOf["mbi.ratex.pages"]);
            Assert.Equal("stationx", moduleOf["mbi.stationx.core"]);
            Assert.Equal("stationx", moduleOf["mbi.stationx.ui"]);
            Assert.False(moduleOf.ContainsKey("mbi.platform"));
            Assert.False(moduleOf.ContainsKey("mbi.window.core"));
            Assert.False(moduleOf.ContainsKey("mbi.window.web"));
            Assert.False(moduleOf.ContainsKey("mbi.window.webview"));
            Assert.False(moduleOf.ContainsKey("mbi.project.core"));
            Assert.False(moduleOf.ContainsKey("mbi.project.file"));
            Assert.False(moduleOf.ContainsKey("mbi.drawing.core"));
            Assert.False(moduleOf.ContainsKey("mbi.window.pages"));
        }

        [Fact]
        public void Every_production_project_has_a_row()
        {
            var built = Repo.ProductionProjects().Select(Repo.AssemblyNameOf).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();

            Assert.Equal(Rows.Keys.OrderBy(n => n, StringComparer.OrdinalIgnoreCase), built, StringComparer.OrdinalIgnoreCase);
        }

        [Theory]
        [InlineData("mscorlib", Column.BaseLibrary)]
        [InlineData("netstandard", Column.BaseLibrary)]
        [InlineData("System", Column.BaseLibrary)]
        [InlineData("System.Core", Column.BaseLibrary)]
        [InlineData("System.Xml.Linq", Column.BaseLibrary)]
        [InlineData("System.Data", Column.BaseLibrary)]
        [InlineData("System.Xml", Column.BaseLibrary)]
        [InlineData("System.Runtime.Serialization", Column.BaseLibrary)]
        [InlineData("System.Numerics", Column.BaseLibrary)]
        [InlineData("System.IO.Compression", Column.BaseLibrary)]
        [InlineData("System.IO.Compression.FileSystem", Column.BaseLibrary)]
        [InlineData("System.Net.Http", Column.BaseLibrary)]
        [InlineData("System.Windows.Forms", Column.WinFormsAndDrawing)]
        [InlineData("System.Windows.Forms.DataVisualization", Column.WinFormsAndDrawing)]
        [InlineData("System.Drawing", Column.WinFormsAndDrawing)]
        [InlineData("System.Drawing.Design", Column.WinFormsAndDrawing)]
        [InlineData("System.Design", Column.WinFormsAndDrawing)]
        [InlineData("Accessibility", Column.WinFormsAndDrawing)]
        [InlineData("Microsoft.Office.Interop.Excel", Column.OfficeOrVsto)]
        [InlineData("office", Column.OfficeOrVsto)]
        [InlineData("Office", Column.OfficeOrVsto)]
        [InlineData("Microsoft.Office.Tools.Excel", Column.OfficeOrVsto)]
        [InlineData("Microsoft.Vbe.Interop", Column.OfficeOrVsto)]
        [InlineData("Microsoft.VisualStudio.Tools.Applications.Runtime", Column.OfficeOrVsto)]
        [InlineData("stdole", Column.OfficeOrVsto)]
        [InlineData("Extensibility", Column.OfficeOrVsto)]
        [InlineData("mbi.platform", Column.Platform)]
        [InlineData("mbi.window.core", Column.WindowCore)]
        [InlineData("MBI.Window.Core", Column.WindowCore)]
        [InlineData("mbi.window.core.extra", Column.NotInTheTable)]
        [InlineData("mbi.window.web", Column.WindowWeb)]
        [InlineData("mbi.window.web.extra", Column.NotInTheTable)]
        [InlineData("mbi.window.webview", Column.WindowWebView)]
        [InlineData("mbi.window.webview.extra", Column.NotInTheTable)]
        [InlineData("mbi.project.core", Column.ProjectCore)]
        [InlineData("mbi.project.core.extra", Column.NotInTheTable)]
        [InlineData("mbi.project.file", Column.ProjectFile)]
        [InlineData("mbi.project.file.extra", Column.NotInTheTable)]
        [InlineData("mbi.drawing.core", Column.DrawingCore)]
        [InlineData("mbi.drawing.core.extra", Column.NotInTheTable)]
        [InlineData("mbi.window.pages", Column.WindowPages)]
        [InlineData("mbi.window.pages.extra", Column.NotInTheTable)]
        [InlineData("mbi.stationx.core", Column.Core)]
        [InlineData("mbi.stationx.ui", Column.Ui)]
        [InlineData("mbi.rebarx.core", Column.Core)]
        [InlineData("mbi.rebarx.project", Column.ModuleProject)]
        [InlineData("mbi.rebarx.project.extra", Column.NotInTheTable)]
        [InlineData("mbi.rebarx.pages", Column.ModulePages)]
        [InlineData("mbi.rebarx.pages.extra", Column.NotInTheTable)]
        [InlineData("mbi.rebarx.ui", Column.Ui)]
        [InlineData("ACadSharp", Column.CadLibrary)]
        [InlineData("ACadSharp.Extra", Column.NotInTheTable)]
        [InlineData("mbi.cad", Column.CadAssembly)]
        [InlineData("mbi.cad.extra", Column.NotInTheTable)]
        [InlineData("Microsoft.Web.WebView2.Core", Column.WebView2)]
        [InlineData("Microsoft.Web.WebView2.WinForms", Column.WebView2)]
        [InlineData("Microsoft.Web.WebView2.Wpf", Column.NotInTheTable)]
        [InlineData("mbiXaddin", Column.AddIn)]
        [InlineData("MBIXADDIN", Column.AddIn)]
        [InlineData("mbi.platform.extra", Column.NotInTheTable)]
        [InlineData("Microsoft.CSharp", Column.NotInTheTable)]
        [InlineData("Newtonsoft.Json", Column.NotInTheTable)]
        [InlineData("PresentationFramework", Column.NotInTheTable)]
        [InlineData("System.Windows.Presentation", Column.NotInTheTable)]
        // Packages under framework names: the host's own System.Memory, a package the test platform also ships,
        // a library with native code, and a package with WinForms' prefix.
        [InlineData("System.Memory", Column.NotInTheTable)]
        [InlineData("System.Collections.Immutable", Column.NotInTheTable)]
        [InlineData("System.Data.SQLite", Column.NotInTheTable)]
        [InlineData("System.Drawing.Common", Column.NotInTheTable)]
        [InlineData("System.Windows.Forms.Extensions", Column.NotInTheTable)]
        // Framework assemblies outside the lists: WPF's, those built on WPF, and the rest of the framework.
        [InlineData("System.Xaml", Column.NotInTheTable)]
        [InlineData("System.Printing", Column.NotInTheTable)]
        [InlineData("System.Activities.Presentation", Column.NotInTheTable)]
        [InlineData("System.Activities.Core.Presentation", Column.NotInTheTable)]
        [InlineData("System.Web", Column.NotInTheTable)]
        public void The_columns_are_read_from_the_assembly_name(string name, Column expected)
        {
            Assert.Equal(expected, Classify(name));
        }

        [Fact]
        public void A_type_marked_as_embedded_interop_is_seen_and_an_ordinary_one_is_not()
        {
            var found = EmbeddedInteropTypes(typeof(DependencyRuleTests).Assembly).ToList();

            Assert.Equal(new[] { typeof(IPlantedEmbeddedInterop) }, found);
        }

        [Theory]
        [InlineData(".NETFramework,Version=v4.8", "mscorlib 4.0.0.0;System.Core 4.0.0.0", null)]
        [InlineData(null, "mscorlib 4.0.0.0", null)]
        [InlineData(null, "mscorlib 4.0.0.0;System.Windows.Forms 4.0.0.0", null)]
        [InlineData(".NETFramework,Version=v4.7.2", "mscorlib 4.0.0.0", "it is built for .NETFramework,Version=v4.7.2")]
        [InlineData(".NETStandard,Version=v2.0", "netstandard 2.0.0.0", "it is built for .NETStandard,Version=v2.0")]
        [InlineData(null, "System.Runtime 4.0.0.0;System.Collections 4.0.0.0", "it names no framework and references no mscorlib 4.0.0.0")]
        [InlineData(null, "netstandard 2.0.0.0", "it names no framework and references no mscorlib 4.0.0.0")]
        [InlineData(null, "mscorlib 2.0.0.0", "it names no framework and references no mscorlib 4.0.0.0")]
        [InlineData(null, "", "it names no framework and references no mscorlib 4.0.0.0")]
        public void The_framework_is_read_from_its_attribute_or_else_from_mscorlib(string frameworkName, string references, string expected)
        {
            AssemblyName[] names = references.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(reference => reference.Split(' '))
                .Select(parts => new AssemblyName(parts[0]) { Version = new Version(parts[1]) })
                .ToArray();

            Assert.Equal(expected, FrameworkProblem(frameworkName, names));
        }

        [Fact]
        public void A_built_assembly_is_read_through_its_attribute()
        {
            // xunit.assert ships beside these tests as its .NET Standard 1.1 build, which references System.Runtime.
            Assert.Equal("it is built for .NETStandard,Version=v1.1", FrameworkProblem(typeof(Assert).Assembly));
            Assert.Null(FrameworkProblem(typeof(DependencyRuleTests).Assembly));
        }

        /// <summary>The framework the add-in's binaries are built for.</summary>
        public const string NetFramework48 = ".NETFramework,Version=v4.8";

        /// <summary>Why a built assembly is not the .NET Framework 4.8 build, or null when it is.</summary>
        public static string FrameworkProblem(Assembly assembly)
            => FrameworkProblem(assembly.GetCustomAttribute<TargetFrameworkAttribute>()?.FrameworkName, assembly.GetReferencedAssemblies());

        /// <summary>
        /// Why an assembly with this TargetFramework attribute (null when it has none) and these references is not the
        /// .NET Framework 4.8 build, or null when it is.
        ///
        /// An assembly with no code of its own has no attribute: MSBuild writes it only when the project has source
        /// files (GenerateTargetFrameworkMonikerAttribute runs only while @(Compile) is not empty, and the SDK adds its
        /// generated AssemblyInfo file later). Such an assembly still references mscorlib 4.0.0.0, as every .NET
        /// Framework 4 build does, where a .NET Standard or .NET build references netstandard or System.Runtime. That
        /// cannot tell 4.8 from another 4.x; the attribute does, as soon as the project has code. The image's runtime
        /// version would add nothing: .NET Standard and .NET builds carry v4.0.30319 too.
        /// </summary>
        public static string FrameworkProblem(string frameworkName, IEnumerable<AssemblyName> references)
        {
            if (frameworkName != null)
                return frameworkName == NetFramework48 ? null : "it is built for " + frameworkName;

            bool mscorlib4 = references.Any(reference => Is(reference.Name, "mscorlib") && reference.Version == new Version(4, 0, 0, 0));
            return mscorlib4 ? null : "it names no framework and references no mscorlib 4.0.0.0";
        }

        /// <summary>
        /// The base library's column, by name: mscorlib and netstandard; the framework references the SDK gives every net48
        /// project unasked, except System.Drawing, which stands in WinForms and Drawing's column; and the framework's
        /// System.IO.Compression and System.Net.Http. Whether the core's row refuses System.Net.Http is #229's question.
        /// </summary>
        private static readonly string[] BaseLibraryNames =
        {
            "mscorlib", "netstandard", "System", "System.Core", "System.Data", "System.Xml", "System.Xml.Linq",
            "System.Runtime.Serialization", "System.Numerics", "System.IO.Compression", "System.IO.Compression.FileSystem",
            "System.Net.Http",
        };

        /// <summary>
        /// WinForms and Drawing's column, by name: the three design 2.3.1 names for mbi.platform, and the framework's
        /// WinForms charts (System.Windows.Forms.DataVisualization) and designer assemblies (System.Design,
        /// System.Drawing.Design).
        /// </summary>
        private static readonly string[] WinFormsAndDrawingNames =
        {
            "System.Windows.Forms", "System.Windows.Forms.DataVisualization", "System.Drawing", "System.Drawing.Design",
            "System.Design", "Accessibility",
        };

        /// <summary>The column of a referenced assembly, by its simple name (compared as the runtime does, ignoring case).</summary>
        public static Column Classify(string name)
        {
            if (Is(name, "mbi.platform")) return Column.Platform;
            if (Is(name, "mbi.window.core")) return Column.WindowCore;
            if (Is(name, "mbi.window.web")) return Column.WindowWeb;
            if (Is(name, "mbi.window.webview")) return Column.WindowWebView;
            if (Is(name, "mbi.project.core")) return Column.ProjectCore;
            if (Is(name, "mbi.project.file")) return Column.ProjectFile;
            if (Is(name, "mbi.drawing.core")) return Column.DrawingCore;
            if (Is(name, "mbi.window.pages")) return Column.WindowPages;
            if (Is(name, "mbi.stationx.core") || Is(name, "mbi.rebarx.core") || Is(name, "mbi.ratex.core")) return Column.Core;
            if (Is(name, "mbi.rebarx.project") || Is(name, "mbi.ratex.project")) return Column.ModuleProject;
            if (Is(name, "mbi.rebarx.pages") || Is(name, "mbi.ratex.pages")) return Column.ModulePages;
            if (Is(name, "mbi.stationx.ui") || Is(name, "mbi.rebarx.ui")) return Column.Ui;
            if (Is(name, "mbiXaddin")) return Column.AddIn;
            if (Is(name, "ACadSharp")) return Column.CadLibrary;
            if (Is(name, "mbi.cad")) return Column.CadAssembly;
            if (Is(name, "Microsoft.Web.WebView2.Core") || Is(name, "Microsoft.Web.WebView2.WinForms")) return Column.WebView2;

            if (Is(name, "office") || Is(name, "stdole") || Is(name, "Extensibility")
                || StartsWith(name, "Microsoft.Office.") || StartsWith(name, "Microsoft.Vbe.")
                || StartsWith(name, "Microsoft.VisualStudio.Tools."))
                return Column.OfficeOrVsto;

            if (WinFormsAndDrawingNames.Any(listed => Is(name, listed))) return Column.WinFormsAndDrawing;
            if (BaseLibraryNames.Any(listed => Is(name, listed))) return Column.BaseLibrary;

            return Column.NotInTheTable;
        }

        /// <summary>
        /// The references of an assembly that belong to a module other than its own, each with that module; an assembly
        /// that is no module's (the platform's) has none of its own.
        /// </summary>
        public static List<string> ForeignReferences(string assemblyName, IEnumerable<string> references, IReadOnlyDictionary<string, string> moduleOf)
        {
            moduleOf.TryGetValue(assemblyName, out string own);
            return references
                .Where(name => moduleOf.TryGetValue(name, out string module) && !string.Equals(module, own, StringComparison.OrdinalIgnoreCase))
                .Select(name => name + " (module " + moduleOf[name] + ")")
                .ToList();
        }

        /// <summary>The assemblies built under modules/, each with its module: the folder under modules/ its project sits in.</summary>
        private static Dictionary<string, string> ModuleAssemblies()
        {
            string modules = Path.Combine(Repo.Root(), "modules") + Path.DirectorySeparatorChar;
            return Repo.ProductionProjects()
                .Where(path => path.StartsWith(modules, StringComparison.OrdinalIgnoreCase))
                .ToDictionary(Repo.AssemblyNameOf, path => path.Substring(modules.Length).Split(Path.DirectorySeparatorChar)[0],
                              StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>Interop types the compiler copied into the assembly ("embed interop types"), which no reference shows.</summary>
        public static IEnumerable<Type> EmbeddedInteropTypes(Assembly assembly)
            => assembly.GetTypes().Where(type => type.IsDefined(typeof(TypeIdentifierAttribute), false));

        private static bool Is(string name, string expected) => string.Equals(name, expected, StringComparison.OrdinalIgnoreCase);

        private static bool StartsWith(string name, string prefix) => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// The shape the compiler gives an interop type it embeds ([ComImport], [Guid], [TypeIdentifier], top level),
    /// planted for the detector's own test.
    /// </summary>
    [ComImport]
    [Guid("6C1C6D3A-4E1B-4F7A-9C55-0D5C2E8B7A11")]
    [TypeIdentifier("3F0B8E52-7D4C-4A61-B8E9-2C7D5A9E1F04", "Planted.Interface")]
    [InterfaceType(ComInterfaceType.InterfaceIsIDispatch)]
    public interface IPlantedEmbeddedInterop
    {
    }
}
