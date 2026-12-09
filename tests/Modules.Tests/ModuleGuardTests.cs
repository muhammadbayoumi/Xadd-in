using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using mbi.platform.modules;
using Xunit;

namespace Modules.Tests
{
    /// <summary>
    /// Ring 3 (design 2.6.1): every event handler in a module's controls runs its body through ModuleGuard. ModuleGuard
    /// logs a throw against the module and lets nothing out, because an exception that escapes a WinForms handler inside
    /// Excel can end Excel. Fire is the module's only "async void", so it must also catch a throw that comes after its
    /// first await. The Fire tests run it under <see cref="EscapeRecorder"/>, which would see such an exception.
    /// </summary>
    public class ModuleGuardTests
    {
        private static readonly TimeSpan Bound = TimeSpan.FromSeconds(10);

        /// <summary>Starts work under the recorder, as an event handler starts on Excel's context, and gives the context back.</summary>
        private static EscapeRecorder StartUnderRecorder(Action start)
        {
            var recorder = new EscapeRecorder();
            SynchronizationContext previous = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(recorder);
            try
            {
                start();
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previous);
            }

            return recorder;
        }

        private static async Task<IReadOnlyList<Exception>> EscapedOnceSettled(EscapeRecorder recorder)
        {
            Assert.Same(recorder.Settled, await Task.WhenAny(recorder.Settled, Task.Delay(Bound)));
            return recorder.Escaped;
        }

        [Fact]
        public void Run_runs_the_body_once_and_logs_nothing_when_it_succeeds()
        {
            var log = new RecordingLog();
            int runs = 0;

            ModuleGuard.Run(log, "grid edit", () => runs++);

            Assert.Equal(1, runs);
            Assert.Empty(log.Errors);
        }

        [Fact]
        public void Run_logs_a_throw_against_the_operation_and_lets_nothing_out()
        {
            var log = new RecordingLog();
            var thrown = new InvalidOperationException("handler");

            ModuleGuard.Run(log, "grid edit", () => throw thrown);

            var error = Assert.Single(log.Errors);
            Assert.Contains("grid edit", error.Message);
            Assert.Same(thrown, error.Exception);
        }

        [Fact]
        public void Run_with_a_log_that_throws_lets_nothing_out()
        {
            var log = new ThrowingLog();

            ModuleGuard.Run(log, "grid edit", () => throw new InvalidOperationException("handler"));

            Assert.True(log.FirstError.IsCompleted);
        }

        [Fact]
        public async Task Fire_logs_a_throw_before_the_first_await_at_once()
        {
            var log = new RecordingLog();
            var thrown = new InvalidOperationException("handler");

            EscapeRecorder recorder = StartUnderRecorder(() => ModuleGuard.Fire(log, "refresh", () => throw thrown));

            var error = Assert.Single(log.Errors);   // before Fire returned
            Assert.Contains("refresh", error.Message);
            Assert.Same(thrown, error.Exception);
            Assert.Empty(await EscapedOnceSettled(recorder));
        }

        [Fact]
        public async Task Fire_logs_a_throw_after_an_await_and_lets_nothing_out()
        {
            var log = new RecordingLog();
            var thrown = new InvalidOperationException("handler");

            EscapeRecorder recorder = StartUnderRecorder(() => ModuleGuard.Fire(log, "refresh", async () =>
            {
                await Task.Yield();
                throw thrown;
            }));

            Assert.Empty(await EscapedOnceSettled(recorder));
            var error = Assert.Single(log.Errors);
            Assert.Contains("refresh", error.Message);
            Assert.Same(thrown, error.Exception);
        }

        [Fact]
        public async Task Fire_runs_the_body_to_its_end_and_logs_nothing_when_it_succeeds()
        {
            var log = new RecordingLog();
            bool finished = false;

            EscapeRecorder recorder = StartUnderRecorder(() => ModuleGuard.Fire(log, "refresh", async () =>
            {
                await Task.Yield();
                finished = true;
            }));

            Assert.Empty(await EscapedOnceSettled(recorder));
            Assert.True(finished);
            Assert.Empty(log.Errors);
        }

        // The handlers above throw InvalidOperationException, so a catch narrowed to that type would pass them all. Here the
        // body, and then the log, throw an exception of either type, and nothing gets out for both.
        [Theory]
        [InlineData(typeof(InvalidOperationException))]
        [InlineData(typeof(UnforeseenException))]
        public async Task Run_and_Fire_hold_whatever_the_type_of_the_exception(Type exceptionType)
        {
            Func<string, Exception> fault = message => (Exception)Activator.CreateInstance(exceptionType, message);
            var log = new RecordingLog();

            ModuleGuard.Run(log, "grid edit", () => throw fault("run"));
            EscapeRecorder atOnce = StartUnderRecorder(() => ModuleGuard.Fire(log, "refresh", () => throw fault("fire, at once")));
            EscapeRecorder afterAnAwait = StartUnderRecorder(() => ModuleGuard.Fire(log, "refresh", async () =>
            {
                await Task.Yield();
                throw fault("fire, after an await");
            }));

            Assert.Empty(await EscapedOnceSettled(atOnce));
            Assert.Empty(await EscapedOnceSettled(afterAnAwait));
            Assert.Equal(new[] { "run", "fire, at once", "fire, after an await" }, log.Errors.Select(error => error.Exception.Message));
            Assert.All(log.Errors, error => Assert.IsType(exceptionType, error.Exception));

            var throwingLog = new ThrowingLog(() => fault("log"));
            ModuleGuard.Run(throwingLog, "grid edit", () => throw fault("run"));
            Assert.True(throwingLog.FirstError.IsCompleted);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task Fire_with_a_log_that_throws_lets_nothing_out(bool afterAnAwait)
        {
            var log = new ThrowingLog();
            Func<Task> body = async () =>
            {
                if (afterAnAwait) await Task.Yield();
                throw new InvalidOperationException("handler");
            };

            EscapeRecorder recorder = StartUnderRecorder(() => ModuleGuard.Fire(log, "refresh", body));

            Assert.Empty(await EscapedOnceSettled(recorder));
            Assert.True(log.FirstError.IsCompleted);
        }

        [Fact]
        public async Task A_missing_body_is_logged_and_lets_nothing_out()
        {
            var log = new RecordingLog();

            ModuleGuard.Run(log, "grid edit", null);
            EscapeRecorder recorder = StartUnderRecorder(() => ModuleGuard.Fire(log, "refresh", null));

            Assert.Empty(await EscapedOnceSettled(recorder));
            Assert.Equal(2, log.Errors.Count);
            Assert.All(log.Errors, error => Assert.IsType<ArgumentNullException>(error.Exception));
        }

        [Fact]
        public async Task A_missing_log_lets_nothing_out()
        {
            ModuleGuard.Run(null, "grid edit", () => throw new InvalidOperationException("handler"));
            EscapeRecorder recorder = StartUnderRecorder(
                () => ModuleGuard.Fire(null, "refresh", () => throw new InvalidOperationException("handler")));

            Assert.Empty(await EscapedOnceSettled(recorder));
        }

        [Fact]
        public async Task The_recorder_keeps_an_exception_that_leaves_an_async_void()
        {
            // The recorder's own test: without it, an empty Escaped list could mean the recorder sees nothing.
            EscapeRecorder recorder = StartUnderRecorder(Escape);

            Assert.Equal("escaped", Assert.Single(await EscapedOnceSettled(recorder)).Message);

            async void Escape()
            {
                await Task.Yield();
                throw new InvalidOperationException("escaped");
            }
        }
    }

    /// <summary>
    /// Stands in for Excel's WinForms context in the Fire tests. An exception that leaves an async void method is posted
    /// to the context the method started on; on Excel's context it would end Excel. xUnit's context drops it in a test
    /// that returns a Task, so without this a test of Fire would pass whether or not Fire caught it. This context runs
    /// posted work on the thread pool, keeps every exception that work throws, and settles once the async void method
    /// has finished and all the work it posted has run.
    /// </summary>
    public sealed class EscapeRecorder : SynchronizationContext
    {
        private readonly object _gate = new object();
        private readonly List<Exception> _escaped = new List<Exception>();
        private readonly TaskCompletionSource<bool> _settled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _busy;

        /// <summary>Completes once no async void method and no posted work of this context is left running.</summary>
        public Task Settled => _settled.Task;

        public IReadOnlyList<Exception> Escaped { get { lock (_gate) return _escaped.ToArray(); } }

        public override void OperationStarted() => Interlocked.Increment(ref _busy);

        public override void OperationCompleted() => Release();

        public override void Post(SendOrPostCallback d, object state)
        {
            Interlocked.Increment(ref _busy);
            ThreadPool.QueueUserWorkItem(_ =>
            {
                SynchronizationContext previous = Current;
                SetSynchronizationContext(this);
                try
                {
                    d(state);
                }
                catch (Exception exception)
                {
                    lock (_gate) _escaped.Add(exception);
                }
                finally
                {
                    SetSynchronizationContext(previous);
                    Release();
                }
            });
        }

        public override void Send(SendOrPostCallback d, object state) => throw new NotSupportedException();

        public override SynchronizationContext CreateCopy() => this;

        private void Release()
        {
            if (Interlocked.Decrement(ref _busy) == 0) _settled.TrySetResult(true);
        }
    }
}
