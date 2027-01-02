using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Xunit.Sdk;

namespace Sync.Tests
{
    /// <summary>
    /// Guard G1d (design 2.4.2 rules L5 and L7, 2.6.2): the module wiring that no test compiles is held as written.
    /// <c>ModuleSession</c> records each press before it opens the module, and calls <c>ModuleBridge</c> only to
    /// open a module and, when one was pressed, to stop them all. <c>ModuleBridge</c> gives each adapter the start-up
    /// UI context and the service map, and publishes the runtime's own retry state. The adapter's failure report
    /// logs under the host's source and asks for the next dialog with the runtime's retry state (#354, finding S4).
    /// </summary>
    public class ModuleBridgeWiringGuardTests
    {
        private const string OpenSignature =
            "publicstaticTask<bool>OpenAsync(stringmoduleId,stringcommandId,IntPtrownerWindow)";

        private const string OpenTail =
            "Activations.Record(moduleId);returnModuleBridge.OpenAsync(moduleId,commandId,ownerWindow);}";

        private const string ShutdownSignature = "publicstaticvoidShutdownIfActivated(stringreasonCode=null)";

        private const string ShutdownBody =
            "{if(!Activations.HasActivations)return;"
            + "ModuleBridge.ShutdownAll(ModuleActivations.ShutdownReason(reasonCode));}";

        // #995 part 2a: the dialog family reaches the mbi window's card through the session (DialogHelper may not name a
        // bridge type, G1c): each call records that the platform is loaded for dialogs (the start-up audit expects it),
        // then hands over to the bridge with its arguments as given.
        private static readonly (string Signature, string Body)[] SessionCards =
        {
            ("publicstaticDialogResultShowCard(IWin32Windowowner,stringtitle,stringmessage,MessageBoxButtonsbuttons)",
                "{PlatformLoadedForDialogs=true;returnModuleBridge.ShowCard(owner,title,message,buttons);}"),
            ("publicstaticboolConfirmOnCard(IWin32Windowowner,stringtitle,stringmessage,stringconfirmLabel,booldestructive)",
                "{PlatformLoadedForDialogs=true;returnModuleBridge.ConfirmOnCard(owner,title,message,confirmLabel,destructive);}"),
            ("publicstaticvoidCheckCardLabelWords(stringconfirmLabel)",
                "{PlatformLoadedForDialogs=true;ModuleBridge.CheckCardLabelWords(confirmLabel);}"),
            ("publicstaticvoidCheckCardLabelAt(stringconfirmLabel,IWin32Windowowner)",
                "{PlatformLoadedForDialogs=true;ModuleBridge.CheckCardLabelAt(confirmLabel,owner);}"),
        };

        // The bridge only dispatches: the decisions are CardAnswers' and the label's one decider is AlertCard's (#822).
        private static readonly string[] BridgeCards =
        {
            "[MethodImpl(MethodImplOptions.NoInlining)]publicstaticSystem.Windows.Forms.DialogResultShowCard("
                + "System.Windows.Forms.IWin32Windowowner,stringtitle,stringmessage,System.Windows.Forms.MessageBoxButtonsbuttons)"
                + "=>CardAnswers.Ask(buttons,action=>Card(owner,title,message,action,ButtonEmphasis.Primary));",
            "[MethodImpl(MethodImplOptions.NoInlining)]publicstaticboolConfirmOnCard("
                + "System.Windows.Forms.IWin32Windowowner,stringtitle,stringmessage,stringconfirmLabel,booldestructive)"
                + "=>CardAnswers.Confirm(destructive,emphasis=>Card(owner,title,message,confirmLabel,emphasis));",
            "[MethodImpl(MethodImplOptions.NoInlining)]publicstaticvoidCheckCardLabelWords(stringconfirmLabel)"
                + "=>AlertCard.CheckLabelWords(confirmLabel);",
            "[MethodImpl(MethodImplOptions.NoInlining)]publicstaticvoidCheckCardLabelAt(stringconfirmLabel,"
                + "System.Windows.Forms.IWin32Windowowner)=>AlertCard.CheckConfirmLabel(confirmLabel,DpiOf(owner));",
            "NativeDpiApi.Instance,title,message,actionLabel,emphasis,null);",
        };

        private const string BridgeOpen =
            "[MethodImpl(MethodImplOptions.NoInlining)]publicstaticasyncTask<bool>OpenAsync(";

        private const string BridgeShutdown =
            "[MethodImpl(MethodImplOptions.NoInlining)]publicstaticvoidShutdownAll(";

        // #2029: Excel's end closes the web window first, before the shell whose services that uses.
        private const string ShutdownClosesWebWindow = "WebWindowRun.Close();";

        // #2681: and then the one set of Excel's signals, which each window's workbooks hear.
        private const string ShutdownEndsSignals = "_shellServices?.EndSignals();";

        private const string AdapterArguments =
            "descriptor.Id,descriptor.DisplayName,logger,Bootstrapper.UiContext,Thread.CurrentThread.ManagedThreadId,"
            + "cts.Token,hostVersion,_services,Shell().ForModule(descriptor.Id,descriptor.DisplayName)";

        // H1 task 8 (#303): the press's workbook is read from the shell's anchor source before the module runs, and the
        // entry gets it with the active window's handle.
        private const string OpenSignatureInBridge =
            "publicstaticasyncTask<bool>OpenAsync(stringmoduleId,stringcommandId,IntPtrownerWindow)";

        private const string WorkbookStatement = "WorkbookRefworkbook=ActiveWorkbook(logger);";

        private const string ContextStatement = "varcontext=newEntryContext(commandId,workbook,ownerWindow);";

        private const string ActiveWorkbookSignature = "privatestaticWorkbookRefActiveWorkbook(ILoggerServicelogger)";

        private const string ActiveWorkbookRead = "{Shell();try{return_anchors.ForActiveWorkbook();}";

        // #643 gate, tests finding: only Excel's own refusals (a COM error, a released object) are logged and turned
        // into no workbook; anything else is a bug and reaches the runtime as the entry's failure.
        private const string ActiveWorkbookCatch = "catch(Exceptionex)when(exisCOMException||exisInvalidComObjectException){";

        private const string ActiveWorkbookTail = "returnnull;}}";

        private const string ShellSignature = "internalstaticShellHostShell()";

        private const string ShellKeepsAnchors = "_anchors=services.ExcelAnchors;";

        private const string ShutdownForgetsShell = "_shell=null;_anchors=null;";

        // B2 follows the licence (#922 gate): the shell hears every state change, and redraws only what changed.
        private const string ShellFollowsAccount = "IAddinStatestate=Resolve<IAddinState>();if(state!=null)state.Changed+=_=>_shell?.AccountChanged();return_shell;}";

        private const string ShutdownAllSignature = "publicstaticvoidShutdownAll(stringreasonCode)";

        private const string AdapterShell = "Shell=shell??thrownewArgumentNullException(nameof(shell));";

        private const string PublishSignature = "privatestaticvoidPublishStatus(stringmoduleId,ModuleRuntimeruntime)";

        private const string StatusStatement =
            "ModuleStatusupdated=ModuleRuntimeMap.Status(runtime.State,runtime.Failure,runtime.RetryPending,current);"
            + "state.SetModuleStatus(moduleId,updated);";

        private const string ReportSignature =
            "publicvoidReport(stringmoduleId,stringoperation,ModuleFailureReasonreason,Exceptionexception)";

        private const string NextStatement =
            "ModuleFailureDialogKinddialog=_dialogs.Next(operation,_runtime!=null&&_runtime.RetryPending);";

        private const string ReportLogTail = ",null,ModuleRuntimeMap.HostLogSource";

        private static string DenseSource(params string[] relativeParts)
            => SourceTextGuard.Dense(SourceTextGuard.ReadScrubbed(relativeParts));

        private static string Session() => DenseSource("mbiXaddin", "UI", "Modules", "ModuleSession.cs");

        private const string WebWindowSignature =
            "privatestaticvoidOpenWebWindow(IPagedProductproduct,IntPtrexcelWindow,IWorkbookTableStorestore,IResultSheetsresults,ILoggerServicelogger)";

        /// <summary>
        /// A product's button opens the web window through its module's host (#3210): a press that Excel did not answer fails, so that the runtime tells the user,
        /// and nothing else of the press reads or writes a workbook.
        /// </summary>
        private static void AssertWebPress(string bridge)
        {
            Assert.Contains("{typeof(IProductWindow),()=>productWindow},", bridge, StringComparison.Ordinal);
            Assert.Contains("publicvoidOpen(IPagedProductproduct,IntPtrfrom)=>OpenWebWindow(product,from,_store,_results,_logger);", bridge, StringComparison.Ordinal);
            Assert.Equal(
                "{if(excelWindow==IntPtr.Zero)thrownewInvalidOperationException();_anchors.ForActiveWorkbook();"
                + "if(!_accountFollowed){_accountFollowed=true;IAddinStatestate=Resolve<IAddinState>();if(state!=null)state.Changed+=_=>WebWindowRun.AccountChanged();}"
                + "WebWindowRun.Open(_shellServices,excelWindow,product,store,results,()=>ThemeSignals(logger));}",
                SourceTextGuard.Body(bridge, WebWindowSignature));
        }

        [Fact]
        public void AProductsButtonOpensTheWebWindowAndAPressThatExcelDoesNotAnswerFails()
        {
            string bridge = Bridge();
            AssertWebPress(bridge);

            var mutants = new[]
            {
                Mutated(bridge, "{typeof(IProductWindow),()=>productWindow},", ""),
                Mutated(bridge, "if(excelWindow==IntPtr.Zero)", ""),
                Mutated(bridge, "state.Changed+=_=>WebWindowRun.AccountChanged();", "{}"),
            };
            foreach (string mutant in mutants) Assert.ThrowsAny<XunitException>(() => AssertWebPress(mutant));
        }

        /// <summary>The window reads a typed or pasted number with Excel's own signs, which can differ from Windows' (#2076, #3217).</summary>
        [Fact]
        public void TheWebWindowReadsNumbersWithExcelsSigns()
        {
            string run = WebWindowSource();
            Assert.Contains("GetName().Version.ToString(),services.TableNumbers.Read(),font,", run, StringComparison.Ordinal);
            Assert.DoesNotContain("NumberFormatInfo", run, StringComparison.Ordinal);
            Assert.DoesNotContain("CurrentCulture", run, StringComparison.Ordinal);
        }

        private static string Bridge() => DenseSource("mbiXaddin", "PlatformBridge", "ModuleBridge.cs");

        private static string WebWindowSource() => DenseSource("mbiXaddin", "PlatformBridge", "WebWindowRun.cs");

        private static string Adapter() => DenseSource("mbiXaddin", "PlatformBridge", "ModuleHostAdapter.cs");

        /// <summary>The number of times <paramref name="part"/> occurs in <paramref name="text"/>.</summary>
        private static int Count(string text, string part)
        {
            int count = 0;
            for (int at = text.IndexOf(part, StringComparison.Ordinal); at >= 0;
                 at = text.IndexOf(part, at + part.Length, StringComparison.Ordinal))
            {
                count++;
            }

            return count;
        }

        /// <summary>
        /// The session records the press last before it opens the module, stops the modules only after one was pressed,
        /// with the reason ModuleActivations decides, and names ModuleBridge in those two calls and the card's three
        /// hand-overs only (rule L7; #995 part 2a).
        /// </summary>
        private static void AssertSession(string session)
        {
            Assert.EndsWith(OpenTail, SourceTextGuard.Body(session, OpenSignature), StringComparison.Ordinal);
            Assert.Equal(ShutdownBody, SourceTextGuard.Body(session, ShutdownSignature));
            foreach (var (signature, body) in SessionCards) Assert.Equal(body, SourceTextGuard.Body(session, signature));
            Assert.Equal(6, Count(session, "ModuleBridge."));
        }

        /// <summary>The card's entry points keep NoInlining, so mbi.platform loads only when a dialog runs, and only dispatch.</summary>
        private static void AssertBridgeCards(string bridge)
        {
            foreach (string card in BridgeCards) Assert.Equal(1, Count(bridge, card));
        }

        [Fact]
        public void TheCardsEntryPointsKeepNoInliningAndOnlyDispatch()
        {
            AssertBridgeCards(Bridge());
        }

        [Fact]
        public void SelfTestCatchesTheCardMutants()
        {
            string bridge = Bridge();
            var bridgeMutants = new[]
            {
                Mutated(bridge, "AlertCard.CheckConfirmLabel(confirmLabel,DpiOf(owner))", "AlertCard.CheckConfirmLabel(confirmLabel,DpiScale.Default)"),
                Mutated(bridge, "CardAnswers.Confirm(destructive,", "CardAnswers.Confirm(false,"),
                Mutated(bridge, "Card(owner,title,message,action,ButtonEmphasis.Primary)", "Card(owner,title,message,null,ButtonEmphasis.Primary)"),
                Mutated(bridge, "actionLabel,emphasis,null);", "actionLabel,ButtonEmphasis.Primary,null);"),
            };
            foreach (string mutant in bridgeMutants) Assert.ThrowsAny<XunitException>(() => AssertBridgeCards(mutant));

            string session = Session();
            var sessionMutants = new[]
            {
                Mutated(session, "{PlatformLoadedForDialogs=true;ModuleBridge.CheckCardLabelWords(confirmLabel);}", "{}"),
                Mutated(session, "ModuleBridge.ConfirmOnCard(owner,title,message,confirmLabel,destructive)",
                    "ModuleBridge.ConfirmOnCard(owner,title,message,confirmLabel,false)"),
                Mutated(session, "{PlatformLoadedForDialogs=true;returnModuleBridge.ShowCard(", "{returnModuleBridge.ShowCard("),
            };
            foreach (string mutant in sessionMutants) Assert.ThrowsAny<XunitException>(() => AssertSession(mutant));
        }

        /// <summary>
        /// The bridge's two entry points keep NoInlining, so mbi.platform loads only when one runs. Each adapter gets
        /// the start-up UI context and the service map, and the published status carries the runtime's own retry
        /// state.
        /// </summary>
        private static void AssertBridge(string bridge)
        {
            Assert.Contains(BridgeOpen, bridge, StringComparison.Ordinal);
            Assert.Contains(BridgeShutdown, bridge, StringComparison.Ordinal);

            List<string> adapters = SourceTextGuard.CallArguments(bridge, "newModuleHostAdapter(");
            Assert.Equal(new[] { AdapterArguments }, adapters);

            Assert.Contains(StatusStatement, SourceTextGuard.Body(bridge, PublishSignature), StringComparison.Ordinal);

            string shutdown = SourceTextGuard.Body(bridge, ShutdownAllSignature);
            int closes = shutdown.IndexOf(ShutdownClosesWebWindow, StringComparison.Ordinal);
            int signals = shutdown.IndexOf(ShutdownEndsSignals, StringComparison.Ordinal);
            Assert.True(closes >= 0 && closes < signals && signals < shutdown.IndexOf("_shell.Shutdown();", StringComparison.Ordinal),
                "Excel's end closes the web window, then Excel's signals, then the shell, which lets go of the held workbooks.");
        }

        // #2391, #2681: at Excel's end the window goes, then what was not saved is written down for the next start, and then the projects go and their copies' folder.
        private static readonly string[] WebWindowEnd = { "_shown?.Window.Close();", "Ended();", "KeepUnsaved();", "_projects.Dispose();", "_copies.Dispose();" };

        private static void AssertWebWindowEnd(string run)
        {
            string close = SourceTextGuard.Body(run, "publicstaticvoidClose()");
            Assert.StartsWith("{_ended=true;", close, StringComparison.Ordinal);
            int[] places = WebWindowEnd.Select(step => close.IndexOf(step, StringComparison.Ordinal)).ToArray();
            Assert.True(places[0] >= 0 && places.Zip(places.Skip(1), (before, after) => before < after).All(inOrder => inOrder),
                "Excel's end closes the web window, keeps the unsaved work, and then ends the projects and their copies.");
        }

        [Fact]
        public void Excels_end_closes_the_web_window_and_keeps_the_unsaved_work_before_the_projects_go()
        {
            string run = WebWindowSource();
            AssertWebWindowEnd(run);
            string close = SourceTextGuard.Body(run, "publicstaticvoidClose()");
            for (int i = 0; i < WebWindowEnd.Length; i++)
            {
                int step = i;
                Assert.ThrowsAny<XunitException>(() => AssertWebWindowEnd(Mutated(run, close, close.Replace(WebWindowEnd[step], ""))));
                if (step == 0) continue;
                string swapped = close.Replace(WebWindowEnd[step - 1], "@").Replace(WebWindowEnd[step], WebWindowEnd[step - 1]).Replace("@", WebWindowEnd[step]);
                Assert.ThrowsAny<XunitException>(() => AssertWebWindowEnd(Mutated(run, close, swapped)));
            }
        }

        // The window writes to no workbook by itself: a project does, through its open workbook or its file (#2681).
        private static void AssertSavesNothing(string source) =>
            Assert.All(new[] { "Save(", "SaveAs", "SaveAsync(", "SaveCopyAs" }, call => Assert.DoesNotContain(call, source, StringComparison.Ordinal));

        private const string WebWindowBooks = "_books=services.BooksOf(owner.Product.Format,store,results);";
        private const string WebWindowFollows = "_shown.Follow(newWindowProjects(_projects,project=>PagesOf(owner,project,web),_books.Books));";

        // #2681: the window shows real projects. Its list has the copies of unsaved work, and Excel's workbooks as Excel says they are.
        private static void AssertWebWindowFollows(string run)
        {
            AssertSavesNothing(run);
            Assert.Equal(1, Count(run, "newProjects("));
            Assert.Contains("ShellContextValidation.Debounce,_copies);", run, StringComparison.Ordinal);
            int books = run.IndexOf(WebWindowBooks, StringComparison.Ordinal), follows = run.IndexOf(WebWindowFollows, StringComparison.Ordinal);
            Assert.True(books >= 0 && follows > books, "The window follows its projects with Excel's workbooks.");
            // At the first press before the window opens, and at each one after it.
            Assert.True(run.IndexOf("_shown.Pressed();_shown.Open();", StringComparison.Ordinal) > follows, "The first press is told before the window opens.");
            Assert.Contains("else{_shown.Pressed();", run, StringComparison.Ordinal);
            Assert.Contains("_books?.Dispose();_books=null;", SourceTextGuard.Body(run, "privatestaticvoidEnded()"), StringComparison.Ordinal);
            Assert.Contains("_projects.KeepUnsavedAsync().Wait(", SourceTextGuard.Body(run, "privatestaticvoidKeepUnsaved()"), StringComparison.Ordinal);
        }

        [Fact]
        public void The_web_window_from_Excel_follows_the_projects_with_their_copies_and_Excels_workbooks()
        {
            string run = WebWindowSource();
            AssertWebWindowFollows(run);
            string[] mutants =
            {
                Mutated(run, "Debounce,_copies);", "Debounce);"),
                Mutated(run, ",_books.Books));", "));"),
                Mutated(run, "_shown.Pressed();_shown.Open();", "_shown.Open();"),
                Mutated(run, "else{_shown.Pressed();", "else{"),
                Mutated(run, "_books?.Dispose();", ""),
                Mutated(run, "_projects.KeepUnsavedAsync().Wait(", "Task.CompletedTask.Wait("),
                Mutated(run, "_ended=true;", "_ended=true;book.Save();"),
                Mutated(run, "_ended=true;", "_ended=true;_projects.SaveAsync(project);"),
            };
            foreach (string mutant in mutants) Assert.ThrowsAny<XunitException>(() => AssertWebWindowFollows(mutant));
        }

        // Excel hands over a workbook once for all who hear one event, so a second set of signals would let go of the first one's (#2623).
        [Fact]
        public void One_set_of_Excels_signals_is_made_for_every_window()
        {
            string services = DenseSource("mbiXaddin", "PlatformBridge", "ShellHostServices.cs");
            Assert.Contains("if(_signals==null)_signals=newExcelWorkbookSignals(_application(),ExcelAnchors,_logger);", services, StringComparison.Ordinal);
            Assert.Contains("internalvoidEndSignals(){_signals?.Dispose();_signals=null;}", services, StringComparison.Ordinal);
            Assert.Equal(1, new[] { services, Bridge(), WebWindowSource(), DenseSource("mbiXaddin", "PlatformBridge", "ExcelBooks.cs") }.Sum(source => Count(source, "newExcelWorkbookSignals(")));
        }

        /// <summary>
        /// H1 task 8: the press reads its workbook once, before the module loads, through the shell's anchor source (the
        /// one held-workbook table, #557), and the entry gets it. A workbook that cannot be read is logged and the module
        /// opens without one; only Excel's own refusals are caught (#643 gate). The anchors are the shell's, so they are
        /// kept with it and forgotten with it.
        /// </summary>
        private static void AssertPress(string bridge)
        {
            string open = SourceTextGuard.Body(bridge, OpenSignatureInBridge);
            Assert.Equal(1, Count(open, WorkbookStatement));
            int read = open.IndexOf(WorkbookStatement, StringComparison.Ordinal);
            int ready = open.IndexOf("entry.Runtime.EnsureReady(", StringComparison.Ordinal);
            Assert.True(read >= 0 && ready > read, "The press's workbook is read before the module loads.");
            Assert.Equal(1, Count(open, ContextStatement));
            Assert.Equal(1, Count(bridge, "newEntryContext("));

            string active = SourceTextGuard.Body(bridge, ActiveWorkbookSignature);
            Assert.StartsWith(ActiveWorkbookRead + ActiveWorkbookCatch, active, StringComparison.Ordinal);
            Assert.Equal(1, Count(active, "catch("));
            Assert.EndsWith(ActiveWorkbookTail, active, StringComparison.Ordinal);
            Assert.Contains(ShellKeepsAnchors, SourceTextGuard.Body(bridge, ShellSignature), StringComparison.Ordinal);
            Assert.Contains(ShutdownForgetsShell, SourceTextGuard.Body(bridge, ShutdownAllSignature), StringComparison.Ordinal);
        }

        /// <summary>The adapter refuses a missing shell and answers IModuleHost.Shell with the facade it was given.</summary>
        private static void AssertAdapterShell(string adapter)
        {
            Assert.Contains(AdapterShell, adapter, StringComparison.Ordinal);
            Assert.Contains("publicIShellShell{get;}", adapter, StringComparison.Ordinal);
        }

        [Fact]
        public void TheShellHearsEveryStateChangeSoTheAccountButtonFollowsTheLicence()
        {
            Assert.EndsWith(ShellFollowsAccount, SourceTextGuard.Body(Bridge(), ShellSignature), StringComparison.Ordinal);
        }

        [Fact]
        public void ThePressReadsItsWorkbookBeforeTheModuleLoadsAndTheEntryGetsIt()
        {
            AssertPress(Bridge());
        }

        [Fact]
        public void TheAdapterGivesTheModuleTheShellFacadeItWasGiven()
        {
            AssertAdapterShell(Adapter());
        }

        [Fact]
        public void SelfTestCatchesThePressMutants()
        {
            string bridge = Bridge();
            var mutants = new[]
            {
                Mutated(bridge, ContextStatement, "varcontext=newEntryContext(commandId,null,ownerWindow);"),
                Mutated(bridge, WorkbookStatement, "WorkbookRefworkbook=null;"),
                Mutated(bridge, "return_anchors.ForActiveWorkbook();", "returnnull;"),
                Mutated(bridge, ShellKeepsAnchors, ""),
                Mutated(bridge, ShutdownForgetsShell, "_shell=null;"),
                // The catch filter widened: every exception becomes no workbook.
                Mutated(bridge, "catch(Exceptionex)when(exisCOMException||exisInvalidComObjectException)", "catch(Exceptionex)"),
                Mutated(bridge, "exisCOMException||exisInvalidComObjectException", "exisCOMException||exisException"),
                // The catch filter narrowed: a released workbook object fails the press.
                Mutated(bridge, "||exisInvalidComObjectException", ""),
                Mutated(bridge, "exisCOMException||", ""),
                // The catch rethrows instead of opening without a workbook.
                Mutated(bridge, "SourceName);returnnull;}}", "SourceName);throw;}}"),
                // The read moved after the module loads.
                Mutated(bridge, WorkbookStatement + "ModuleEntryentry", "ModuleEntryentry")
                    .Replace("varcontext=newEntryContext(", WorkbookStatement + "varcontext=newEntryContext("),
            };

            foreach (string mutant in mutants)
            {
                Assert.ThrowsAny<XunitException>(() => AssertPress(mutant));
            }
        }

        [Fact]
        public void SelfTestCatchesTheAdapterShellMutants()
        {
            string adapter = Adapter();
            var mutants = new[]
            {
                Mutated(adapter, AdapterShell, "Shell=shell;"),
                Mutated(adapter, "publicIShellShell{get;}", "publicIShellShell=>null;"),
            };

            foreach (string mutant in mutants)
            {
                Assert.ThrowsAny<XunitException>(() => AssertAdapterShell(mutant));
            }
        }

        /// <summary>
        /// The report logs its first Error under the host's source with no exception, then asks for the next dialog
        /// with the runtime's retry state.
        /// </summary>
        private static void AssertAdapter(string adapter)
        {
            string report = SourceTextGuard.Body(adapter, ReportSignature);
            List<string> errors = SourceTextGuard.CallArguments(report, "_logger?.LogError(");
            Assert.NotEmpty(errors);
            Assert.EndsWith(ReportLogTail, errors[0], StringComparison.Ordinal);
            Assert.Contains(NextStatement, report, StringComparison.Ordinal);
        }

        /// <summary>
        /// The real text with <paramref name="from"/> replaced once; fails unless it occurs exactly once.
        /// </summary>
        private static string Mutated(string text, string from, string to)
        {
            Assert.Equal(1, Count(text, from));
            return text.Replace(from, to);
        }

        [Fact]
        public void ModuleSessionRecordsEachPressAndCallsTheBridgeOnlyToOpenAndToStopAfterAPress()
        {
            AssertSession(Session());
        }

        [Fact]
        public void ModuleBridgeGivesEachAdapterTheUiContextAndServicesAndPublishesTheRetryState()
        {
            AssertBridge(Bridge());
        }

        [Fact]
        public void TheAdaptersReportLogsUnderTheHostSourceAndAsksForTheNextDialogWithTheRetryState()
        {
            AssertAdapter(Adapter());
        }

        [Fact]
        public void SelfTestCatchesTheSessionsMutants()
        {
            string session = Session();
            var mutants = new[]
            {
                Mutated(session, "Activations.Record(moduleId);", ""),
                Mutated(session, "if(!Activations.HasActivations)return;", ""),
                Mutated(session, "ModuleActivations.ShutdownReason(reasonCode)", "reasonCode"),
                Mutated(session, "(stringreasonCode=null)", "(stringreasonCode=null,boolforce=false)"),
                Mutated(
                    session,
                    "returnModuleBridge.OpenAsync(",
                    "ModuleBridge.ShutdownAll(null);returnModuleBridge.OpenAsync("),
            };

            foreach (string mutant in mutants)
            {
                Assert.ThrowsAny<XunitException>(() => AssertSession(mutant));
            }
        }

        [Fact]
        public void SelfTestCatchesTheBridgesMutants()
        {
            string bridge = Bridge();
            var mutants = new[]
            {
                Mutated(bridge, "Bootstrapper.UiContext,", "null,"),
                Mutated(bridge, "hostVersion,_services,", "hostVersion,null,"),
                Mutated(bridge, "ForModule(descriptor.Id,descriptor.DisplayName)", "ForModule(descriptor.Id,descriptor.Id)"),
                Mutated(bridge, "runtime.Failure,runtime.RetryPending,current", "runtime.Failure,false,current"),
                Mutated(bridge, BridgeShutdown, "publicstaticvoidShutdownAll("),
                Mutated(bridge, ShutdownClosesWebWindow, ""),
                Mutated(bridge, ShutdownEndsSignals, ""),
                Mutated(Mutated(bridge, ShutdownEndsSignals, ""), "_shell.Shutdown();", "_shell.Shutdown();" + ShutdownEndsSignals),
            };

            foreach (string mutant in mutants)
            {
                Assert.ThrowsAny<XunitException>(() => AssertBridge(mutant));
            }
        }

        [Fact]
        public void SelfTestCatchesTheAdaptersMutants()
        {
            string adapter = Adapter();
            var mutants = new[]
            {
                Mutated(adapter, NextStatement, ""),
                Mutated(adapter, "_runtime!=null&&_runtime.RetryPending)", "_runtime!=null&&!_runtime.RetryPending)"),
                Mutated(
                    adapter,
                    ",null,ModuleRuntimeMap.HostLogSource);ModuleFailureDialogKind",
                    ",null,);ModuleFailureDialogKind"),
            };

            foreach (string mutant in mutants)
            {
                Assert.ThrowsAny<XunitException>(() => AssertAdapter(mutant));
            }
        }
    }
}
