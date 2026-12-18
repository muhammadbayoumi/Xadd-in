using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.modules;
using mbiXaddin.Core.Modules;
using Xunit;

namespace Modules.Tests
{
    /// <summary>
    /// Guard G6 (STATIONX-DESIGN.md 2.9; #657): every descriptor in the host's catalogue resolves by name, through the
    /// loader the host uses, to a public module type with a parameterless constructor, and that module reports its
    /// descriptor's id, the contract major and only capability ids the descriptor declares. The failure it must catch is
    /// a misspelt type name: the module's own tests name the type by a string of their own, so a typo in
    /// <c>ModuleCatalog.cs</c> passes them and reaches the owner's press.
    /// </summary>
    public class CatalogueResolutionTests
    {
        /// <summary>What is wrong with one descriptor, as the host would meet it at the first press; empty when nothing is.</summary>
        private static IReadOnlyList<string> Problems(ModuleDescriptor descriptor)
        {
            var problems = new List<string>();
            ModuleLoadResult load = new ProbingPathLoader().Load(descriptor.AssemblyName, descriptor.EntryTypeName);
            if (load.Module == null)
            {
                problems.Add(descriptor.Id + ": " + descriptor.EntryTypeName + " in " + descriptor.AssemblyName
                             + " did not load (" + load.Failure + ", " + (load.ExceptionType ?? "no exception") + ").");
                return problems;
            }

            ModuleIdentity identity = load.Module.Identity;
            if (!string.Equals(identity.Id, descriptor.Id, StringComparison.Ordinal))
                problems.Add(descriptor.Id + ": the module says its id is '" + identity.Id + "'.");
            if (descriptor.ContractMajor != ModuleContract.Major)
                problems.Add(descriptor.Id + ": the descriptor expects contract " + descriptor.ContractMajor + ", the platform is " + ModuleContract.Major + ".");
            if (identity.ContractMajor != descriptor.ContractMajor)
                problems.Add(descriptor.Id + ": the module was built against contract " + identity.ContractMajor + ".");
            foreach (string capability in identity.CapabilityIds.Where(id => descriptor.FindCapability(id) == null))
                problems.Add(descriptor.Id + ": the module reports capability '" + capability + "', which the descriptor does not declare.");

            return problems;
        }

        /// <summary>StationX's descriptor with one field changed, as a typo in the catalogue would change it.</summary>
        private static ModuleDescriptor Planted(
            string id = null, string assemblyName = null, string entryTypeName = null, int? contractMajor = null,
            IReadOnlyList<CapabilityDescriptor> capabilities = null)
        {
            ModuleDescriptor real = ModuleCatalog.StationX;
            return new ModuleDescriptor(
                id ?? real.Id, real.DisplayName, real.PurposePhrase, assemblyName ?? real.AssemblyName,
                entryTypeName ?? real.EntryTypeName, real.Assemblies.Skip(1).ToArray(), contractMajor ?? real.ContractMajor,
                real.GroupControl, real.Commands, capabilities ?? real.Capabilities, real.Stage, real.SizeBudgetBytes);
        }

        [Fact]
        public void Every_catalogue_module_resolves_by_name_and_agrees_with_its_descriptor()
        {
            Assert.NotEmpty(ModuleCatalog.All);
            Assert.Empty(ModuleCatalog.All.SelectMany(Problems));
        }

        [Fact]
        public void The_check_itself_passes_StationXs_real_descriptor()
        {
            // Without this the planted cases below could fail for a reason the real descriptor shares.
            Assert.Empty(Problems(Planted()));
        }

        [Fact]
        public void A_misspelt_entry_type_name_fails_it()
        {
            Assert.Contains(Problems(Planted(entryTypeName: "mbi.stationx.ui.StationXModul")), p => p.Contains("did not load (TypeMissing"));
        }

        [Fact]
        public void A_misspelt_assembly_name_fails_it()
        {
            Assert.Contains(Problems(Planted(assemblyName: "mbi.stationx.uii")), p => p.Contains("did not load"));
        }

        [Fact]
        public void A_type_that_is_not_a_module_fails_it()
        {
            Assert.Contains(Problems(Planted(assemblyName: "mscorlib", entryTypeName: "System.Object")), p => p.Contains("did not load (NotAModule"));
        }

        [Fact]
        public void An_id_the_module_does_not_report_fails_it()
        {
            Assert.Contains(Problems(Planted(id: "stationX")), p => p.Contains("says its id is 'stationx'"));
        }

        [Fact]
        public void A_contract_major_other_than_the_platforms_fails_it()
        {
            IReadOnlyList<string> problems = Problems(Planted(contractMajor: ModuleContract.Major + 1));
            Assert.Contains(problems, p => p.Contains("the platform is"));
            Assert.Contains(problems, p => p.Contains("built against contract"));
        }

        [Fact]
        public void A_capability_the_descriptor_does_not_declare_fails_it()
        {
            var other = new[] { new CapabilityDescriptor("stationx.other", ModuleCatalog.StationX.Capabilities[0].DefaultMinTier) };
            Assert.Contains(Problems(Planted(capabilities: other)), p => p.Contains("reports capability 'stationx.core'"));
        }
    }
}
