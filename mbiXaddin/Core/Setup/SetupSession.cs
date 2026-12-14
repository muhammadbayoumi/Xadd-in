/* ========================================================================================================
 * FILE: SetupSession.cs
 * NAMESPACE: mbiXaddin.Core.Setup
 * --------------------------------------------------------------------------------------------------------
 * The decisions the first-run setup coordinator applies, pure so they are proven without Office.
 *
 * THE PROBLEM. The coordinator's header said it decided nothing, while "has this step arrived", "is setup
 * finished", the bar, what a watchdog tick does, what a Retry runs, when a returning connection retries by
 * itself, and what counts as progress all lived inline in Infrastructure/Setup/FirstRunSetupCoordinator.cs,
 * a file no test project compiles (merge gate on #79, should fix). "Finished" was even defined there a second
 * time, as icons && metadata && data, beside SetupRequirements.Required - so a fourth required step would
 * have been ignored, and the bar's fixed table would have thrown on every tick.
 *
 * THE SHAPE. The coordinator gathers one SetupObservation from the add-in's state (primitives only), asks
 * SetupProgress what it means, and applies SetupSession's answers. Every per-step rule is a switch with no
 * default answer, and SetupSessionTests walks every SetupStep through them, so a step added without a rule
 * fails a test instead of wedging setup in the field.
 *
 * References only System, FirstRunSetup.cs, ConnectivityStatus and IconSyncStatus, so it links into UI.Tests.
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace mbiXaddin.Core.Setup
{
    /// <summary>
    /// What the coordinator saw in one look at the add-in. Primitives only: AddinState, IconService and
    /// SyncManager are not linkable, and the decisions below must be.
    /// </summary>
    public sealed class SetupObservation
    {
        public SetupObservation(
            SetupRecord record, ConnectivityStatus connectivity,
            IconSyncStatus iconState, int iconsDone, int iconsTotal, int iconRetryable,
            int registeredTables,
            DataRunFacts data, int dataDone, int dataTotal, string dataState)
        {
            Record = record ?? SetupRecord.Missing;
            Connectivity = connectivity;
            IconState = iconState;
            IconsDone = iconsDone;
            IconsTotal = iconsTotal;
            IconRetryable = iconRetryable;
            RegisteredTables = registeredTables;
            Data = data;
            DataDone = dataDone;
            DataTotal = dataTotal;
            DataState = dataState;
        }

        /// <summary>Steps that arrived on an earlier start: the record keeps them across restarts.</summary>
        public SetupRecord Record { get; }

        public ConnectivityStatus Connectivity { get; }

        public IconSyncStatus IconState { get; }
        public int IconsDone { get; }
        public int IconsTotal { get; }

        /// <summary>Icon files the last sync failed on that a retry could fix (IconService.LastSyncRetryableFailures).</summary>
        public int IconRetryable { get; }

        /// <summary>Tables in the metadata registry.</summary>
        public int RegisteredTables { get; }

        /// <summary>The data lane's outcome, from a report of THIS attempt only (SetupStepRules.IsFromThisAttempt).</summary>
        public DataRunFacts Data { get; }
        public int DataDone { get; }
        public int DataTotal { get; }

        /// <summary>The data lane's status name, for the log line only.</summary>
        public string DataState { get; }

        /// <summary>The counters whose growth is "file progress" (ruling 3).</summary>
        public SetupCounters Counters => new SetupCounters(IconsDone, DataDone, RegisteredTables);
    }

    /// <summary>What one observation means: which steps arrived, the bar, and why setup could be stopping.</summary>
    public sealed class SetupProgress
    {
        private readonly SetupObservation _seen;

        private SetupProgress(SetupObservation seen) => _seen = seen;

        public static SetupProgress Of(SetupObservation observation)
            => new SetupProgress(observation ?? throw new ArgumentNullException(nameof(observation)));

        public SetupObservation Observation => _seen;

        /// <summary>
        /// A step arrived now, by its own rule, or on an earlier start. No default answer: a step without a rule
        /// throws here, and SetupSessionTests asks this of every SetupStep, so that cannot ship.
        /// </summary>
        public bool Arrived(SetupStep step)
        {
            if (_seen.Record.HasStep(step)) return true;

            switch (step)
            {
                case SetupStep.Icons: return SetupStepRules.IconsArrived(_seen.IconState, _seen.IconRetryable);
                case SetupStep.Metadata: return SetupStepRules.MetadataArrived(_seen.RegisteredTables);
                case SetupStep.Data: return SetupStepRules.DataArrived(_seen.Data);
                default: throw new ArgumentOutOfRangeException(nameof(step), step, "A setup step with no arrival rule.");
            }
        }

        /// <summary>One step's share of the bar. A step that has not arrived never reads 1.0.</summary>
        public double Fraction(SetupStep step)
        {
            bool arrived = Arrived(step);
            switch (step)
            {
                case SetupStep.Icons: return SetupProgressMath.Fraction(arrived, _seen.IconsDone, _seen.IconsTotal);
                case SetupStep.Metadata: return arrived ? 1.0 : 0.0;
                case SetupStep.Data: return SetupProgressMath.Fraction(arrived, _seen.DataDone, _seen.DataTotal);
                default: throw new ArgumentOutOfRangeException(nameof(step), step, "A setup step with no share of the bar.");
            }
        }

        /// <summary>Finished: the one definition (SetupRequirements.AllArrived), driven by the list.</summary>
        public bool AllArrived => SetupRequirements.AllArrived(Arrived);

        /// <summary>The bar across exactly the listed steps.</summary>
        public int Percent => SetupProgressMath.PercentAcross(Fraction);

        /// <summary>The steps not arrived yet, in the list's order.</summary>
        public IReadOnlyList<SetupStep> Missing => SetupRequirements.Required.Where(s => !Arrived(s)).ToList().AsReadOnly();

        /// <summary>The probe concluded Offline. Unknown and Checking are not proof of anything.</summary>
        public bool Offline => SetupConnectivity.IsProvenOffline(_seen.Connectivity);

        /// <summary>This attempt's data run was withheld for want of a licence verdict.</summary>
        public bool DataWithheld => _seen.Data.SyncWithheld;

        /// <summary>The log line: what is missing, and why it could be.</summary>
        public override string ToString()
            => $"icons {(Arrived(SetupStep.Icons) ? "arrived" : $"{_seen.IconsDone}/{_seen.IconsTotal} ({_seen.IconState}, retryable {_seen.IconRetryable})")}, " +
               $"metadata {(Arrived(SetupStep.Metadata) ? "arrived" : "missing")}, " +
               $"data {(Arrived(SetupStep.Data) ? "arrived" : $"{_seen.DataDone}/{_seen.DataTotal} ({_seen.DataState}, retryable {_seen.Data.RetryableFailures})")}" +
               (Offline ? ", offline" : string.Empty) + (DataWithheld ? ", licence not verified" : string.Empty);
    }

    /// <summary>The counters whose growth is progress the byte meter cannot see: a file, a table, a registry entry.</summary>
    public readonly struct SetupCounters : IEquatable<SetupCounters>
    {
        public SetupCounters(int iconsDone, int dataDone, int registeredTables)
        {
            IconsDone = iconsDone;
            DataDone = dataDone;
            RegisteredTables = registeredTables;
        }

        public int IconsDone { get; }
        public int DataDone { get; }
        public int RegisteredTables { get; }

        /// <summary>The highest of each counter: a lane that resets its counter does not lower what was reached.</summary>
        public SetupCounters HighWater(SetupCounters now)
            => new SetupCounters(Math.Max(IconsDone, now.IconsDone), Math.Max(DataDone, now.DataDone),
                Math.Max(RegisteredTables, now.RegisteredTables));

        public bool Equals(SetupCounters other)
            => IconsDone == other.IconsDone && DataDone == other.DataDone && RegisteredTables == other.RegisteredTables;

        public override bool Equals(object obj) => obj is SetupCounters other && Equals(other);

        public override int GetHashCode() => (IconsDone * 397 ^ DataDone) * 397 ^ RegisteredTables;

        public override string ToString() => $"icons {IconsDone}, data {DataDone}, tables {RegisteredTables}";
    }

    /// <summary>A download lane a Retry can run.</summary>
    public enum SetupLane
    {
        /// <summary>IconService: the manifest and every file it names.</summary>
        Icons,

        /// <summary>SyncManager: live metadata, then every source the plan and region allow.</summary>
        Data
    }

    public enum SetupTickAction { KeepRunning, Succeed, Fail }

    /// <summary>What one look at the facts decides.</summary>
    public readonly struct SetupTick
    {
        private SetupTick(SetupTickAction action, SetupFailureCause cause, int percent)
        {
            Action = action;
            Cause = cause;
            Percent = percent;
        }

        public SetupTickAction Action { get; }

        /// <summary>Why, when <see cref="Action"/> is Fail.</summary>
        public SetupFailureCause Cause { get; }

        /// <summary>The bar to show, when <see cref="Action"/> is KeepRunning.</summary>
        public int Percent { get; }

        public static SetupTick KeepRunning(int percent) => new SetupTick(SetupTickAction.KeepRunning, SetupFailureCause.None, percent);
        public static SetupTick Succeed() => new SetupTick(SetupTickAction.Succeed, SetupFailureCause.None, 100);
        public static SetupTick Fail(SetupFailureCause cause) => new SetupTick(SetupTickAction.Fail, cause, 0);
    }

    /// <summary>What the boot reaching its download lanes means for the session.</summary>
    public enum SetupBeginAction
    {
        /// <summary>Setup already finished: the lanes are an ordinary start's.</summary>
        Ignore,

        /// <summary>The wait already ended (the ceiling, before the boot got here): watch the lanes as a new attempt.</summary>
        StartFreshAttempt,

        /// <summary>The attempt is running: from here the no-progress limit applies as well as the ceiling.</summary>
        StartNoProgressLimit
    }

    /// <summary>What the boot's download lanes get once the attempt watching them has stopped.</summary>
    public enum SetupStoppedLanes
    {
        /// <summary>The watchdog stopped a failing attempt, or Excel is closing: cancel them.</summary>
        Cancel,

        /// <summary>Setup succeeded and no longer needs them: the rest get the fixed bound an ordinary start uses.</summary>
        FinishWithinTheOrdinaryBound
    }

    public static class SetupSession
    {
        /// <summary>
        /// How long a Retry lets the boot's cancelled lanes finish unwinding before it asks the same services again:
        /// SyncManager is single-flight, and a run still unwinding would turn the retry away. It is spent before the
        /// downloads start, so only the ceiling applies to it.
        /// </summary>
        public static readonly TimeSpan PreviousLanesGrace = TimeSpan.FromSeconds(5);

        /// <summary>Which lane brings a step. No default answer, for the same reason as SetupProgress.Arrived.</summary>
        public static SetupLane LaneOf(SetupStep step)
        {
            switch (step)
            {
                case SetupStep.Icons: return SetupLane.Icons;
                case SetupStep.Metadata: return SetupLane.Data;   // the data lane fetches live metadata first
                case SetupStep.Data: return SetupLane.Data;
                default: throw new ArgumentOutOfRangeException(nameof(step), step, "A setup step with no lane.");
            }
        }

        /// <summary>What a Retry runs: the lane of every step that has not arrived, each lane once.</summary>
        public static IReadOnlyList<SetupLane> RetryLanes(SetupProgress progress)
        {
            if (progress == null) throw new ArgumentNullException(nameof(progress));
            return progress.Missing.Select(LaneOf).Distinct().OrderBy(l => l).ToList().AsReadOnly();
        }

        /// <summary>
        /// One tick of the watchdog. Everything arrived wins, even on the tick the ceiling is crossed; a stopped
        /// watchdog fails with the most actionable cause; otherwise the attempt runs on and the bar only moves
        /// forward within it.
        /// </summary>
        /// <param name="shownPercent">The bar the ribbon is showing for this attempt.</param>
        public static SetupTick OnTick(SetupProgress progress, SetupWatchdogVerdict verdict, int shownPercent)
        {
            if (progress == null) throw new ArgumentNullException(nameof(progress));
            if (progress.AllArrived) return SetupTick.Succeed();
            if (verdict != SetupWatchdogVerdict.KeepWaiting)
                return SetupTick.Fail(SetupStepRules.CauseOf(progress.Offline, verdict, progress.DataWithheld));
            return SetupTick.KeepRunning(SetupProgressMath.Monotonic(shownPercent, progress.Percent));
        }

        /// <summary>This attempt's lanes all finished: whatever has not arrived now, will not.</summary>
        public static SetupTick OnLanesFinished(SetupProgress progress)
        {
            if (progress == null) throw new ArgumentNullException(nameof(progress));
            return progress.AllArrived
                ? SetupTick.Succeed()
                : SetupTick.Fail(SetupStepRules.CauseOf(progress.Offline, SetupWatchdogVerdict.KeepWaiting, progress.DataWithheld));
        }

        public static SetupBeginAction OnBegin(SetupPhase phase)
        {
            if (phase == SetupPhase.Succeeded) return SetupBeginAction.Ignore;
            if (phase == SetupPhase.Failed) return SetupBeginAction.StartFreshAttempt;
            return SetupBeginAction.StartNoProgressLimit;
        }

        /// <summary>
        /// The attempt the boot's lanes ran under has stopped. Only a success leaves them to finish, within the bound
        /// an ordinary start uses; a failure, or Excel closing while the attempt still ran, cancels them. No default
        /// answer: a phase added later must decide.
        /// </summary>
        public static SetupStoppedLanes LanesAfterStop(SetupPhase phase)
        {
            switch (phase)
            {
                case SetupPhase.Succeeded: return SetupStoppedLanes.FinishWithinTheOrdinaryBound;
                case SetupPhase.Failed: return SetupStoppedLanes.Cancel;
                case SetupPhase.Running: return SetupStoppedLanes.Cancel;     // stopped with no outcome: Excel is closing
                case SetupPhase.NotNeeded: return SetupStoppedLanes.Cancel;   // likewise; no attempt was watching them
                default: throw new ArgumentOutOfRangeException(nameof(phase), phase, "A setup phase with no answer for the boot's lanes.");
            }
        }

        /// <summary>
        /// The boot or a Retry has no confirmed connection to download on, after waiting for the probe's verdict:
        /// stop, and tell the user what to fix. A probe still unfinished counts too - it has had VerdictWait, the
        /// limit setup uses for "the connection has given out".
        /// </summary>
        public static SetupTick OnNoConfirmedConnection() => SetupTick.Fail(SetupFailureCause.Offline);

        /// <summary>
        /// The bar an attempt opens at: each step the record already holds, counted whole, and nothing from the live
        /// counters, which still describe the attempt before. Within the attempt the bar only moves forward
        /// (SetupProgressMath.Monotonic), so this is its floor.
        /// </summary>
        public static int OpeningPercent(SetupRecord record)
        {
            var held = record ?? SetupRecord.Missing;
            return SetupProgressMath.PercentAcross(s => held.HasStep(s) ? 1.0 : 0.0);
        }

        /// <summary>Retry moves on from a failure only (ruling 1); while running, the button is disabled anyway.</summary>
        public static bool CanRetry(SetupPhase phase) => phase == SetupPhase.Failed;

        /// <summary>A failed setup retries by itself when the connection is confirmed again: the transition, not the state.</summary>
        public static bool ShouldAutoRetry(ConnectivityStatus before, ConnectivityStatus now, SetupPhase phase)
            => now == ConnectivityStatus.Online && before != ConnectivityStatus.Online && CanRetry(phase);

        /// <summary>
        /// The record with every step that has arrived. Returns the SAME instance when nothing is new, which is
        /// how the coordinator knows not to write the file or reset the no-progress clock.
        /// </summary>
        public static SetupRecord WithArrivals(SetupRecord record, SetupProgress progress)
        {
            if (progress == null) throw new ArgumentNullException(nameof(progress));
            var result = record ?? SetupRecord.Missing;
            foreach (var step in SetupRequirements.Required)
                if (progress.Arrived(step)) result = result.WithStep(step);
            return result;
        }

        /// <summary>Write the record when a step was newly recorded, unless setup is already complete.</summary>
        public static bool ShouldPersist(SetupRecord before, SetupRecord after)
            => after != null && !ReferenceEquals(before, after) && after.State != SetupRecordState.Complete;

        /// <summary>
        /// "File progress" for the watchdog (ruling 3, beside the byte meter): a counter past its high-water mark,
        /// or a step newly recorded. A counter that went down is a lane resetting, not progress.
        /// </summary>
        public static bool Moved(SetupCounters highWater, SetupCounters now, bool recordChanged)
            => now.IconsDone > highWater.IconsDone
               || now.DataDone > highWater.DataDone
               || now.RegisteredTables > highWater.RegisteredTables
               || recordChanged;
    }

    /// <summary>
    /// The connection rule Retry and the first-run boot share (#66; the owner's ruling of 2026-12-03). The download
    /// services skip their work unless the state is Online - IconService and SyncManager each check IsOnline - so
    /// a download started on an unfinished probe downloads nothing. Setup therefore waits for the probe's verdict,
    /// bounded, and starts the downloads only on Online.
    /// </summary>
    public static class SetupConnectivity
    {
        /// <summary>
        /// How long setup waits for the probe's verdict. The probe's decisive request is allowed 12 s
        /// (NetworkMonitor.ProbeTimeout), so the boot's 10 s gate declared slow but working connections offline
        /// (#66). This is the limit setup already uses for "the connection has given out".
        /// </summary>
        public static readonly TimeSpan VerdictWait = SetupWatchdog.NoProgressLimit;

        /// <summary>The probe concluded Offline: someone looked, and there was nothing there.</summary>
        public static bool IsProvenOffline(ConnectivityStatus status) => status == ConnectivityStatus.Offline;

        /// <summary>The download services work only on a confirmed connection.</summary>
        public static bool CanDownload(ConnectivityStatus status) => status == ConnectivityStatus.Online;

        /// <summary>Anything short of a confirmed connection is worth asking the probe about before downloading.</summary>
        public static bool ShouldProbeFirst(ConnectivityStatus status) => !CanDownload(status);

        /// <summary>
        /// How long the boot waits for the probe before it decides whether the cloud lanes can run. A first run has
        /// nothing local to run on, so it waits for the verdict - joining the probe already running - instead of the
        /// boot's gate, which ended before the probe's own 12 s limit (#66; the owner's ruling of 2026-12-03). An
        /// ordinary boot keeps its gate and runs on its cache meanwhile; #66 stays open for it.
        /// </summary>
        public static TimeSpan BootProbeWait(bool firstRun, TimeSpan ordinaryBootWait) => firstRun ? VerdictWait : ordinaryBootWait;

        /// <summary>
        /// What the boot logs when a first run cannot start its downloads. <paramref name="waited"/> is how long the boot
        /// actually waited for the probe, measured: that wait ends as soon as the probe does, often well inside
        /// <see cref="VerdictWait"/>, so the configured wait is not the time waited (#194, item 4). Null when no probe ran.
        /// </summary>
        public static string FirstRunNoConnectionLine(ConnectivityStatus status, TimeSpan? waited)
        {
            if (IsProvenOffline(status))
                return "System is Offline on a first run — setup cannot download anything until the network returns.";

            string after = waited.HasValue
                ? " after " + waited.Value.TotalSeconds.ToString("F1", CultureInfo.InvariantCulture) + "s"
                : "";
            return "No connection confirmed" + after + " on a first run — setup cannot download anything until one is.";
        }
    }

    /// <summary>What one finished check of a failed setup leads to (SetupRecheck.After).</summary>
    public enum SetupRecheckAction
    {
        /// <summary>No answer: check again after the next wait.</summary>
        CheckAgain,

        /// <summary>An answer after a check that had none: the connection came back, so setup retries by itself.</summary>
        Retry,

        /// <summary>An answer at the first check: the connection works, so its return is not what setup is missing.</summary>
        Stop
    }

    /// <summary>
    /// The checks a failed setup runs by itself, so that a connection which comes back without a Windows network event
    /// still retries it (#194 item 2; the owner's decision of 2026-12-07). Each check is the existing probe, run quietly;
    /// the waits between checks grow, and the checks end as soon as one answers.
    /// </summary>
    public static class SetupRecheck
    {
        private static readonly TimeSpan[] GrowingWaits =
        {
            TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(2),
            TimeSpan.FromMinutes(4), TimeSpan.FromMinutes(8)
        };

        /// <summary>The wait before every check after the growing ones.</summary>
        public static readonly TimeSpan LongestWait = TimeSpan.FromMinutes(10);

        /// <summary>How long to wait before the next check, given how many checks this failure has already run.</summary>
        public static TimeSpan WaitBefore(int checksRun)
            => checksRun <= 0 ? GrowingWaits[0]
             : checksRun < GrowingWaits.Length ? GrowingWaits[checksRun]
             : LongestWait;

        /// <summary>What a finished check means. <paramref name="anEarlierCheckFailed"/>: a check of this failure had no answer.</summary>
        public static SetupRecheckAction After(bool answered, bool anEarlierCheckFailed)
            => !answered ? SetupRecheckAction.CheckAgain
             : anEarlierCheckFailed ? SetupRecheckAction.Retry
             : SetupRecheckAction.Stop;
    }

    /// <summary>What a finished boot says about itself: one decision for its log line, Boot.Phase and the startup event.</summary>
    public enum StartupOutcome
    {
        /// <summary>The pipeline ran and nothing holds the ribbon back.</summary>
        Ready,

        /// <summary>A first run whose setup has not finished: the setup group holds the ribbon back.</summary>
        SetupPending,

        /// <summary>The pipeline failed on an ordinary start: the add-in runs on whatever is local.</summary>
        Degraded
    }

    public static class StartupOutcomes
    {
        /// <summary>
        /// One decision (#68; the owner's ruling of 2026-12-03). FinalizeStartup used to decide twice: its log said
        /// a first run without its data was not operational, while Boot.Phase and the startup event, both keyed on
        /// the pipeline alone, called the same boot a success. An unfinished setup is named first: it is what the
        /// user sees - the setup group and its Retry - whether or not the pipeline itself failed.
        /// </summary>
        public static StartupOutcome Of(bool pipelineOk, bool setupFinished)
            => !setupFinished ? StartupOutcome.SetupPending
             : pipelineOk ? StartupOutcome.Ready
             : StartupOutcome.Degraded;

        /// <summary>The detail Addin_Startup_Complete carries: "Success" only for a ready add-in, the outcome's name otherwise.</summary>
        public static string TelemetryDetail(StartupOutcome outcome)
            => outcome == StartupOutcome.Ready ? "Success" : outcome.ToString();
    }
}
