using System;
using Xunit;
using Xunit.Sdk;

namespace Sync.Tests
{
    /// <summary>
    /// Excel's exit stops the modules and their shell windows first (#584; design 2.6.2, 3.2.6): step 0 of
    /// <c>ThisAddIn_Shutdown</c> calls <c>ModuleSession.ShutdownIfActivated()</c> in its own try, before the ribbon and the
    /// bootstrapper. The add-in has no compiled test (VSTO), so this guard reads the source, as guard G1d does.
    /// <para>
    /// The call is a no-op when no module was pressed (rule L7): <c>ShutdownIfActivated</c> returns before it touches
    /// <c>ModuleBridge</c> while <c>ModuleActivations.HasActivations</c> is false, which a new record is
    /// (Core.Tests <c>ModuleActivationsTests.A_new_record_is_empty</c>).
    /// </para>
    /// </summary>
    public class ThisAddInShutdownGuardTests
    {
        private const string ShutdownSignature = "privatevoidThisAddIn_Shutdown(objectsender,EventArgse)";
        private const string StepZero =
            "try{mbiXaddin.UI.Modules.ModuleSession.ShutdownIfActivated();}catch(Exceptionex){";
        private const string RibbonStep = "ShutdownRibbon();";
        private const string NoOpGuard = "{if(!Activations.HasActivations)return;";

        private static string Dense(params string[] parts) => SourceTextGuard.Dense(SourceTextGuard.ReadScrubbed(parts));

        private static string ShutdownBody(string addIn) => SourceTextGuard.Body(addIn, ShutdownSignature);

        private static void AssertStepZero(string addIn, string session)
        {
            string body = ShutdownBody(addIn);
            int step0 = body.IndexOf(StepZero, StringComparison.Ordinal);
            Assert.True(step0 >= 0, "ThisAddIn_Shutdown calls ModuleSession.ShutdownIfActivated() in its own try.");
            Assert.Equal(step0, body.IndexOf("ShutdownIfActivated", StringComparison.Ordinal) - "try{mbiXaddin.UI.Modules.ModuleSession.".Length);
            int ribbon = body.IndexOf(RibbonStep, StringComparison.Ordinal);
            Assert.True(ribbon > step0, "Step 0 runs before the ribbon and the bootstrapper shut down.");
            Assert.StartsWith(NoOpGuard, SourceTextGuard.Body(session, "publicstaticvoidShutdownIfActivated(stringreasonCode=null)"), StringComparison.Ordinal);
        }

        private static string AddIn() => Dense("mbiXaddin", "ThisAddIn.cs");

        private static string Session() => Dense("mbiXaddin", "UI", "Modules", "ModuleSession.cs");

        [Fact]
        public void Excel_exit_stops_the_modules_first_and_only_when_one_was_pressed()
        {
            AssertStepZero(AddIn(), Session());
        }

        [Fact]
        public void SelfTestCatchesTheMutants()
        {
            string addIn = AddIn();
            string session = Session();
            string body = ShutdownBody(addIn);
            string withoutStep0 = addIn.Replace(StepZero, "try{Nothing();}catch(Exceptionex){");
            string afterRibbon = addIn.Replace(body, body.Replace(StepZero, "try{}catch(Exceptionex){").Replace(RibbonStep, RibbonStep + StepZero + "}"));
            string sessionAlwaysRuns = session.Replace(NoOpGuard, "{");

            Assert.ThrowsAny<XunitException>(() => AssertStepZero(withoutStep0, session));
            Assert.ThrowsAny<XunitException>(() => AssertStepZero(afterRibbon, session));
            Assert.ThrowsAny<XunitException>(() => AssertStepZero(addIn, sessionAlwaysRuns));
        }
    }
}
