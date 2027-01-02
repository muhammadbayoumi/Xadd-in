// ModuleCatalog.cs: what the host must know about each module without loading it (design 2.2.1; MS 1.2). PURE: it
// names no Office, VSTO, WinForms or mbi.* type, so it is file-linked into Core.Tests, UI.Tests and Modules.Tests (G6).
// A C# catalogue was chosen over attributes read by reflection, which load the assembly, and over a manifest read at
// start-up (MS 1.1).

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
            string id, string displayName, string purposePhrase, string assemblyName, string entryTypeName,
            IReadOnlyList<string> otherAssemblies, int contractMajor, string groupControl,
            IReadOnlyList<EntryCommandDescriptor> commands, IReadOnlyList<CapabilityDescriptor> capabilities,
            ModuleReleaseStage stage, long sizeBudgetBytes, bool hasPages = true)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            DisplayName = displayName ?? throw new ArgumentNullException(nameof(displayName));
            PurposePhrase = purposePhrase ?? throw new ArgumentNullException(nameof(purposePhrase));
            AssemblyName = assemblyName ?? throw new ArgumentNullException(nameof(assemblyName));
            EntryTypeName = entryTypeName ?? throw new ArgumentNullException(nameof(entryTypeName));
            if (otherAssemblies == null) throw new ArgumentNullException(nameof(otherAssemblies));
            ContractMajor = contractMajor;
            GroupControl = groupControl ?? throw new ArgumentNullException(nameof(groupControl));
            Commands = commands ?? throw new ArgumentNullException(nameof(commands));
            Capabilities = capabilities ?? throw new ArgumentNullException(nameof(capabilities));
            Stage = stage;
            SizeBudgetBytes = sizeBudgetBytes;
            HasPages = hasPages;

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
        /// What the module is for, as the ready tip says it after the module's name and a comma, such as
        /// "for bridge geometry along a road": lower case first, no full stop at the end.
        /// </summary>
        public string PurposePhrase { get; }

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

        /// <summary>Whether the module has a page for the window to show. Without one its button is off (the owner, 2027-01-02, #3210).</summary>
        public bool HasPages { get; }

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

        /// <summary>
        /// The window core, the data the module window draws (#306, part 6). The platform references it (H2, #588), so it
        /// ships and loads with the platform, and the start-up audit allows it with the platform.
        /// </summary>
        public const string WindowCoreAssembly = "mbi.window.core";

        /// <summary>
        /// The project core, the tables and their checks with no window (#1956, task 1). The platform references it, so it
        /// ships and loads with the platform, as the window core does.
        /// </summary>
        public const string ProjectCoreAssembly = "mbi.project.core";

        /// <summary>
        /// The drawings' own code, with nothing that paints them (#1956, task 11). The platform references it, so it ships and
        /// loads with the platform, as the window core does.
        /// </summary>
        public const string DrawingCoreAssembly = "mbi.drawing.core";

        /// <summary>
        /// What a product gives a window, as data (#1956). The platform references it, so it ships and loads with the platform,
        /// as the window core does.
        /// </summary>
        public const string WindowPagesAssembly = "mbi.window.pages";

        /// <summary>The assemblies that a platform dialog alone may load.</summary>
        public static readonly IReadOnlyList<string> DialogAssemblies =
            Array.AsReadOnly(new[] { PlatformAssembly, WindowCoreAssembly, ProjectCoreAssembly, DrawingCoreAssembly, WindowPagesAssembly });

        // The result workbook ships in Release too, but only an activated product can request it.
        public const string ProjectFileAssembly = "mbi.project.file";
        public static readonly IReadOnlyList<string> PlatformAssemblies =
            new List<string>(DialogAssemblies) { ProjectFileAssembly }.AsReadOnly();

        /// <summary>
        /// The web window's own assemblies (#2674): the page and its messages, and the window that shows it. Both ship with
        /// the add-in (G12). They are not the platform's: a message on the card loads that one, and these are loaded by the press that opens the window.
        /// </summary>
        public static readonly IReadOnlyList<string> WebWindowAssemblies =
            Array.AsReadOnly(new[] { "mbi.window.web", "mbi.window.webview" });

        /// <summary>
        /// The Module tab's name in the ribbon designer (design 2.5.1). The tab holds every module's group, and the
        /// module system alone shows or hides it, so the first-run setup leaves it as it is (2.5.5).
        /// </summary>
        public const string TabControl = "tabModule";

        /// <summary>StationX (design 2.2.1).</summary>
        public static readonly ModuleDescriptor StationX = new ModuleDescriptor(
            id: "stationx", displayName: "StationX", purposePhrase: "for bridge geometry along a road",
            assemblyName: "mbi.stationx.ui", entryTypeName: "mbi.stationx.ui.StationXModule",
            otherAssemblies: new[] { "mbi.stationx.core" },
            contractMajor: 1, groupControl: "grpStationX",
            commands: new[] { new EntryCommandDescriptor("open", "btnStationX", "stationx.core") },
            capabilities: new[] { new CapabilityDescriptor("stationx.core", LicenseTier.Free) },
            stage: ModuleReleaseStage.Dark, sizeBudgetBytes: 1500000, hasPages: false);

        /// <summary>
        /// RebarX, reinforcement shop drawings, piles first (plan #310, part R5). Dark until R4 gives the window its content
        /// (the owner, 2026-12-19, #310 -7864497125). Its budget is StationX's phase-1 budget, D-M9's one figure for a
        /// module's own DLLs (design 2.3.2).
        /// </summary>
        public static readonly ModuleDescriptor RebarX = new ModuleDescriptor(
            id: "rebarx", displayName: "RebarX", purposePhrase: "for reinforcement shop drawings of piles",
            assemblyName: "mbi.rebarx.ui", entryTypeName: "mbi.rebarx.ui.RebarXModule",
            otherAssemblies: new[] { "mbi.rebarx.core", "mbi.rebarx.project", "mbi.rebarx.pages" },
            contractMajor: 1, groupControl: "grpRebarX",
            commands: new[] { new EntryCommandDescriptor("open", "btnRebarX", "rebarx.core") },
            capabilities: new[] { new CapabilityDescriptor("rebarx.core", LicenseTier.Free) },
            stage: ModuleReleaseStage.Dark, sizeBudgetBytes: 1500000);

        /// <summary>Every module, in ribbon order: RebarX's group stands beside StationX's.</summary>
        public static readonly IReadOnlyList<ModuleDescriptor> All = Array.AsReadOnly(new[] { StationX, RebarX });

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
