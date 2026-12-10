// ModuleCatalog.cs: what the host must know about each module without loading it (design 2.2.1; MS 1.2). PURE: it
// names no Office, VSTO, WinForms or mbi.* type, so it is file-linked into Core.Tests and UI.Tests. A C# catalogue was
// chosen over attributes read by reflection, which load the assembly, and over a manifest read at start-up (MS 1.1).

using System;
using System.Collections.Generic;
using mbiXaddin.Core.Licensing;   // LicenseTier, the host's own enum

namespace mbiXaddin.Core.Modules
{
    /// <summary>
    /// Dark shows only in Developer builds, as the Console group does; Released shows in every build. The stage is a build
    /// constant: no switch row releases a module remotely (D-M3, answer A).
    /// </summary>
    public enum ModuleReleaseStage { Dark = 0, Released = 1 }

    /// <summary>A capability a module declares, with the tier it needs until the owner decides tiers (design 2.7).</summary>
    public sealed class CapabilityDescriptor
    {
        public CapabilityDescriptor(string id, LicenseTier defaultMinTier)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            DefaultMinTier = defaultMinTier;
        }

        /// <summary>The capability's id, such as "stationx.core".</summary>
        public string Id { get; }

        /// <summary>The tier a press needs; every StationX capability is Free until tiers are decided.</summary>
        public LicenseTier DefaultMinTier { get; }
    }

    /// <summary>One entry command: the ribbon button that starts it, and the capability a press needs.</summary>
    public sealed class EntryCommandDescriptor
    {
        public EntryCommandDescriptor(string commandId, string buttonControl, string capabilityId)
        {
            CommandId = commandId ?? throw new ArgumentNullException(nameof(commandId));
            ButtonControl = buttonControl ?? throw new ArgumentNullException(nameof(buttonControl));
            CapabilityId = capabilityId ?? throw new ArgumentNullException(nameof(capabilityId));
        }

        /// <summary>The command the module runs, such as "open".</summary>
        public string CommandId { get; }

        /// <summary>The designer name of the button that starts it, such as "btnStationX".</summary>
        public string ButtonControl { get; }

        /// <summary>The capability a press needs.</summary>
        public string CapabilityId { get; }
    }

    /// <summary>What the host must know about one module without loading it.</summary>
    public sealed class ModuleDescriptor
    {
        public ModuleDescriptor(
            string id, string displayName, string assemblyName, string entryTypeName, IReadOnlyList<string> otherAssemblies,
            int contractMajor, string groupControl, IReadOnlyList<EntryCommandDescriptor> commands,
            IReadOnlyList<CapabilityDescriptor> capabilities, ModuleReleaseStage stage, long sizeBudgetBytes,
            string purpose = null)
        {
            Purpose = purpose;
            Id = id ?? throw new ArgumentNullException(nameof(id));
            DisplayName = displayName ?? throw new ArgumentNullException(nameof(displayName));
            AssemblyName = assemblyName ?? throw new ArgumentNullException(nameof(assemblyName));
            EntryTypeName = entryTypeName ?? throw new ArgumentNullException(nameof(entryTypeName));
            if (otherAssemblies == null) throw new ArgumentNullException(nameof(otherAssemblies));
            ContractMajor = contractMajor;
            GroupControl = groupControl ?? throw new ArgumentNullException(nameof(groupControl));
            Commands = commands ?? throw new ArgumentNullException(nameof(commands));
            Capabilities = capabilities ?? throw new ArgumentNullException(nameof(capabilities));
            Stage = stage;
            SizeBudgetBytes = sizeBudgetBytes;

            var assemblies = new List<string> { assemblyName };
            assemblies.AddRange(otherAssemblies);
            Assemblies = assemblies.AsReadOnly();

            var owned = new List<string> { groupControl };
            foreach (EntryCommandDescriptor command in commands) owned.Add(command.ButtonControl);
            OwnedControls = owned.AsReadOnly();
        }

        /// <summary>Lowercase and stable; also the switch row's key and the module's settings folder.</summary>
        public string Id { get; }

        /// <summary>The name the user sees, such as "StationX".</summary>
        public string DisplayName { get; }

        /// <summary>
        /// MOCK (#180; never merges): what the module is for, the phrase that ends the ready button's tip ("for bridge
        /// geometry along a road"); null when the tip names the module alone. Review 1 on #180 (R4) proposes it for b4,
        /// since the tip shows before the module loads.
        /// </summary>
        public string Purpose { get; }

        /// <summary>The assembly the host loads by name on the first press.</summary>
        public string AssemblyName { get; }

        /// <summary>The full name of the entry type in that assembly, which implements the module contract.</summary>
        public string EntryTypeName { get; }

        /// <summary>
        /// The module's own assemblies, its entry assembly first: the ones the start-up audit allows once the module is
        /// activated, and the ones the release step G12 finds in the package (the owner, #127, 2026-12-09).
        /// </summary>
        public IReadOnlyList<string> Assemblies { get; }

        /// <summary>The module contract major this host expects.</summary>
        public int ContractMajor { get; }

        /// <summary>The designer name of the module's ribbon group, such as "grpStationX".</summary>
        public string GroupControl { get; }

        /// <summary>The module's entry commands, each on its own button.</summary>
        public IReadOnlyList<EntryCommandDescriptor> Commands { get; }

        /// <summary>The capabilities the module declares; every command needs one of them.</summary>
        public IReadOnlyList<CapabilityDescriptor> Capabilities { get; }

        /// <summary>Whether the module shows outside Developer builds.</summary>
        public ModuleReleaseStage Stage { get; }

        /// <summary>The most all of the module's own DLLs may weigh, uncompressed (D-M9).</summary>
        public long SizeBudgetBytes { get; }

        /// <summary>The group and every entry button: the controls only the module's command writes (design 2.5.5).</summary>
        public IReadOnlyList<string> OwnedControls { get; }

        /// <summary>The declared capability with this id, or null when the module declares none.</summary>
        public CapabilityDescriptor FindCapability(string capabilityId)
        {
            foreach (CapabilityDescriptor capability in Capabilities)
            {
                if (string.Equals(capability.Id, capabilityId, StringComparison.Ordinal)) return capability;
            }

            return null;
        }
    }

    /// <summary>Every module the host knows. Guard G18 holds it consistent, and G4 holds each control to one owner.</summary>
    public static class ModuleCatalog
    {
        /// <summary>The assembly every module runs on: the start-up audit allows it once any module is activated.</summary>
        public const string PlatformAssembly = "mbi.platform";

        /// <summary>StationX (design 2.2.1).</summary>
        public static readonly ModuleDescriptor StationX = new ModuleDescriptor(
            id: "stationx", displayName: "StationX",
            assemblyName: "mbi.stationx.ui", entryTypeName: "mbi.stationx.ui.StationXModule",
            otherAssemblies: new[] { "mbi.stationx.core" },
            contractMajor: 1, groupControl: "grpStationX",
            commands: new[] { new EntryCommandDescriptor("open", "btnStationX", "stationx.core") },
            capabilities: new[] { new CapabilityDescriptor("stationx.core", LicenseTier.Free) },
            stage: ModuleReleaseStage.Dark, sizeBudgetBytes: 1500000,
            purpose: "for bridge geometry along a road");   // MOCK (#180): the words approved on 2026-12-09

        /// <summary>Every module, in ribbon order.</summary>
        public static readonly IReadOnlyList<ModuleDescriptor> All = Array.AsReadOnly(new[] { StationX });

        /// <summary>Whether a module owns the control with this designer name; it feeds the ribbon's HasOwner.</summary>
        public static bool OwnsControl(string controlName)
        {
            foreach (ModuleDescriptor module in All)
            {
                foreach (string owned in module.OwnedControls)
                {
                    if (string.Equals(owned, controlName, StringComparison.Ordinal)) return true;
                }
            }

            return false;
        }

        /// <summary>The module with this id, or null when the catalogue has none.</summary>
        public static ModuleDescriptor Find(string moduleId)
        {
            foreach (ModuleDescriptor module in All)
            {
                if (string.Equals(module.Id, moduleId, StringComparison.Ordinal)) return module;
            }

            return null;
        }
    }
}
