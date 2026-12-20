using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using ACadSharp;
using Xunit;

namespace Modules.Tests
{
    /// <summary>
    /// The add-in's side of ACadSharp (#1106, T4a). CI cannot build the add-in, so its project file, its packages.config
    /// and its app.config are read as XML, as Core.Tests' ModuleCatalogTests reads its project references. Every version
    /// they are held to is read from the ACadSharp assembly these tests load, never typed: the reference the add-in
    /// restores must be the assembly that was built, and the redirect must lead to the System.Memory it was built against.
    /// </summary>
    public class AddInBindingTests
    {
        /// <summary>The namespace of the binding elements a configuration file's runtime section holds.</summary>
        private const string AssemblyBindingNamespace = "urn:schemas-microsoft-com:asm.v1";

        private static string RepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "mbiXaddin.slnx")))
                dir = dir.Parent;
            Assert.True(dir != null, "Could not find the repository root from " + AppContext.BaseDirectory);
            return dir.FullName;
        }

        private static string ReadRepoFile(params string[] parts)
        {
            string path = Path.Combine(RepoRoot(), Path.Combine(parts));
            Assert.True(File.Exists(path), "Expected a file at " + path);
            return File.ReadAllText(path);
        }

        /// <summary>The repository file as XML, read as XML so that a line commented out does not count.</summary>
        private static XElement ReadRepoXml(params string[] parts) => XDocument.Parse(ReadRepoFile(parts)).Root;

        private static XName Binding(string name) => XName.Get(name, AssemblyBindingNamespace);

        [Fact]
        public void The_add_in_redirects_System_Memory_to_the_one_ACadSharp_was_built_against()
        {
            Version builtAgainst = typeof(ACadSharp.CadDocument).Assembly.GetReferencedAssemblies()
                .Single(reference => string.Equals(reference.Name, "System.Memory", StringComparison.Ordinal)).Version;

            XElement bindingRedirect = ReadRepoXml("mbiXaddin", "app.config").Descendants(Binding("dependentAssembly"))
                .Single(dependent => dependent.Elements(Binding("assemblyIdentity"))
                                             .Any(identity => string.Equals((string)identity.Attribute("name"), "System.Memory", StringComparison.Ordinal)))
                .Elements(Binding("bindingRedirect")).Single();

            Assert.Equal(builtAgainst, Version.Parse((string)bindingRedirect.Attribute("newVersion")));
            Assert.Equal("0.0.0.0-" + builtAgainst, (string)bindingRedirect.Attribute("oldVersion"));
        }

        [Fact]
        public void The_add_in_references_the_ACadSharp_it_restores()
        {
            Version assembly = typeof(ACadSharp.CadDocument).Assembly.GetName().Version;

            string package = ReadRepoXml("mbiXaddin", "packages.config").Descendants()
                .Single(element => element.Name.LocalName == "package" && (string)element.Attribute("id") == "ACadSharp")
                .Attribute("version")?.Value;

            Assert.NotNull(package);
            Assert.Equal(assembly, Version.Parse(package + ".0"));

            XElement reference = ReadRepoXml("mbiXaddin", "mbiXaddin.csproj").Descendants()
                .Single(element => element.Name.LocalName == "Reference"
                                   && ((string)element.Attribute("Include") ?? "").StartsWith("ACadSharp,", StringComparison.Ordinal));

            string include = (string)reference.Attribute("Include");
            string hintPath = reference.Elements().Single(element => element.Name.LocalName == "HintPath").Value;

            Assert.Contains("Version=" + assembly, include);
            Assert.Contains("ACadSharp." + package, hintPath);
            Assert.EndsWith(@"\lib\net48\ACadSharp.dll", hintPath);
        }

        [Fact]
        public void Each_redirect_leads_to_the_assembly_the_add_in_ships()
        {
            XElement project = ReadRepoXml("mbiXaddin", "mbiXaddin.csproj");
            XElement packages = ReadRepoXml("mbiXaddin", "packages.config");
            XElement[] dependents = ReadRepoXml("mbiXaddin", "app.config").Descendants(Binding("dependentAssembly")).ToArray();
            Assert.NotEmpty(dependents);

            foreach (XElement dependent in dependents)
            {
                string name = (string)dependent.Element(Binding("assemblyIdentity")).Attribute("name");
                string newVersion = (string)dependent.Element(Binding("bindingRedirect")).Attribute("newVersion");

                // The add-in's Reference of that name, at the redirect's version, from its packages.config package's folder.
                XElement reference = project.Descendants().Single(element => element.Name.LocalName == "Reference"
                    && ((string)element.Attribute("Include") ?? "").StartsWith(name + ",", StringComparison.Ordinal));
                Assert.Contains("Version=" + newVersion + ",", (string)reference.Attribute("Include"));

                string package = (string)packages.Descendants()
                    .Single(element => element.Name.LocalName == "package" && (string)element.Attribute("id") == name)
                    .Attribute("version");
                string hintPath = reference.Elements().Single(element => element.Name.LocalName == "HintPath").Value;
                Assert.StartsWith(@"..\packages\" + name + "." + package + @"\", hintPath);
            }
        }

        [Fact]
        public void The_add_in_ships_its_app_config()
        {
            bool shipped = ReadRepoXml("mbiXaddin", "mbiXaddin.csproj").Descendants()
                .Any(element => element.Name.LocalName == "None" && (string)element.Attribute("Include") == "app.config");

            Assert.True(shipped, "mbiXaddin.csproj has no None item for app.config, so its binding redirects are not shipped.");
        }

        [Fact]
        public void The_add_in_references_the_CAD_assembly_copy_local()
        {
            XElement[] references = ReadRepoXml("mbiXaddin", "mbiXaddin.csproj").Descendants()
                .Where(element => element.Name.LocalName == "ProjectReference"
                                  && ((string)element.Attribute("Include") ?? "").Contains("mbi.cad"))
                .ToArray();

            XElement reference = Assert.Single(references);

            Assert.Equal(@"..\platform\mbi.cad\mbi.cad.csproj", (string)reference.Attribute("Include"));
            Assert.Equal("True", reference.Elements().Single(element => element.Name.LocalName == "Private").Value);
        }
    }
}
