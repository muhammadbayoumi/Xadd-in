using System;
using System.IO;
using System.Reflection;

namespace mbi.platform.modules
{
    /// <summary>
    /// Today's loader (design 2.4.3). It resolves the entry type by name, so the runtime's probing finds the assembly in
    /// the add-in's own folder; then it constructs the type and casts it to <see cref="IModule"/>. The host names no
    /// module type, and there is no custom resolver and no second application domain.
    /// </summary>
    public sealed class ProbingPathLoader : IModuleLoader
    {
        /// <summary>
        /// Loads the entry type from the named assembly and constructs one new instance. Never throws: each failure comes
        /// back as the reason the failure table names (design 2.4.4).
        /// </summary>
        public ModuleLoadResult Load(string assemblyName, string entryTypeName)
        {
            if (string.IsNullOrWhiteSpace(assemblyName))
                return ModuleLoadResult.Failed(ModuleFailureReason.AssemblyMissing,
                    new ArgumentException("No assembly is named.", nameof(assemblyName)));

            // A comma would make the entry name assembly-qualified, and then the descriptor's assembly would no longer
            // decide where the type comes from.
            if (string.IsNullOrWhiteSpace(entryTypeName) || entryTypeName.IndexOf(',') >= 0)
                return ModuleLoadResult.Failed(ModuleFailureReason.TypeMissing,
                    new ArgumentException("The entry type is not a plain type name.", nameof(entryTypeName)));

            Type type;
            try
            {
                type = Type.GetType(entryTypeName + ", " + assemblyName, throwOnError: true);
            }
            catch (Exception exception)
            {
                return ModuleLoadResult.Failed(BindFailure(exception), exception);
            }

            bool constructible;
            try
            {
                constructible = IsConstructibleModule(type);
            }
            catch (Exception exception)
            {
                // Looking for the parameterless constructor resolves the parameter types of every public constructor, so a
                // dependency missing from the module's folder surfaces here, after the bind.
                return ModuleLoadResult.Failed(BindFailure(exception), exception);
            }

            if (!constructible)
                return ModuleLoadResult.Failed(ModuleFailureReason.NotAModule, null);

            try
            {
                return ModuleLoadResult.Loaded((IModule)Activator.CreateInstance(type));
            }
            catch (TargetInvocationException exception)
            {
                return ModuleLoadResult.Failed(ModuleFailureReason.ConstructorFailed, exception.InnerException ?? exception);
            }
            catch (Exception exception)
            {
                return ModuleLoadResult.Failed(ModuleFailureReason.ConstructorFailed, exception);
            }
        }

        /// <summary>
        /// The reason for an exception from the bind or from reading the bound type: a missing file, a type name that does
        /// not resolve, or else an assembly the runtime refused.
        /// </summary>
        private static ModuleFailureReason BindFailure(Exception exception)
        {
            if (exception is FileNotFoundException) return ModuleFailureReason.AssemblyMissing;
            if (exception is TypeLoadException || exception is ArgumentException) return ModuleFailureReason.TypeMissing;
            return ModuleFailureReason.AssemblyInvalid;   // BadImageFormatException, FileLoadException, and any other
        }

        private static bool IsConstructibleModule(Type type)
            => type.IsClass
               && !type.IsAbstract
               && type.IsVisible
               && !type.ContainsGenericParameters
               && typeof(IModule).IsAssignableFrom(type)
               && type.GetConstructor(Type.EmptyTypes) != null;
    }
}
