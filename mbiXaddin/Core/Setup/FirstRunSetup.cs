/* ========================================================================================================
 * FILE: FirstRunSetup.cs
 * NAMESPACE: mbiXaddin.Core.Setup
 * --------------------------------------------------------------------------------------------------------
 * The decisions behind the first-run setup group (issue #30), pure so they are proven without Office.
 *
 * THE PROBLEM. A fresh install has nothing local: no icon set, no metadata, no data. The old first-run
 * presentation shrank the ribbon to the icon button and brought everything back after a fixed 30 s, or on
 * any terminal icon state including Error. On a weak connection that revealed a ribbon that could not
 * work, while the downloads were still running; the pipeline's 50 s timeout then cancelled them, reset
 * the icon lane to Idle, and the log said "fully operational".
 *
 * THE OWNER'S RULINGS (issue #30, 2026-11-29; review of 2026-12-01):
 *   1  Retry only: when setup cannot finish, the full ribbon stays hidden behind "Retry setup".
 *   2  Setup finished = everything the add-in must download has arrived — the explicit list below.
 *   2B Assets are not on that list until a feature reads them.
 *   3  Failure = progress that stopped: no byte or file progress for N seconds, under a ceiling.
 *   3A A defect on the server that no retry can fix does not hold setup; a network failure does.
 *   1A A setup record on disk, not the icon folder, says whether setup ever finished.
 *
 * Everything here references only System and IconSyncStatus, so it links into the net8 test projects.
 * The coordinator that applies it lives in Infrastructure/Setup/FirstRunSetupCoordinator.cs.
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace mbiXaddin.Core.Setup
{
    // ==============================================================================
    // The explicit list (ruling 2, with 2B).
    // ==============================================================================

    /// <summary>
    /// A download the add-in cannot work without. Append only: the record file stores these by name.
    /// </summary>
    public enum SetupStep
    {
        /// <summary>The icon set: manifest plus every file it names (IconService, boot lane C).</summary>
        Icons,

        /// <summary>The six system sheets that describe every table (MetadataOrchestrator, start of lane A).</summary>
        Metadata,

        /// <summary>Every source the user's plan and region allow (SyncManager ingest, rest of lane A).</summary>
        Data
    }

    /// <summary>
    /// What setup waits for, in one place, so "finished" has exactly one definition.
    ///
    /// <para>
    /// Not on the list, deliberately:
    ///   • Assets (ruling 2B). The asset manifest has no required/optional flag and nothing reads an
    ///     asset yet; its 2 MB file is the largest single download on a weak link. When a feature starts
    ///     reading assets, the manifest needs that flag and this list gains a step.
    ///   • The licence. It is a precondition, not a download: without a verdict the data lane withholds
    ///     ingestion, so the Data step cannot arrive and setup fails with its own cause.
    ///   • The update check. A required update outranks the setup message (ruling 4B) but is not
    ///     something setup waits for.
    /// </para>
    /// </summary>
    public static class SetupRequirements
    {
        public static IReadOnlyList<SetupStep> Required { get; } =
            Array.AsReadOnly(new[] { SetupStep.Icons, SetupStep.Metadata, SetupStep.Data });

        /// <summary>
        /// Finished: every listed step arrived. This is the one definition, driven by the list, so a step
        /// added to <see cref="Required"/> is waited for without anything else changing. A caller that named
        /// the steps itself - `icons && metadata && data` - would go on calling setup finished after the list
        /// grew, and a caller that indexed a fixed table by the list would throw. Both shapes were found at
        /// the top of the stack by the merge gate on #77.
        /// </summary>
        /// <param name="arrived">Whether one step has arrived. Asked once per listed step.</param>
        public static bool AllArrived(Func<SetupStep, bool> arrived)
        {
            if (arrived == null) throw new ArgumentNullException(nameof(arrived));
            return Required.All(arrived);
        }
    }

    // ==============================================================================
    // Phase, cause and snapshot.
    // ==============================================================================

    public enum SetupPhase
    {
        /// <summary>Setup finished on an earlier start, or this install predates the record.</summary>
        NotNeeded,

        /// <summary>The required downloads are running.</summary>
        Running,

        /// <summary>Progress stopped, or a required step could not arrive. Only Retry moves on (ruling 1).</summary>
        Failed,

        /// <summary>Every required step arrived. The group hides and the ribbon comes back.</summary>
        Succeeded
    }

    /// <summary>Why setup did not finish. Each has its own sentence in SetupCopy.</summary>
    public enum SetupFailureCause
    {
        None,
        Offline,
        NoProgress,
        TookTooLong,
        LicenceUnverified,
        DownloadFailed,

        // MOCK (#225, stage 4; branch mock/225-refused-save never merges): the refused-save causes the
        // study proposes, so the ribbon can draw them. The real build carries the drive in the snapshot.
        DiskFull,
        DiskFullNoDrive,
        AccessDenied,
        SaveRefused,
        // MOCK (#225, after the second stage 5 review; #232 item 6): access denied in D2's option B, drawn only
        // to measure where Office collapses it beside option A. Storage that never started has no state of its
        // own any more: the owner chose on 2026-12-08 that Retry restarts storage, so a start-up failure reads
        // as the refused save it is (recorded on #225).
        AccessDeniedOptionB
    }

    /// <summary>What the coordinator publishes and the ribbon renders. Immutable.</summary>
    public sealed class SetupSnapshot
    {
        public SetupPhase Phase { get; }

        /// <summary>0-100, across every required step; 100 only once all of them arrived.</summary>
        public int Percent { get; }

        public SetupFailureCause Cause { get; }

        /// <summary>Time since the current attempt started. Drives the seven-second line (D34).</summary>
        public TimeSpan Elapsed { get; }

        // MOCK (#225, D4/D5 of 2026-12-08; never merges): this Excel session's attempts and when the last one
        // started, for the failed state's third line. The build keeps them in the coordinator.
        public int Attempts { get; }
        public DateTime LastAttemptAt { get; }

        private SetupSnapshot(SetupPhase phase, int percent, SetupFailureCause cause, TimeSpan elapsed,
                              int attempts = 1, DateTime lastAttemptAt = default(DateTime))
        {
            Attempts = attempts < 1 ? 1 : attempts;
            LastAttemptAt = lastAttemptAt;
            Phase = phase;
            Percent = percent < 0 ? 0 : (percent > 100 ? 100 : percent);
            Cause = cause;
            // A display clamp only: the seven-second line must not read a negative. It is NOT a defence
            // against a wall-clock producer - a negative elapsed means the producer measured with the wrong
            // clock, and the watchdog contract on SetupWatchdog.Evaluate is where that is ruled out.
            Elapsed = elapsed < TimeSpan.Zero ? TimeSpan.Zero : elapsed;
        }

        public static SetupSnapshot NotNeeded { get; } =
            new SetupSnapshot(SetupPhase.NotNeeded, 0, SetupFailureCause.None, TimeSpan.Zero);

        public static SetupSnapshot Succeeded { get; } =
            new SetupSnapshot(SetupPhase.Succeeded, 100, SetupFailureCause.None, TimeSpan.Zero);

        public static SetupSnapshot Running(int percent, TimeSpan elapsed)
            => new SetupSnapshot(SetupPhase.Running, percent, SetupFailureCause.None, elapsed);

        public static SetupSnapshot Failed(SetupFailureCause cause, int percent)
            => new SetupSnapshot(SetupPhase.Failed, percent, cause, TimeSpan.Zero);

        // MOCK (#225, D4/D5; never merges): a failure after more than one attempt.
        public static SetupSnapshot Failed(SetupFailureCause cause, int percent, int attempts, DateTime lastAttemptAt)
            => new SetupSnapshot(SetupPhase.Failed, percent, cause, TimeSpan.Zero, attempts, lastAttemptAt);

        /// <summary>True while the group is on screen and the rest of the ribbon is held back.</summary>
        public bool IsActive => Phase == SetupPhase.Running || Phase == SetupPhase.Failed;

        /// <summary>
        /// Value equality on what the ribbon can SHOW: the phase, the cause, the whole percent, and which
        /// side of the seven-second line the attempt is on. The coordinator publishes only when this
        /// changes, so a byte arriving every few milliseconds wakes the ribbon at most once per change.
        /// </summary>
        public bool LooksSameAs(SetupSnapshot other, TimeSpan longWaitAfter)
            => other != null
               && Phase == other.Phase
               && Cause == other.Cause
               && Percent == other.Percent
               && Attempts == other.Attempts   // MOCK (#225, D4/D5)
               && (Elapsed >= longWaitAfter) == (other.Elapsed >= longWaitAfter);

        public override string ToString() => $"{Phase} {Percent}% cause={Cause} elapsed={Elapsed.TotalSeconds:F0}s attempts={Attempts}";
    }

    // ==============================================================================
    // Failure is progress that stopped (ruling 3).
    // ==============================================================================

    public enum SetupWatchdogVerdict { KeepWaiting, NoProgress, TookTooLong }

    public static class SetupWatchdog
    {
        /// <summary>
        /// No byte and no finished file for this long means the connection has given out. The owner's
        /// proposed starting value, to be confirmed by a throttled-network first run (issue #30). The copy
        /// reads this number, so changing it changes what the user is told.
        /// </summary>
        public static readonly TimeSpan NoProgressLimit = TimeSpan.FromSeconds(30);

        /// <summary>
        /// The longest a first run may take even while bytes keep trickling in. Bounds the case a byte
        /// meter cannot see through: a connection alive enough to answer small requests but too slow to
        /// ever finish.
        /// </summary>
        public static readonly TimeSpan Ceiling = TimeSpan.FromMinutes(3);

        /// <summary>
        /// Both spans MUST come from a monotonic clock - a Stopwatch - never from DateTime.Now or UtcNow.
        /// A wall clock stepped back by a time sync makes both spans negative, and a negative span is
        /// below every limit, so this answers KeepWaiting until the wall clock catches up: an hour's step
        /// disables the 30-second limit and the 3-minute ceiling for an hour. A step forward fails the
        /// attempt at once. The project has shipped this defect three times (.claude/review-profile.md
        /// section 2). This rule cannot see where its inputs came from, so the contract is stated here and
        /// held where they are produced.
        /// </summary>
        /// <param name="sinceStart">Time since the current attempt started.</param>
        /// <param name="sinceProgress">Time since the last byte or the last finished step, whichever is later.</param>
        public static SetupWatchdogVerdict Evaluate(TimeSpan sinceStart, TimeSpan sinceProgress)
        {
            // The ceiling first: once it is crossed, "no progress" is no longer the useful thing to say.
            if (sinceStart >= Ceiling) return SetupWatchdogVerdict.TookTooLong;
            if (sinceProgress >= NoProgressLimit) return SetupWatchdogVerdict.NoProgress;
            return SetupWatchdogVerdict.KeepWaiting;
        }
    }

    /// <summary>
    /// The two intervals the watchdog judges, on a monotonic clock — the producer the contract above asks
    /// for. It is fed timestamps from one source (Stopwatch in the add-in, a counter in a test) and reads no
    /// other clock, so a time sync or a DST change can neither stretch a stalled setup's wait nor end a
    /// healthy one early (merge gate on #79, must fix: the coordinator subtracted DateTime.UtcNow readings).
    ///
    /// <para>Not thread-safe on its own: the coordinator calls it under its session lock.</para>
    /// </summary>
    public sealed class SetupAttemptClock
    {
        private readonly Func<long> _now;
        private readonly double _ticksPerSecond;
        private long _start;
        private long _lastStep;

        /// <param name="now">Stopwatch.GetTimestamp in the add-in; a counter the test moves in a test.</param>
        /// <param name="ticksPerSecond">How many of <paramref name="now"/>'s units make a second (Stopwatch.Frequency).</param>
        public SetupAttemptClock(Func<long> now, long ticksPerSecond)
        {
            _now = now ?? throw new ArgumentNullException(nameof(now));
            if (ticksPerSecond <= 0) throw new ArgumentOutOfRangeException(nameof(ticksPerSecond), ticksPerSecond, "Must be positive.");
            _ticksPerSecond = ticksPerSecond;
            _start = _lastStep = _now();
        }

        /// <summary>A new attempt: both intervals start again now.</summary>
        public void StartAttempt() => _start = _lastStep = _now();

        /// <summary>A file, a table or a step finished — progress the byte meter cannot see.</summary>
        public void StepProgressed() => _lastStep = _now();

        /// <summary>Time since the attempt started. Never negative.</summary>
        public TimeSpan SinceStart => Span(_start, _now());

        /// <summary>
        /// Time since the later of the last finished step and the last byte. A byte from before this attempt
        /// is not this attempt's progress: the last step starts at the attempt's start, so it wins.
        /// </summary>
        /// <param name="lastByteTimestamp">The meter's timestamp of its latest byte, on this same clock; 0 when none.</param>
        public TimeSpan SinceProgress(long lastByteTimestamp)
            => Span(lastByteTimestamp > _lastStep ? lastByteTimestamp : _lastStep, _now());

        /// <summary>
        /// The watchdog's verdict now. Before the download lanes start only the ceiling applies: the boot's
        /// local stages and its probe download nothing, and a slow probe is not a stall.
        /// </summary>
        public SetupWatchdogVerdict Verdict(long lastByteTimestamp, bool lanesStarted)
            => SetupWatchdog.Evaluate(SinceStart, lanesStarted ? SinceProgress(lastByteTimestamp) : TimeSpan.Zero);

        private TimeSpan Span(long from, long to)
            => to <= from ? TimeSpan.Zero : TimeSpan.FromSeconds((to - from) / _ticksPerSecond);
    }

    // ==============================================================================
    // A defect on the server versus a network failure (ruling 3A).
    // ==============================================================================

    public static class DownloadFailure
    {
        /// <summary>
        /// True when the server answered and said the file is not there. A retry would ask the same
        /// question and get the same answer, so it must not hold setup.
        ///
        /// <para>
        /// Deliberately narrow. 403 stays retryable: raw.githubusercontent.com answers rate limits and
        /// corporate blocks with it, so it is not proof the file is gone. 0 means no response at all.
        /// </para>
        /// </summary>
        public static bool IsPermanent(int httpStatus) => httpStatus == 404 || httpStatus == 410;
    }

    // ==============================================================================
    // What "arrived" means, step by step.
    // ==============================================================================

    /// <summary>
    /// The data lane's outcome as primitives, so this rule stays linkable (DataSyncStatus lives in
    /// AddinState.cs, which is not). Built by the coordinator from the report of THIS attempt only.
    /// </summary>
    public readonly struct DataRunFacts
    {
        public bool Running { get; }
        public bool HasReport { get; }
        public bool IsAborted { get; }
        public bool SyncWithheld { get; }

        /// <summary>Sources and entities a retry could fix (SyncReport.RetryableFailures).</summary>
        public int RetryableFailures { get; }

        public DataRunFacts(bool running, bool hasReport, bool isAborted, bool syncWithheld, int retryableFailures)
        {
            Running = running;
            HasReport = hasReport;
            IsAborted = isAborted;
            SyncWithheld = syncWithheld;
            RetryableFailures = retryableFailures;
        }
    }

    public static class SetupStepRules
    {
        /// <summary>
        /// The icon set arrived: the lane finished and nothing it failed on is worth a retry. A partial
        /// download still ends Succeeded by design (the lane applies what it got), so the retryable count
        /// is what separates "a file missing from the repository" (3A: does not hold) from "files cut off
        /// by the network" (holds). Cached means the server was not reached this session.
        /// </summary>
        public static bool IconsArrived(IconSyncStatus state, int retryableFailures)
            => (state == IconSyncStatus.Succeeded || state == IconSyncStatus.UpToDate) && retryableFailures == 0;

        /// <summary>
        /// The metadata arrived: the registry holds at least one table. On a first run it can only be
        /// filled by a live fetch; on a resumed setup a cache from an earlier attempt is metadata that
        /// already arrived once.
        /// </summary>
        public static bool MetadataArrived(int registeredEntities) => registeredEntities > 0;

        /// <summary>
        /// The data arrived: a finished run of this attempt that was neither aborted nor withheld and left
        /// nothing a retry could fix. Sources blocked by the user's plan are expected and never count.
        /// </summary>
        public static bool DataArrived(DataRunFacts facts)
            => !facts.Running
               && facts.HasReport
               && !facts.IsAborted
               && !facts.SyncWithheld
               && facts.RetryableFailures == 0;

        /// <summary>
        /// Why setup did not finish, most actionable first. Offline outranks everything: the fix is the
        /// connection, not patience. A stopped download is named before what it stopped on. A licence that
        /// never answered is its own cause because its fix is different from a download's.
        /// </summary>
        public static SetupFailureCause CauseOf(bool offline, SetupWatchdogVerdict watchdog, bool dataWithheld)
        {
            if (offline) return SetupFailureCause.Offline;
            if (watchdog == SetupWatchdogVerdict.TookTooLong) return SetupFailureCause.TookTooLong;
            if (watchdog == SetupWatchdogVerdict.NoProgress) return SetupFailureCause.NoProgress;
            if (dataWithheld) return SetupFailureCause.LicenceUnverified;
            return SetupFailureCause.DownloadFailed;
        }

        /// <summary>
        /// Whether a data report describes a run of THIS attempt: it is a report, and not the one the attempt
        /// started with. Decided by identity because each finished run publishes a new report object. It used to
        /// be FinishedAt &gt;= the attempt's start, two wall-clock instants, so a clock step back or a DST
        /// fall-back made this attempt's own report look older than the attempt and the Data step never arrived
        /// (merge gate on #79, must fix).
        /// </summary>
        public static bool IsFromThisAttempt(object report, object reportAtAttemptStart)
            => report != null && !ReferenceEquals(report, reportAtAttemptStart);
    }

    // ==============================================================================
    // One bar across every required step.
    // ==============================================================================

    public static class SetupProgressMath
    {
        /// <summary>
        /// The share of one step that is done. A step that has not ARRIVED never reaches 1.0 however its
        /// counter reads — a lane can count 45 of 45 files and still be writing its manifest — so the bar
        /// cannot show 100% while the ribbon is still hidden.
        /// </summary>
        public static double Fraction(bool arrived, int done, int total)
        {
            if (arrived) return 1.0;
            if (total <= 0 || done <= 0) return 0.0;
            double f = (double)done / total;
            return f >= 1.0 ? 0.99 : f;
        }

        /// <summary>Equal shares: the average of the step fractions, floored to a whole percent.</summary>
        public static int Percent(IEnumerable<double> stepFractions)
        {
            var list = stepFractions?.ToList() ?? new List<double>();
            if (list.Count == 0) return 0;
            if (list.All(f => f >= 1.0)) return 100;

            int percent = (int)Math.Floor(list.Average(f => Math.Max(0.0, Math.Min(1.0, f))) * 100.0);
            return percent >= 100 ? 99 : percent;
        }

        /// <summary>
        /// The bar across exactly the listed steps, each step's fraction asked of the caller. The list-driven
        /// form of <see cref="Percent(IEnumerable{double})"/>: a caller that kept its own table of three
        /// fractions keyed by step threw KeyNotFoundException the day the list gained a fourth.
        /// </summary>
        public static int PercentAcross(Func<SetupStep, double> fraction)
        {
            if (fraction == null) throw new ArgumentNullException(nameof(fraction));
            return Percent(SetupRequirements.Required.Select(fraction));
        }

        /// <summary>Within one attempt the bar only moves forward; a lane resetting its counter must not pull it back.</summary>
        public static int Monotonic(int previous, int next) => next < previous ? previous : next;
    }

    // ==============================================================================
    // The setup record (ruling 1A).
    // ==============================================================================

    public enum SetupRecordState
    {
        /// <summary>No record file. The legacy rule decides.</summary>
        Missing,

        /// <summary>Setup started on this machine and has not finished.</summary>
        InProgress,

        /// <summary>Setup finished. Never shown again.</summary>
        Complete,

        /// <summary>
        /// A record file exists but could not be read, or is not a record. Setup resumes: the file is evidence
        /// that setup once ran here, never proof that it finished (the owner's ruling of 2026-12-03 on the merge
        /// gate's finding on #79). Never written: the resumed setup's Begin writes InProgress.
        /// </summary>
        Unreadable
    }

    /// <summary>
    /// The one file that says whether setup ever finished on this machine, and which steps already arrived
    /// on an earlier start. Immutable; every change returns a new record.
    ///
    /// <para>
    /// Why a record and not the icon folder: a first run interrupted after the icons arrived and before the
    /// data did left an icon set on disk, and the old rule then opened the full ribbon with no data. The
    /// record is written "Complete" only when every required step has arrived.
    /// </para>
    /// </summary>
    public sealed class SetupRecord
    {
        public SetupRecordState State { get; }
        public IReadOnlyCollection<SetupStep> CompletedSteps { get; }

        private SetupRecord(SetupRecordState state, IEnumerable<SetupStep> steps)
        {
            State = state;
            CompletedSteps = (steps ?? Enumerable.Empty<SetupStep>()).Distinct().OrderBy(s => s).ToList().AsReadOnly();
        }

        public static SetupRecord Missing { get; } = new SetupRecord(SetupRecordState.Missing, null);

        /// <summary>A record file that exists and is not a record. See <see cref="SetupRecordState.Unreadable"/>.</summary>
        public static SetupRecord Unreadable { get; } = new SetupRecord(SetupRecordState.Unreadable, null);

        /// <summary>A setup is starting (or resuming): keeps any steps already recorded.</summary>
        public SetupRecord Begin()
            => State == SetupRecordState.Complete ? this : new SetupRecord(SetupRecordState.InProgress, CompletedSteps);

        public SetupRecord WithStep(SetupStep step)
            => CompletedSteps.Contains(step)
                ? this
                : new SetupRecord(
                    State == SetupRecordState.Complete ? SetupRecordState.Complete : SetupRecordState.InProgress,
                    CompletedSteps.Concat(new[] { step }));

        public SetupRecord Complete() => new SetupRecord(SetupRecordState.Complete, SetupRequirements.Required);

        public bool HasStep(SetupStep step) => CompletedSteps.Contains(step);

        // ── The file format: a small JSON object, readable in a text editor ──

        private sealed class Dto
        {
            [JsonConverter(typeof(StringEnumConverter))]
            public SetupRecordState State { get; set; }

            // Names, read as plain strings and mapped one by one in Parse. Deserialising them straight into
            // SetupStep through StringEnumConverter threw on a name this build does not know, and the throw
            // discarded the WHOLE record - so a record written by a newer build that had gained a step read
            // as Missing here, the legacy rule then saw an icon set and wrote setup Complete, and an
            // unfinished setup was never resumed. SetupStep is append-only, and it is the OLDER build that
            // reads the newer record, so this tolerance has to ship in the first version.
            public List<string> Steps { get; set; }

            public DateTime UpdatedUtc { get; set; }
        }

        public string Serialize()
            => JsonConvert.SerializeObject(
                new Dto { State = State, Steps = CompletedSteps.Select(s => s.ToString()).ToList(), UpdatedUtc = DateTime.UtcNow },
                Formatting.Indented);

        /// <summary>
        /// Never throws. Given the text of a record FILE that exists: anything that is not a well-formed record
        /// - empty, torn, not JSON, or a state this build does not write - reads as Unreadable, which resumes
        /// setup. It used to read as Missing, which handed the decision to the legacy rule: an icon set on disk
        /// then wrote setup Complete, and a first run interrupted before its data opened the full ribbon with
        /// nothing to run on (merge gate on #79, should fix).
        /// </summary>
        public static SetupRecord Parse(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return Unreadable;

            try
            {
                var dto = JsonConvert.DeserializeObject<Dto>(text, new JsonSerializerSettings
                {
                    MissingMemberHandling = MissingMemberHandling.Ignore
                });

                // Only the two states this code writes are a record. Missing and Unreadable are never written;
                // a file that says so, or names a state from a newer build, is not one we can trust.
                if (dto == null
                    || (dto.State != SetupRecordState.InProgress && dto.State != SetupRecordState.Complete))
                    return Unreadable;

                var steps = new List<SetupStep>();
                foreach (string name in dto.Steps ?? new List<string>())
                {
                    // Unknown names are dropped, not fatal. TryParse also accepts a number, so IsDefined
                    // rejects an out-of-range one; this code only ever writes names.
                    if (Enum.TryParse(name, ignoreCase: false, result: out SetupStep step)
                        && Enum.IsDefined(typeof(SetupStep), step))
                        steps.Add(step);
                }
                return new SetupRecord(dto.State, steps);
            }
            catch (JsonException)
            {
                return Unreadable;
            }
            catch (ArgumentException)
            {
                return Unreadable;
            }
        }
    }

    public static class SetupRecordPolicy
    {
        /// <param name="hasLocalIconSet">
        /// Whether this machine HAS an icon manifest on disk — possession, not readiness. Rendering finishes
        /// after the ribbon loads, and keying on readiness once hid the whole ribbon on every launch.
        /// </param>
        public static bool NeedsSetup(SetupRecord record, bool hasLocalIconSet)
        {
            switch ((record ?? SetupRecord.Missing).State)
            {
                case SetupRecordState.Complete: return false;
                case SetupRecordState.InProgress: return true;

                // A record file that cannot be read: setup once ran here and nothing proves it finished.
                case SetupRecordState.Unreadable: return true;

                // No record: either a fresh install, or an install from before the record existed. Every
                // install that ever finished an icon download is the second kind, and showing them setup on
                // the first start after the update would lock existing users out on a weak link.
                default: return !hasLocalIconSet;
            }
        }

        /// <summary>An install that predates the record. The coordinator writes it Complete on first sight.</summary>
        public static bool IsLegacyInstall(SetupRecord record, bool hasLocalIconSet)
            => (record ?? SetupRecord.Missing).State == SetupRecordState.Missing && hasLocalIconSet;
    }
}
