using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Xunit.Abstractions;
using Xunit.Sdk;

namespace mbi.testing
{
    /// <summary>
    /// xunit's own framework, with one change: on a desktop <see cref="HiddenDesktop.Refusal(string)"/> refuses, no test
    /// of the assembly runs. Each is reported failed with the refusal, before any test class, fixture or window is made,
    /// so a plain <c>dotnet test</c> on the owner's desktop fails fast instead of opening windows there (#1316).
    /// A WinForms test project declares it in its csproj (an AssemblyAttribute of Xunit.TestFrameworkAttribute).
    /// </summary>
    public sealed class HiddenDesktopFramework : XunitTestFramework
    {
        public HiddenDesktopFramework(IMessageSink messageSink) : base(messageSink) { }

        protected override ITestFrameworkExecutor CreateExecutor(AssemblyName assemblyName)
        {
            return new Executor(assemblyName, SourceInformationProvider, DiagnosticMessageSink);
        }

        private sealed class Executor : XunitTestFrameworkExecutor
        {
            public Executor(AssemblyName assemblyName, ISourceInformationProvider sourceInformationProvider, IMessageSink diagnosticMessageSink)
                : base(assemblyName, sourceInformationProvider, diagnosticMessageSink) { }

            protected override async void RunTestCases(IEnumerable<IXunitTestCase> testCases, IMessageSink executionMessageSink, ITestFrameworkExecutionOptions executionOptions)
            {
                using (var runner = new Runner(TestAssembly, testCases, DiagnosticMessageSink, executionMessageSink, executionOptions))
                    await runner.RunAsync();
            }
        }

        private sealed class Runner : XunitTestAssemblyRunner
        {
            private string _refusal;

            public Runner(ITestAssembly testAssembly, IEnumerable<IXunitTestCase> testCases, IMessageSink diagnosticMessageSink, IMessageSink executionMessageSink, ITestFrameworkExecutionOptions executionOptions)
                : base(testAssembly, testCases, diagnosticMessageSink, executionMessageSink, executionOptions) { }

            protected override Task AfterTestAssemblyStartingAsync()
            {
                // Read once, on the thread that starts the run: the test threads open their windows on its desktop.
                _refusal = HiddenDesktop.Refusal("UI tests of " + TestAssembly.Assembly.Name.Split(',')[0]);
                return base.AfterTestAssemblyStartingAsync();
            }

            protected override Task<RunSummary> RunTestCollectionAsync(IMessageBus messageBus, ITestCollection testCollection, IEnumerable<IXunitTestCase> testCases, CancellationTokenSource cancellationTokenSource)
            {
                if (_refusal == null)
                    return base.RunTestCollectionAsync(messageBus, testCollection, testCases, cancellationTokenSource);

                var refused = new InvalidOperationException(_refusal);
                var summary = new RunSummary();
                foreach (IXunitTestCase testCase in testCases)
                {
                    var test = new XunitTest(testCase, testCase.DisplayName);
                    messageBus.QueueMessage(new TestCaseStarting(testCase));
                    messageBus.QueueMessage(new TestStarting(test));
                    messageBus.QueueMessage(new TestFailed(test, 0m, string.Empty, refused));
                    messageBus.QueueMessage(new TestFinished(test, 0m, string.Empty));
                    messageBus.QueueMessage(new TestCaseFinished(testCase, 0m, 1, 1, 0));
                    summary.Total++;
                    summary.Failed++;
                }
                return Task.FromResult(summary);
            }
        }
    }
}
