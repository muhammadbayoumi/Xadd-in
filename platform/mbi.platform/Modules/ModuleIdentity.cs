using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace mbi.platform.modules
{
    /// <summary>
    /// Who a module says it is (design 2.2.2). The runtime compares the id with its descriptor's, and the contract
    /// version with <see cref="ModuleContract"/>, before it initialises the module.
    /// </summary>
    public sealed class ModuleIdentity
    {
        /// <summary>
        /// Creates an identity. The capability list is copied, so a later change to the caller's list does not reach it.
        /// </summary>
        public ModuleIdentity(string id, string displayName, Version version,
                              int contractMajor, int contractMinor, IReadOnlyList<string> capabilityIds)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            DisplayName = displayName ?? throw new ArgumentNullException(nameof(displayName));
            Version = version ?? throw new ArgumentNullException(nameof(version));
            if (capabilityIds == null) throw new ArgumentNullException(nameof(capabilityIds));

            ContractMajor = contractMajor;
            ContractMinor = contractMinor;
            CapabilityIds = new ReadOnlyCollection<string>(capabilityIds.ToArray());
        }

        /// <summary>The module's id, which must equal its descriptor's.</summary>
        public string Id { get; }

        /// <summary>The module's name as the user sees it.</summary>
        public string DisplayName { get; }

        /// <summary>The module assembly's version, which is the add-in's (design 2.3.1; guard G10).</summary>
        public Version Version { get; }

        /// <summary>The major version of the contract the module was built against.</summary>
        public int ContractMajor { get; }

        /// <summary>The minor version of the contract the module was built against.</summary>
        public int ContractMinor { get; }

        /// <summary>The capability ids the module will ask about; in phase 1 its entry capability alone (design 2.2.5).</summary>
        public IReadOnlyList<string> CapabilityIds { get; }
    }
}
