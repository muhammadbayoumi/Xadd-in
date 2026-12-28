using System;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace System.Runtime.CompilerServices
{
    /// <summary>What the compiler looks for on a module initializer. .NET Framework does not have it.</summary>
    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    internal sealed class ModuleInitializerAttribute : Attribute
    {
    }
}

namespace Platform.Tests
{
    /// <summary>
    /// Makes the hand cursor before any test runs. .NET Framework makes it at its first use, without a lock, so two test
    /// classes side by side could each make one, and two hands are not equal (#2783).
    /// </summary>
    internal static class MakesTheHand
    {
        [ModuleInitializer]
        internal static void Make() => GC.KeepAlive(Cursors.Hand);
    }
}
