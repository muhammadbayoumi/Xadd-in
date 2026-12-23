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
    /// Developer build, with every input, <see cref="InARelease"/> runs a test as a release, without them, and
    /// <see cref="AsBuilt"/> runs one with nothing decided here, as the shipped add-in runs. The tables are made once, when
    /// RebarX is first used, so each of the two runs in an application domain of its own.
    /// </summary>
    internal static class UnreadInputs
    {
        private const string Shows = "rebarx.tests.shows", Failure = "rebarx.tests.failure", BuildDecides = "the build";

        [ModuleInitializer]
        internal static void Choose()
        {
            object shows = AppDomain.CurrentDomain.GetData(Shows);
            if (!Equals(shows, BuildDecides)) AppContext.SetSwitch(RebarXTables.UnreadInputsSwitch, shows == null);
        }

        /// <summary>Runs a test as a release runs. <paramref name="test"/> is a static method, as the other domain shares no object.</summary>
        public static void InARelease(CrossAppDomainDelegate test) => Run(test, "no");

        /// <summary>Runs a test with the switch not set, so the build decides, as in the shipped add-in. <paramref name="test"/> is a static method.</summary>
        public static void AsBuilt(CrossAppDomainDelegate test) => Run(test, BuildDecides);

        private static void Run(CrossAppDomainDelegate test, string shows)
        {
            AppDomain here = AppDomain.CurrentDomain;
            AppDomain other = AppDomain.CreateDomain("RebarX, shows its unread inputs: " + shows, null, new AppDomainSetup
            {
                ApplicationBase = here.BaseDirectory,
                ConfigurationFile = here.SetupInformation.ConfigurationFile,
            });
            try
            {
                other.SetData(Shows, shows);
                other.DoCallBack(new Call(test).Run);
                string failure = (string)other.GetData(Failure);
                if (failure != null) throw new XunitException("Shows its unread inputs: " + shows + ". " + failure);
            }
            finally
            {
                AppDomain.Unload(other);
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
