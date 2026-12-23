using System;
using System.Collections.Generic;
using mbi.platform.validation;

namespace mbi.platform.window
{
    /// <summary>MOCK ONLY (#1438's option pictures; this file never merges): the options the owner compares.</summary>
    public static class MockLook
    {
        /// <summary>Q1 C: concept v26's table (v26.html:695-698) in place of Supabase's rows, its columns filled.</summary>
        public static bool TableRows;

        /// <summary>Q1 B: Supabase's rows as it draws them, the title cut to one line (AdvisorPanelBody.tsx@86c813ec:131-139).</summary>
        public static bool Truncate;

        /// <summary>Q1 B: one row's detail open, as Supabase's panel shows a chosen item (AdvisorPanel.tsx@86c813ec:243-266).</summary>
        public static bool Detail;

        /// <summary>The rows' drawing: the grid's own, one colour per cell, in place of the window's drawing (profile §3).</summary>
        public static bool Native;

        /// <summary>Q2 A: no count on the tab, as Claude's tabs carry an icon and a name (oxygen#5 -7492881276; round 9).</summary>
        public static bool NoCount;

        /// <summary>
        /// Q2 C: Fluent's filled InfoBadge with its value, in its Critical style, the red concept v26's pill draws (v26.html:118):
        /// 16 high, the value in 11 px, 4 either side, rounded to half its height, at least as wide as high
        /// (InfoBadge_themeresources.xaml@1e1fac1a:9-15, 137-140; InfoBadge.cpp:32-34, 90), SystemFillColorCritical under
        /// TextOnAccentFillColorPrimary (Common_themeresources_any.xaml@1e1fac1a:12, 81, 222, 291; round 9).
        /// </summary>
        public static bool Pill;

        /// <summary>Q2 D: the count as Supabase's linter tabs write it, muted words under the tab's name (LintPageTabs.tsx@86c813ec:42-49).</summary>
        public static bool CountWords;

        /// <summary>Q2 D: the count's words the module gives its tab, as the tab would carry them.</summary>
        public static string TabWords;

        /// <summary>Q3 B: the counts hold Info too.</summary>
        public static bool CountInfo;

        /// <summary>
        /// Q3 C: the tab counts errors alone, as Supabase marks its entry point only for ERROR lints and critical signals
        /// (AdvisorButton.tsx@86c813ec:33-37, 78-90); warnings are listed and counted in the status's words, and mark nothing.
        /// </summary>
        public static bool ErrorsOnly;

        /// <summary>Q4 B: a few titles in words written for the user, as #296's plan would write them (round 2, B10).</summary>
        public static bool PlainTitles;

        /// <summary>A shorter wait for the checks' answer than the product's 10 seconds, so a capture can draw it.</summary>
        public static int? AnswerWaitMs;

        /// <summary>Today, before #1438: no banner for failed checks; the log only.</summary>
        public static bool NoFailedLine;

        /// <summary>A press's result a state stands in for the press's own (TableGoTo's value), to draw the note it leaves.</summary>
        public static int? GoToResult;

        /// <summary>How long the list's last fill took, and how many rows it drew: the long list's measure.</summary>
        public static double LastFillMs;

        /// <summary>How many rows the list's last fill drew.</summary>
        public static int LastFillRows;

        /// <summary>
        /// Q4 B's example: a title in words written for the user, from what its rule checks (concept v26's RULES, the core's
        /// Issues.cs) and the finding's own values; a title it has no words for stays the core's. These words are this
        /// session's example of B, not #296's, which would write every rule's.
        /// </summary>
        public static mbi.platform.validation.Finding Plain(mbi.platform.validation.Finding f)
        {
            System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(f.Title ?? string.Empty, @"^[A-Z]-\d\d \w+ \((?<p>[^)]*)\)");
            if (!m.Success) return f;
            var values = new System.Collections.Generic.Dictionary<string, string>(System.StringComparer.Ordinal);
            foreach (string part in m.Groups["p"].Value.Split(new[] { ", " }, System.StringSplitOptions.RemoveEmptyEntries))
            {
                int space = part.IndexOf(' ');
                if (space > 0) values[part.Substring(0, space)] = part.Substring(space + 1);
            }
            string type, role, pile, words = null;
            values.TryGetValue("type", out type);
            values.TryGetValue("role", out role);
            values.TryGetValue("pile", out pile);
            switch (f.RuleId)
            {
                case "Z-02": if (type != null && role != null) words = "Pile type " + type + " has no " + role + " zones."; break;
                case "P-03": if (type != null) words = "Pile type " + type + " has 0 piles: its bars are listed for one pile."; break;
                case "P-05": if (pile != null) words = "Pile " + pile + " is too short to hold its type's cage."; break;
                case "P-07": if (type != null) words = "Pile type " + type + "'s piles are not all one length."; break;
            }
            return words == null ? f
                : new mbi.platform.validation.Finding(f.RuleId, f.Severity, words, f.Detail, f.SectionId, f.Subjects, f.Fixes, f.Blocks);
        }

        /// <summary>Stage 1's time on the UI thread, at the last run (Validator.Run).</summary>
        public static double LastStageOneMs;

        /// <summary>The last run's whole posted task on the UI thread: the merge, the diff and every Changed handler (Validator.Finish).</summary>
        public static double LastFinishMs;

        /// <summary>The last run's parts on the UI thread, each with its time in ms.</summary>
        public static string LastFinishParts;

        /// <summary>Q6 B: Windows' progress bar, in its marquee style, in place of the skeleton's bars (round 4).</summary>
        public static bool Marquee;

        /// <summary>
        /// Q6 C: Supabase's Advisor panel's three bars (GenericSkeletonLoader in the panel's p-4), in the pages' colour and
        /// pulse, in place of the window's skeleton (round 9; they were the list's own loading look until round 8).
        /// </summary>
        public static bool AdvisorBars;

        /// <summary>A picture's clock for every skeleton's pulse: held at 0, full colour (#1438 round 6, review A optional 3).</summary>
        public static Func<long> PulseClock;

        /// <summary>D11's mark at none: 0 none (D, today), 1 Fluent's success colour (A), 2 v26's green (B), 3 Clay's info sign (C).</summary>
        public static int SuccessMark;

        /// <summary>
        /// D11's green: Fluent's SystemFillColorSuccess, #0F7B0F light and #6CCB5F dark (Common_themeresources_any.xaml@1e1fac1a:289,
        /// 79), or v26's --good, Clay #2f7d4f and #7fcf9b, Mint #0a844e and #00c573 (v26.html:30-31).
        /// </summary>
        public static System.Drawing.Color SuccessColour(WindowTheme theme)
        {
            // A contrast theme draws every sign in Windows' own colours, as the window's tones are there.
            if (theme.IsContrast) return theme.Foreground;
            bool mint = theme.Name != null && theme.Name.StartsWith("supabase", StringComparison.Ordinal);
            if (SuccessMark == 1)
                return theme.IsDark ? System.Drawing.Color.FromArgb(0x6C, 0xCB, 0x5F) : System.Drawing.Color.FromArgb(0x0F, 0x7B, 0x0F);
            return mint ? (theme.IsDark ? System.Drawing.Color.FromArgb(0x00, 0xc5, 0x73) : System.Drawing.Color.FromArgb(0x0a, 0x84, 0x4e))
                        : (theme.IsDark ? System.Drawing.Color.FromArgb(0x7f, 0xcf, 0x9b) : System.Drawing.Color.FromArgb(0x2f, 0x7d, 0x4f));
        }

        /// <summary>
        /// D8 A in Q1 A's rows: the kind's phrase, as concept v26's "If it stands" words it, as a line of its own under the place
        /// (the owner's note 6, IS-15/-20; round 8; D8 A from round 9).
        /// </summary>
        public static bool EffectLine;

        /// <summary>
        /// D9 A in Q1 A's rows: the rule's source as concept v26 writes it (v26.html:663, 695), as a line of its own after D8 A's
        /// (round 8, review B should 5). A rule v26 does not hold, and the tables' own checks, show none.
        /// </summary>
        public static bool SourceLine;

        /// <summary>A row's lines under its title, with D8 A's phrase, then D9 A's source, last when the mock draws them.</summary>
        public static string[] WithEffect(Finding finding, string[] lines)
        {
            var all = new System.Collections.Generic.List<string>(lines);
            if (EffectLine) all.Add(Stands(finding));
            string source = SourceLine ? SourceOf(finding.RuleId) : string.Empty;
            if (source.Length > 0) all.Add("Source: " + source);
            return all.ToArray();
        }

        /// <summary>Each posted measure of the list's rows since the last reset: rows, time and width.</summary>
        public static readonly List<string> Measured = new List<string>();

        private static int _slices, _sliceRows;
        private static double _sliceLongest, _sliceAll, _first, _lastEnd, _waitLongest;
        private static readonly System.Diagnostics.Stopwatch Clock = System.Diagnostics.Stopwatch.StartNew();

        /// <summary>MOCK ONLY: which way the last set came into the list's rows (round 6, B should 2).</summary>
        public static string LastFillPath = "none";

        /// <summary>
        /// MOCK ONLY: one tick of the rows' measuring, each its own dispatch (round 6, A must 1): its rows, its time, and
        /// where it began on one clock, so the waits between ticks show. Once settled, the measuring's whole goes to
        /// <see cref="Measured"/>. A tick with nothing to do, before any, is not counted.
        /// </summary>
        public static void Slice(int rows, double ms, int width, bool settled)
        {
            if (rows == 0 && _slices == 0 && !settled) return;
            double end = Clock.Elapsed.TotalMilliseconds, start = end - ms;
            if (_slices == 0) _first = start;
            else if (start - _lastEnd > _waitLongest) _waitLongest = start - _lastEnd;
            _lastEnd = end;
            _slices++;
            _sliceRows += rows;
            _sliceAll += ms;
            if (ms > _sliceLongest) _sliceLongest = ms;
            if (!settled) return;
            var c = System.Globalization.CultureInfo.InvariantCulture;
            Measured.Add(_sliceRows + " rows measured at " + width + " px in " + _slices + " ticks, the longest "
                         + _sliceLongest.ToString("0.0", c) + " ms (the last one gave every row its height), " + _sliceAll.ToString("0.0", c)
                         + " ms in all, over " + (end - _first).ToString("0.0", c) + " ms on the clock, the longest wait between two ticks "
                         + _waitLongest.ToString("0.0", c) + " ms");
            _slices = _sliceRows = 0;
            _sliceLongest = _sliceAll = _waitLongest = 0;
        }

        /// <summary>Writes a line where MBI_MOCK_LOG names, if it names a file.</summary>
        public static void Log(string line)
        {
            string log = System.Environment.GetEnvironmentVariable("MBI_MOCK_LOG");
            if (!string.IsNullOrEmpty(log)) System.IO.File.AppendAllText(log, line + "\r\n");
        }

        /// <summary>Back to the recommended options.</summary>
        public static void Reset()
        {
            TableRows = Truncate = Detail = Native = Pill = CountWords = CountInfo = ErrorsOnly = NoFailedLine = PlainTitles = Marquee = EffectLine = false;
            NoCount = AdvisorBars = SourceLine = false;
            PulseClock = null;
            SuccessMark = 0;
            Measured.Clear();
            _slices = _sliceRows = 0;
            _sliceLongest = _sliceAll = _waitLongest = 0;
            LastFillPath = "none";
            AnswerWaitMs = null;
            TabWords = null;
            GoToResult = null;
        }

        /// <summary>
        /// D8 A's and Q1 C's "If it stands": concept v26's words for the kind alone (SEV, v26.html:663, 866). An Error that blocks
        /// nothing says so, the session's own words from the core's rule: it "blocks nothing, and the check is not made"
        /// (Issues.cs:122-125; round 8, review B should 4).
        /// </summary>
        public static string Stands(Finding finding)
        {
            if (finding.Severity == Severity.Error)
                return finding.Blocks.Count == 0 ? "Stops no output" : "Stops the outputs it feeds";
            return finding.Severity == Severity.Warning ? "Reported; the outputs are still made" : "For information";
        }

        /// <summary>Q1 C's "Source": concept v26's source for the rule (v26.html:663, RULES[...].src); none for a rule v26 does not hold.</summary>
        public static string SourceOf(string ruleId)
        {
            string source;
            return ruleId != null && Sources.TryGetValue(ruleId, out source) ? source : string.Empty;
        }

        private static readonly Dictionary<string, string> Sources = new Dictionary<string, string>
        {
            { "F-01", "Issues.cs" },
            { "K-01", "Issues.cs" },
            { "K-02", "Issues.cs" },
            { "K-03", "#231 issuecomment-7550283817 · ACI 318-19's least lap splice (Table 25.5.2.1) and least spiral lap (§25.7.3.6)" },
            { "P-01", "Issues.cs" },
            { "P-02", "Issues.cs" },
            { "P-03", "Issues.cs" },
            { "P-04", "#231 issuecomment-7517020486" },
            { "P-05", "#231 issuecomment-7516569156" },
            { "P-06", "#310 issuecomment-7747486697 · #512" },
            { "P-07", "#592 · #592 issuecomment-7769602871 · #592 issuecomment-7770199724 · #512" },
            { "S-01", "#231, issuecomment-7507302329" },
            { "V-01", "Issues.cs" },
            { "V-02", "Issues.cs" },
            { "V-03", "Issues.cs" },
            { "V-04", "Issues.cs" },
            { "V-05", "#562" },
            { "Z-01", "#231, issuecomment-7507302329" },
            { "Z-02", "Issues.cs" },
        };
    }
}
