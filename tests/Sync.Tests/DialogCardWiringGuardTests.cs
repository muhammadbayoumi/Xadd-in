using System;
using Xunit;
using Xunit.Sdk;

namespace Sync.Tests
{
    /// <summary>
    /// The add-in's side of the dialog card (#995 part 2a; #1588 gate, tests SHOULD-2). DialogHelper and the module host's
    /// dialogs adapter need VSTO and compile into no test project; the decisions are CardAnswers' and AlertCard's, which
    /// Platform.Tests reach, so only their dispatch is left here and is held as written: a box the card does not take
    /// falls to Windows' own, a confirm's destructive flag reaches the card from the module's emphasis, and the card's
    /// label check at the owner's DPI runs before the chain's first level.
    /// </summary>
    public class DialogCardWiringGuardTests
    {
        private const string RenderSignature =
            "privatestaticDialogResultRender(stringmessage,stringtitle,MessageBoxIconicon,MessageBoxButtonsbuttons,"
            + "MessageBoxDefaultButtondefaultButton)";

        private const string RenderFallBack =
            "try{DialogResultanswer=ShowModern(message,title,buttons,owner);if(answer!=DialogResult.None)returnanswer;}";

        private const string RenderTail = "returnShowClassic(message,title,icon,buttons,defaultButton,isRtl,owner);}";

        private const string ShowModernSignature =
            "privatestaticDialogResultShowModern(stringmessage,stringtitle,MessageBoxButtonsbuttons,IWin32Windowowner)";

        private const string ShowModernBody = "{WarnIfUnowned(owner,title);returnModuleSession.ShowCard(owner,title,message,buttons);}";

        private const string ConfirmSignature =
            "publicstaticboolShowConfirmAction(stringmessage,stringtitle,stringconfirmLabel,booldestructive=false)";

        private const string RenderConfirmSignature =
            "privatestaticboolRenderConfirm(stringmessage,stringtitle,stringconfirmLabel,booldestructive)";

        private const string CheckAtTheOwnersDpi = "check=()=>ModuleSession.CheckCardLabelAt(confirmLabel,owner);";

        private const string ModernConfirm = "returnModuleSession.ConfirmOnCard(owner,title,message,confirmLabel,destructive);";

        private const string ChainTail = "TraceSource),check);}";

        private const string AdapterConfirm =
            "publicboolConfirm(stringtitle,stringmessage,stringconfirmLabel,mbi.window.core.ButtonEmphasisemphasis)"
            + "=>DialogHelper.ShowConfirmAction(message,title,confirmLabel,emphasis==mbi.window.core.ButtonEmphasis.Destructive);";

        private static string Helper() =>
            SourceTextGuard.Dense(SourceTextGuard.ReadScrubbed("mbiXaddin", "Infrastructure", "UI", "DialogHelper.cs"));

        private static string Adapter() =>
            SourceTextGuard.Dense(SourceTextGuard.ReadScrubbed("mbiXaddin", "PlatformBridge", "ModuleHostAdapter.cs"));

        private static int Count(string text, string part)
        {
            int count = 0;
            for (int at = text.IndexOf(part, StringComparison.Ordinal); at >= 0;
                 at = text.IndexOf(part, at + part.Length, StringComparison.Ordinal))
                count++;
            return count;
        }

        private static string Mutated(string text, string from, string to)
        {
            Assert.Equal(1, Count(text, from));
            return text.Replace(from, to);
        }

        private static void AssertHelper(string helper)
        {
            string render = SourceTextGuard.Body(helper, RenderSignature);
            Assert.Equal(1, Count(render, RenderFallBack));
            Assert.EndsWith(RenderTail, render, StringComparison.Ordinal);
            Assert.Equal(ShowModernBody, SourceTextGuard.Body(helper, ShowModernSignature));

            string confirm = SourceTextGuard.Body(helper, ConfirmSignature);
            Assert.StartsWith("{ModuleSession.CheckCardLabelWords(confirmLabel);", confirm, StringComparison.Ordinal);
            Assert.Equal(2, Count(confirm, "RenderConfirm(message??,title??,confirmLabel,destructive)"));

            string renderConfirm = SourceTextGuard.Body(helper, RenderConfirmSignature);
            Assert.Equal(1, Count(renderConfirm, CheckAtTheOwnersDpi));
            Assert.Equal(1, Count(renderConfirm, ModernConfirm));
            Assert.EndsWith(ChainTail, renderConfirm, StringComparison.Ordinal);
        }

        [Fact]
        public void DialogHelper_falls_to_Windows_box_on_None_and_passes_the_confirm_s_check_and_flag()
        {
            AssertHelper(Helper());
        }

        [Fact]
        public void The_adapter_passes_a_destructive_emphasis_to_the_confirm()
        {
            Assert.Equal(1, Count(Adapter(), AdapterConfirm));
        }

        [Fact]
        public void SelfTestCatchesTheHelpersMutants()
        {
            string helper = Helper();
            var mutants = new[]
            {
                Mutated(helper, "if(answer!=DialogResult.None)returnanswer;", "returnanswer;"),
                Mutated(helper, "RenderConfirm(message??,title??,confirmLabel,destructive);}", "RenderConfirm(message??,title??,confirmLabel,false);}"),
                Mutated(helper, ModernConfirm, "returnModuleSession.ConfirmOnCard(owner,title,message,confirmLabel,false);"),
                Mutated(helper, CheckAtTheOwnersDpi, ""),
                Mutated(helper, ChainTail, "TraceSource));}"),
                Mutated(helper, "{ModuleSession.CheckCardLabelWords(confirmLabel);", "{"),
            };
            foreach (string mutant in mutants) Assert.ThrowsAny<XunitException>(() => AssertHelper(mutant));

            string adapter = Mutated(Adapter(), "confirmLabel,emphasis==mbi.window.core.ButtonEmphasis.Destructive)", "confirmLabel)");
            Assert.Equal(0, Count(adapter, AdapterConfirm));
        }
    }
}
