using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Core.Tests
{
    /// <summary>
    /// A telemetry payload must be BUILT on the background thread that sends it, never on the caller's.
    ///
    /// <para>
    /// The live defect: <c>_client.Post(new { hwid = _client.DeviceId, ... })</c>. The anonymous object
    /// is an ARGUMENT, so C# evaluates every member before <c>Post</c> is entered — on the caller's
    /// thread. <c>DeviceId</c> reaches <c>DeviceFingerprintService.GetDeviceID()</c>, which takes a lock
    /// and runs two WMI queries (Win32_BaseBoard, Win32_Processor) with no timeout and no cancellation.
    /// The caller is <c>AddinServices</c> during startup — the Excel UI thread.
    /// </para>
    /// <para>
    /// So every launch on every machine paid for WMI on the UI thread: 50-300 ms warm, 1-3 s on a cold
    /// winmgmt, 10-30 s where endpoint-security software hooks WMI. Fine on a fast dev box, a freeze on
    /// someone else's — which is exactly the shape of the report that started this audit. The Task.Run
    /// prewarm eleven lines earlier is a race it cannot reliably win, and Post's own
    /// <c>if (!IsOnline) return;</c> guard sits INSIDE Post, i.e. after the argument was already built:
    /// an offline Excel paid it too.
    /// </para>
    /// <para>
    /// This scans source because the defect is a CALL SHAPE, not a value — no runtime assertion can
    /// distinguish "built here" from "built there" after the fact, and the same shape returns the moment
    /// someone adds a new field to a payload.
    /// </para>
    /// </summary>
    public class TelemetryPayloadThreadTests
    {
        /// <summary>`Post(new {` — a payload built by the caller of the FIRE-AND-FORGET sender.</summary>
        private static readonly Regex EagerPayload = new Regex(
            @"\.Post\s*\(\s*new\b", RegexOptions.Compiled);

        /// <summary>
        /// The BLOCKING fingerprint accessor. Distinct from DeviceIdIfKnown, which cannot run WMI.
        /// `\b` after DeviceId is what keeps the two apart.
        /// </summary>
        private static readonly Regex BlockingFingerprint = new Regex(
            @"\.DeviceId\b", RegexOptions.Compiled);

        private static string FindAddinSourceRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                string candidate = Path.Combine(dir.FullName, "mbiXaddin", "mbiXaddin.csproj");
                if (File.Exists(candidate)) return Path.GetDirectoryName(candidate);
                dir = dir.Parent;
            }
            return null;
        }

        private static IEnumerable<string> TelemetrySources(string root)
            => Directory.EnumerateFiles(Path.Combine(root, "Infrastructure", "Telemetry"), "*.cs",
                    SearchOption.AllDirectories)
                .Where(f => !f.Contains(@"\bin\") && !f.Contains(@"\obj\"));

        [Fact]
        public void No_telemetry_payload_is_built_at_the_call_site()
        {
            string root = FindAddinSourceRoot();
            Assert.True(root != null, "Could not locate the add-in project — the guard scanned nothing.");

            var offenders = new List<string>();

            foreach (string file in TelemetrySources(root))
            {
                string source = FakeAsyncGuardTests.BlankComments(File.ReadAllText(file));

                foreach (Match m in EagerPayload.Matches(source))
                {
                    int line = source.Take(m.Index).Count(c => c == '\n') + 1;
                    offenders.Add($"{Path.GetFileName(file)}:{line}");
                }
            }

            Assert.True(offenders.Count == 0,
                "These pass an already-constructed payload to Post, so every member — including the WMI " +
                "hardware fingerprint — is evaluated on the CALLER's thread, which at startup is Excel's " +
                "UI thread. Pass a factory (Func<object>) instead, so the payload is built on the " +
                "background thread that sends it:\n  " + string.Join("\n  ", offenders));
        }

        [Fact]
        public void The_crash_path_never_touches_the_blocking_fingerprint()
        {
            // PostDurable is the ONE sender that must stay synchronous — it writes the report to SQLite
            // before the process dies, which is the entire point of "durable". Moving it to a background
            // thread would trade a hang for a lost crash report.
            //
            // So the rule there is the opposite one: do not move the work, REMOVE it. The payload must
            // use DeviceIdIfKnown (a field read) rather than DeviceId (two WMI queries under a lock),
            // because it is built inside the unhandled-exception handler on the UI thread, while the
            // add-in is already failing.
            string root = FindAddinSourceRoot();
            Assert.True(root != null);

            var offenders = new List<string>();

            foreach (string file in TelemetrySources(root))
            {
                string source = FakeAsyncGuardTests.BlankComments(File.ReadAllText(file));

                int durable = source.IndexOf(".PostDurable(", StringComparison.Ordinal);
                if (durable < 0) continue;

                // The payload is everything from the call to the closing of its argument list; scanning
                // to the next `});` is enough for the single call site and keeps this readable.
                int end = source.IndexOf("});", durable, StringComparison.Ordinal);
                if (end < 0) end = source.Length;

                string payload = source.Substring(durable, end - durable);
                if (BlockingFingerprint.IsMatch(payload))
                    offenders.Add($"{Path.GetFileName(file)}:" +
                                  (source.Take(durable).Count(c => c == '\n') + 1));
            }

            Assert.True(offenders.Count == 0,
                "The durable (crash) payload reads the blocking DeviceId. It runs on the UI thread " +
                "inside the unhandled-exception handler — use DeviceIdIfKnown:\n  " +
                string.Join("\n  ", offenders));
        }

        [Fact]
        public void The_scanners_recognise_the_shapes_they_are_looking_for()
        {
            // Guards the guards: a regex that matches nothing makes every test above pass forever.
            Assert.True(EagerPayload.IsMatch("_client.Post(new { hwid = _client.DeviceId }, \"x\");"));
            Assert.True(EagerPayload.IsMatch("_client.Post( new Payload { A = 1 }, \"x\");"));
            Assert.False(EagerPayload.IsMatch("_client.Post(() => new { hwid = DeviceId }, \"x\");"));

            // And the two fingerprint accessors must be told apart — they differ by one suffix, and
            // confusing them is precisely the mistake this whole issue was about.
            Assert.True(BlockingFingerprint.IsMatch("hwid = _client.DeviceId,"));
            Assert.False(BlockingFingerprint.IsMatch("hwid = _client.DeviceIdIfKnown,"));
        }
    }
}
