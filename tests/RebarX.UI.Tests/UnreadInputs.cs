using System;
using System.Runtime.CompilerServices;
using mbi.rebarx.ui;
using Xunit.Sdk;

namespace System.Runtime.CompilerServices
{
    /// <summary>The compiler's own mark for <see cref="RebarX.UI.Tests.UnreadInputs"/>'s start, which .NET Framework lacks.</summary>
    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    internal sealed class ModuleInitializerAttribute : Attribute
    {
    }
}

namespace RebarX.UI.Tests
{
    /// <summary>
    /// The two sides of the one switch over #1132's inputs that no output reads yet (<see cref="RebarXTables.ShowsUnreadInputs"/>).
    /// The build decides it, and CI builds a release alone, so the tests decide it here instead: the whole suite runs as a
    /// Developer build, with every input, and <see cref="InARelease"/> runs a test as a release, without them. The tables are
    /// made once, when RebarX is first used, so the release's side runs in an application domain of its own.
    /// </summary>
    internal static class UnreadInputs
    {
        private const string Release = "rebarx.tests.release", Failure = "rebarx.tests.failure";

        [ModuleInitializer]
        internal static void Choose() =>
            AppContext.SetSwitch(RebarXTables.UnreadInputsSwitch, AppDomain.CurrentDomain.GetData(Release) == null);

        /// <summary>Runs a test as a release runs. <paramref name="test"/> is a static method, as the other domain shares no object.</summary>
        public static void InARelease(CrossAppDomainDelegate test)
        {
            AppDomain here = AppDomain.CurrentDomain;
            AppDomain release = AppDomain.CreateDomain("RebarX in a release", null, new AppDomainSetup
            {
                ApplicationBase = here.BaseDirectory,
                ConfigurationFile = here.SetupInformation.ConfigurationFile,
            });
            try
            {
                release.SetData(Release, true);
                release.DoCallBack(new Call(test).Run);
                string failure = (string)release.GetData(Failure);
                if (failure != null) throw new XunitException("In a release: " + failure);
            }
            finally
            {
                AppDomain.Unload(release);
            }
        }

        // A failed assertion does not cross domains whole, so its text does.
        [Serializable]
        private sealed class Call
        {
            private readonly CrossAppDomainDelegate _test;

            public Call(CrossAppDomainDelegate test)
            {
                _test = test;
            }

            public void Run()
            {
                try
                {
                    _test();
                }
                catch (Exception e)
                {
                    AppDomain.CurrentDomain.SetData(Failure, e.ToString());
                }
            }
        }
    }
}
