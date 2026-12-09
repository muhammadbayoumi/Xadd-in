namespace mbi.platform.modules
{
    /// <summary>Why a module could not be loaded or initialised (design 2.4.3 and its failure table, 2.4.4).</summary>
    public enum ModuleFailureReason
    {
        /// <summary>Nothing failed.</summary>
        None,

        /// <summary>The module's assembly is not where probing looks for it (a FileNotFoundException).</summary>
        AssemblyMissing,

        /// <summary>The assembly is there but cannot be loaded: damaged, or a name or version the runtime refuses.</summary>
        AssemblyInvalid,

        /// <summary>The assembly has no type by the entry type's name, or the name is not a plain type name.</summary>
        TypeMissing,

        /// <summary>The entry type is not a public, non-abstract IModule with a public parameterless constructor.</summary>
        NotAModule,

        /// <summary>The entry type's constructor threw.</summary>
        ConstructorFailed,

        /// <summary>The module reported no identity, or an id other than its descriptor's.</summary>
        IdentityMismatch,

        /// <summary>The module was built against a contract version this host cannot run (guard G10).</summary>
        ContractMismatch,

        /// <summary>The module's Initialize threw, or the host to initialise it with could not be built.</summary>
        InitializeFailed,
    }
}
