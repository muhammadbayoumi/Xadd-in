using System;
using System.Runtime.CompilerServices;
using mbi.rebarx.ui;

#if !NET
namespace System.Runtime.CompilerServices
{
    /// <summary>The compiler's own mark for a start of the module, which .NET Framework lacks.</summary>
    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    internal sealed class ModuleInitializerAttribute : Attribute
    {
    }
}
#endif

namespace RebarX.Tests
{
    /// <summary>
    /// A suite that holds this file runs as a Developer build does, with every input of RebarX, those that no output reads yet too
    /// (<see cref="RebarXTables.ShowsUnreadInputs"/>). The tables are made once in a process, so it is the whole suite or none of it.
    /// </summary>
    internal static class EveryRebarXInput
    {
        [ModuleInitializer]
        internal static void Choose() => AppContext.SetSwitch(RebarXTables.UnreadInputsSwitch, true);
    }
}
