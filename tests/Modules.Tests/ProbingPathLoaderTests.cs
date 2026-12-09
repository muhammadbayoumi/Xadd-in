using System;
using System.IO;
using mbi.platform.modules;
using Xunit;

namespace Modules.Tests
{
    /// <summary>
    /// The loader on real binds (design 2.4.3; MS 3.3, 3.5): it resolves the entry type by name from the probing path,
    /// the folder these tests run from, and names each failure by the table's reason without ever throwing.
    /// </summary>
    public class ProbingPathLoaderTests
    {
        private const string Self = "Modules.Tests";
        private readonly IModuleLoader _loader = new ProbingPathLoader();

        [Fact]
        public void A_module_type_in_an_assembly_on_the_probing_path_is_constructed()
        {
            ModuleLoadResult result = _loader.Load(Self, typeof(HealthyModule).FullName);

            Assert.Equal(ModuleFailureReason.None, result.Failure);
            Assert.IsType<HealthyModule>(result.Module);
            Assert.Null(result.ExceptionType);
        }

        [Fact]
        public void Each_load_constructs_a_new_instance()
        {
            IModule first = _loader.Load(Self, typeof(HealthyModule).FullName).Module;
            IModule second = _loader.Load(Self, typeof(HealthyModule).FullName).Module;

            Assert.NotNull(first);
            Assert.NotSame(first, second);
        }

        [Fact]
        public void An_assembly_that_is_not_there_is_AssemblyMissing()
        {
            ModuleLoadResult result = _loader.Load("mbi.no.such.module", "mbi.no.such.module.Entry");

            Assert.Equal(ModuleFailureReason.AssemblyMissing, result.Failure);
            Assert.Null(result.Module);
            Assert.Equal(typeof(FileNotFoundException).FullName, result.ExceptionType);
        }

        [Fact]
        public void A_damaged_assembly_is_AssemblyInvalid()
        {
            string name = "mbi.damaged." + Guid.NewGuid().ToString("N");
            string path = Path.Combine(AppContext.BaseDirectory, name + ".dll");
            File.WriteAllBytes(path, new byte[] { 0x4D, 0x5A, 0x00, 0x01, 0x02, 0x03 });   // "MZ", and nothing a loader can read
            try
            {
                ModuleLoadResult result = _loader.Load(name, name + ".Entry");

                Assert.Equal(ModuleFailureReason.AssemblyInvalid, result.Failure);
                Assert.Null(result.Module);
                Assert.Equal(typeof(BadImageFormatException).FullName, result.ExceptionType);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public void A_type_the_assembly_does_not_have_is_TypeMissing()
        {
            ModuleLoadResult result = _loader.Load(Self, "Modules.Tests.NoSuchModule");

            Assert.Equal(ModuleFailureReason.TypeMissing, result.Failure);
            Assert.Null(result.Module);
            Assert.Equal(typeof(TypeLoadException).FullName, result.ExceptionType);
        }

        [Fact]
        public void An_assembly_name_the_runtime_refuses_is_AssemblyInvalid()
        {
            // "Another" is no name=value pair, so the runtime cannot read the name and throws FileLoadException.
            ModuleLoadResult result = _loader.Load(Self + ", Another", typeof(HealthyModule).FullName);

            Assert.Equal(ModuleFailureReason.AssemblyInvalid, result.Failure);
            Assert.Null(result.Module);
            Assert.Equal(typeof(FileLoadException).FullName, result.ExceptionType);
        }

        [Theory]
        [InlineData(null, "Modules.Tests.HealthyModule", ModuleFailureReason.AssemblyMissing)]
        [InlineData("", "Modules.Tests.HealthyModule", ModuleFailureReason.AssemblyMissing)]
        [InlineData(" ", "Modules.Tests.HealthyModule", ModuleFailureReason.AssemblyMissing)]
        [InlineData(null, null, ModuleFailureReason.AssemblyMissing)]
        [InlineData(Self, null, ModuleFailureReason.TypeMissing)]
        [InlineData(Self, "", ModuleFailureReason.TypeMissing)]
        // Assembly-qualified: without the loader's own check, the runtime would read "Another, Modules.Tests" as the
        // assembly's name and refuse it as invalid.
        [InlineData(Self, "Modules.Tests.HealthyModule, Another", ModuleFailureReason.TypeMissing)]
        // Malformed: the runtime's type-name parser throws ArgumentException.
        [InlineData(Self, "Modules.Tests.HealthyModule[", ModuleFailureReason.TypeMissing)]
        public void A_name_that_does_not_resolve_is_a_failure_and_never_a_throw(string assemblyName, string entryTypeName, ModuleFailureReason reason)
        {
            ModuleLoadResult result = _loader.Load(assemblyName, entryTypeName);

            Assert.Equal(reason, result.Failure);
            Assert.Null(result.Module);
            Assert.NotNull(result.ExceptionType);
        }

        [Theory]
        [InlineData(typeof(NotAModuleAtAll))]
        [InlineData(typeof(AbstractModule))]
        [InlineData(typeof(NoParameterlessConstructorModule))]
        [InlineData(typeof(InternalModule))]
        [InlineData(typeof(GenericModule<>))]
        [InlineData(typeof(IModule))]
        public void A_type_that_is_not_a_public_constructible_module_is_NotAModule(Type type)
        {
            ModuleLoadResult result = _loader.Load(type.Assembly.GetName().Name, type.FullName);

            Assert.Equal(ModuleFailureReason.NotAModule, result.Failure);
            Assert.Null(result.Module);
            Assert.Null(result.ExceptionType);
        }

        [Fact]
        public void A_constructor_that_throws_is_ConstructorFailed_with_the_constructors_own_exception()
        {
            ModuleLoadResult result = _loader.Load(Self, typeof(ThrowingConstructorModule).FullName);

            Assert.Equal(ModuleFailureReason.ConstructorFailed, result.Failure);
            Assert.Null(result.Module);
            Assert.Equal(typeof(InvalidOperationException).FullName, result.ExceptionType);
            Assert.Equal("constructor", result.Exception.Message);
        }
    }
}
