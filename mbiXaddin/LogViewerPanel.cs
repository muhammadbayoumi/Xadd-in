/* ========================================================================================================
 * FILE: LogViewerPanel.cs
 * NAMESPACE: mbiXaddin.UI.TaskPane.Views
 * --------------------------------------------------------------------------------------------------------
 * A development-time log viewer for inspecting .log files produced by LoggerService.
 *
 * FEATURES:
 *   1. File picker — chooses which day's log to view (MBI_YYYYMMDD.log)
 *   2. Session detection — splits the file by "Core Orchestration: Starting" markers
 *   3. Level filters — Error / Warn / Info / Debug checkboxes with live counts
 *   4. Source filter — dropdown of all source components seen in the file
 *   5. Text search — substring search across messages
 *   6. Optional grouping — collapses near-identical lines with a ×N multiplier
 *   7. Detail textbox — shows the full selected line, with Copy button
 *
 * DESIGN:
 *   All helper types (LogEntry, LogSession, LogParser) are private/internal to this file
 *   so the whole viewer can be deleted as a unit. This is a development aid, not core code.
 *
 *   Parsing is static (Refresh button only) — no FileSystemWatcher to avoid threading pitfalls.
 *   The parser runs on the ThreadPool; the UI updates via BeginInvoke.
 *
 *   Log format assumed (from LoggerService):
 *     [HH:mm:ss.fff] [LEVEL] [Source] Message text
 *
 * REGISTRATION:
 *   Add a ribbon button that constructs this control inside a Form or task pane.
 *   Not wired into DI — takes no dependencies, reads files directly from Paths.LogsDir.
 * ======================================================================================================== */

using mbiXaddin.Core;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace mbiXaddin.UI.TaskPane.Views
{
    // ════════════════════════════════════════════════════════════════════════════
    //  MODELS  (internal — live with the panel so the feature is a single file)
    // ════════════════════════════════════════════════════════════════════════════

    internal sealed class LogEntry
    {
        public DateTime Timestamp;
        public string Level;         // ERROR / WARN / INFO / DEBUG
        public string Source;        // MetaOrch, SyncManager, ...
        public string Message;       // raw message (no level/source prefix)
        public string RawLine;       // original line, for Copy
        public int LineNumber;       // 1-based
        public int SessionIndex;     // 1-based session index

        // Used when grouping is on:
        public int Count = 1;
        public List<LogEntry> Duplicates;   // null unless representative of a group
        public string GroupKey;              // level|source|normalizedMessage
    }

    internal sealed class LogSession
    {
        public int Index;
        public DateTime StartTime;
        public DateTime? EndTime;
        public int ErrorCount, WarnCount, InfoCount, DebugCount;
        public int FirstLine, LastLine;

        public string DisplayLabel =>
            $"Session #{Index} ({StartTime:HH:mm:ss})" +
            (ErrorCount > 0 ? $"  🔴 {ErrorCount}" : "") +
            (WarnCount > 0 ? $"  🟠 {WarnCount}" : "");
    }

    internal sealed class ParsedLog
    {
        public string FilePath;
        public List<LogEntry> AllEntries = new List<LogEntry>();
        public List<LogSession> Sessions = new List<LogSession>();
        public HashSet<string> Sources = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public int ErrorCount, WarnCount, InfoCount, DebugCount;
    }

    // ════════════════════════════════════════════════════════════════════════════
    //  PARSER  (internal static — regex + session detection + message normalisation)
    // ════════════════════════════════════════════════════════════════════════════

    internal static class LogParser
    {
        // [08:22:41.941] [WARN ] [MetaOrch] rest-of-message...
        private static readonly Regex LineRegex = new Regex(
            @"^\[(?<time>\d{2}:\d{2}:\d{2}\.\d{3})\]\s+\[(?<level>\w+)\s*\]\s+\[(?<source>[^\]]+)\]\s*(?<msg>.*)$",
            RegexOptions.Compiled);

        private const string SessionBoundaryMarker = "Core Orchestration: Starting";

        public static ParsedLog Parse(string filePath)
        {
            var result = new ParsedLog { FilePath = filePath };
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) return result;

            // Open with FileShare.ReadWrite — the live logger may still be writing to this file.
            string[] lines;
            try
            {
                using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var sr = new StreamReader(fs, Encoding.UTF8))
                    lines = sr.ReadToEnd().Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
            }
            catch
            {
                return result;   // returning an empty ParsedLog is safer than throwing into the UI
            }

            LogSession currentSession = null;
            int sessionCounter = 0;

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (string.IsNullOrWhiteSpace(line)) continue;

                var m = LineRegex.Match(line);
                if (!m.Success) continue;    // skip malformed lines; Logger occasionally writes multi-line exceptions

                if (!TryParseTime(m.Groups["time"].Value, out var ts)) continue;

                string level = m.Groups["level"].Value.Trim().ToUpperInvariant();
                string source = m.Groups["source"].Value.Trim();
                string msg = m.Groups["msg"].Value.Trim();

                // ── Session boundary detection ──
                if (msg.IndexOf(SessionBoundaryMarker, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    if (currentSession != null) currentSession.LastLine = i;
                    sessionCounter++;
                    currentSession = new LogSession
                    {
                        Index = sessionCounter,
                        StartTime = ts,
                        FirstLine = i + 1
                    };
                    result.Sessions.Add(currentSession);
                }
                else if (currentSession == null)
                {
                    // lines before the first boundary go into an implicit session #1
                    sessionCounter = 1;
                    currentSession = new LogSession { Index = 1, StartTime = ts, FirstLine = i + 1 };
                    result.Sessions.Add(currentSession);
                }

                var entry = new LogEntry
                {
                    Timestamp = ts,
                    Level = level,
                    Source = source,
                    Message = msg,
                    RawLine = line,
                    LineNumber = i + 1,
                    SessionIndex = currentSession.Index
                };

                result.AllEntries.Add(entry);
                result.Sources.Add(source);

                switch (level)
                {
                    case "ERROR":
                    case "FATAL":
                    case "CRITICAL":
                        result.ErrorCount++;
                        currentSession.ErrorCount++;
                        break;
                    case "WARN":
                    case "WARNING":
                        result.WarnCount++;
                        currentSession.WarnCount++;
                        break;
                    case "INFO":
                        result.InfoCount++;
                        currentSession.InfoCount++;
                        break;
                    case "DEBUG":
                    case "TRACE":
                        result.DebugCount++;
                        currentSession.DebugCount++;
                        break;
                }
            }

            if (currentSession != null && currentSession.LastLine == 0)
                currentSession.LastLine = lines.Length;

            // end time of each session = start time of next, or the last entry's timestamp
            for (int i = 0; i < result.Sessions.Count - 1; i++)
                result.Sessions[i].EndTime = result.Sessions[i + 1].StartTime;
            if (result.Sessions.Count > 0 && result.AllEntries.Count > 0)
            {
                var last = result.Sessions[result.Sessions.Count - 1];
                if (last.EndTime == null) last.EndTime = result.AllEntries[result.AllEntries.Count - 1].Timestamp;
            }

            return result;
        }

        // Time comes in as HH:mm:ss.fff only — we pin it to today's date
        private static bool TryParseTime(string raw, out DateTime ts)
        {
            if (TimeSpan.TryParse(raw, out var span))
            {
                ts = DateTime.Today.Add(span);
                return true;
            }
            ts = default(DateTime);
            return false;
        }

        // ── Message normalisation for grouping ──────────────────────────────────
        // Replace volatile tokens with a single placeholder so near-identical lines
        // collapse into one group. Examples:
        //   "Orphan state deleted: T_GARB_BOQ/SRC_EG_GARB_BOQ_2018."
        //   → "Orphan state deleted: {*}/{*}."
        //   "Source 'SRC_Diesel' is missing SOURCE_URI"
        //   → "Source {*} is missing SOURCE_URI"

        private static readonly Regex NormQuoted = new Regex(@"'[^']*'", RegexOptions.Compiled);
        private static readonly Regex NormDQuoted = new Regex("\"[^\"]*\"", RegexOptions.Compiled);
        private static readonly Regex NormBracketed = new Regex(@"\[[^\]]+\]", RegexOptions.Compiled);
        private static readonly Regex NormNumbers = new Regex(@"\b\d+\.?\d*\b", RegexOptions.Compiled);
        private static readonly Regex NormGuid = new Regex(
            @"[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex NormSlashIds = new Regex(
            @"\b[A-Za-z_][A-Za-z0-9_]+\/[A-Za-z_][A-Za-z0-9_]+\b",
            RegexOptions.Compiled);

        public static string NormalizeMessage(string msg)
        {
            if (string.IsNullOrEmpty(msg)) return string.Empty;
            string n = msg;
            n = NormGuid.Replace(n, "{*}");
            n = NormSlashIds.Replace(n, "{*}");
            n = NormQuoted.Replace(n, "{*}");
            n = NormDQuoted.Replace(n, "{*}");
            n = NormBracketed.Replace(n, "[*]");
            n = NormNumbers.Replace(n, "#");
            return n;
        }

        // Collapse near-identical consecutive-or-not entries into groups.
        // Keeps the first occurrence as representative; duplicates hang off it.
        public static List<LogEntry> GroupSimilar(IEnumerable<LogEntry> entries)
        {
            var groups = new Dictionary<string, LogEntry>(StringComparer.Ordinal);
            var ordered = new List<LogEntry>();

            foreach (var e in entries)
            {
                string key = e.Level + "|" + e.Source + "|" + NormalizeMessage(e.Message);
                e.GroupKey = key;

                if (groups.TryGetValue(key, out var rep))
                {
                    rep.Count++;
                    if (rep.Duplicates == null) rep.Duplicates = new List<LogEntry>();
                    rep.Duplicates.Add(e);
                }
                else
                {
                    groups[key] = e;
                    ordered.Add(e);
                }
            }
            return ordered;
        }
    }

    // ════════════════════════════════════════════════════════════════════════════
    //  VIEWER CONTROL  (the actual UI)
    // ════════════════════════════════════════════════════════════════════════════

    public sealed class LogViewerPanel : UserControl
    {
        // ── UI ──
        private readonly ComboBox _cmbFile;
        private readonly ComboBox _cmbSession;
        private readonly Button _btnRefresh;
        private readonly Button _btnOpenFolder;

        private readonly CheckBox _chkError;
        private readonly CheckBox _chkWarn;
        private readonly CheckBox _chkInfo;
        private readonly CheckBox _chkDebug;
        private readonly ComboBox _cmbSource;
        private readonly TextBox _txtSearch;
        private readonly CheckBox _chkGroup;

        private readonly ListView _list;
        private readonly TextBox _txtDetail;
        private readonly Button _btnCopy;
        private readonly Button _btnCopySimilar;
        private readonly Label _lblStatus;

        // ── State ──
        private ParsedLog _parsed;
        private LogSession _selectedSession;
        private bool _suppressFilterEvent;

        private static readonly Color ClrError = Color.FromArgb(211, 47, 47);     // red
        private static readonly Color ClrWarn = Color.FromArgb(237, 108, 2);     // orange
        private static readonly Color ClrInfo = Color.FromArgb(25, 118, 210);    // blue
        private static readonly Color ClrDebug = Color.FromArgb(117, 117, 117);   // grey

        public LogViewerPanel()
        {
            Dock = DockStyle.Fill;
            BackColor = SystemColors.Window;
            Font = new Font("Segoe UI", 9f);

            // ══════════════════ TOP BAR (file + session + refresh) ══════════════════
            var topBar = new Panel { Dock = DockStyle.Top, Height = 36, Padding = new Padding(8, 6, 8, 2) };

            var lblFile = new Label { Text = "File:", AutoSize = true, Location = new Point(8, 8) };
            _cmbFile = new ComboBox
            {
                Location = new Point(42, 5),
                Width = 200,
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            _cmbFile.SelectedIndexChanged += (s, e) => LoadSelectedFileAsync();

            _btnOpenFolder = new Button
            {
                Text = "📁",
                Location = new Point(246, 4),
                Width = 28,
                Height = 24,
                FlatStyle = FlatStyle.System
            };
            _btnOpenFolder.Click += (s, e) => OpenLogsFolder();

            var lblSession = new Label { Text = "Session:", AutoSize = true, Location = new Point(286, 8) };
            _cmbSession = new ComboBox
            {
                Location = new Point(338, 5),
                Width = 280,
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            _cmbSession.SelectedIndexChanged += (s, e) => OnSessionChanged();

            _btnRefresh = new Button
            {
                Text = "🔄 Refresh",
                Location = new Point(624, 4),
                Width = 85,
                Height = 24,
                FlatStyle = FlatStyle.System
            };
            _btnRefresh.Click += (s, e) => LoadSelectedFileAsync();

            topBar.Controls.Add(lblFile);
            topBar.Controls.Add(_cmbFile);
            topBar.Controls.Add(_btnOpenFolder);
            topBar.Controls.Add(lblSession);
            topBar.Controls.Add(_cmbSession);
            topBar.Controls.Add(_btnRefresh);

            // ══════════════════ FILTERS BAR ══════════════════
            var filterBar = new Panel { Dock = DockStyle.Top, Height = 62, Padding = new Padding(8, 2, 8, 2) };

            _chkError = MakeLevelCheckBox("🔴 ERROR", ClrError, 8);
            _chkWarn = MakeLevelCheckBox("🟠 WARN", ClrWarn, 130);
            _chkInfo = MakeLevelCheckBox("🔵 INFO", ClrInfo, 252);
            _chkDebug = MakeLevelCheckBox("⚪ DEBUG", ClrDebug, 370);
            _chkDebug.Checked = false; // debug is usually noisy — off by default

            var lblSrc = new Label { Text = "Source:", AutoSize = true, Location = new Point(8, 38) };
            _cmbSource = new ComboBox
            {
                Location = new Point(54, 35),
                Width = 150,
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            _cmbSource.SelectedIndexChanged += (s, e) => ApplyFilter();

            var lblSearch = new Label { Text = "🔍", AutoSize = true, Location = new Point(214, 38) };
            _txtSearch = new TextBox { Location = new Point(234, 35), Width = 260 };
            _txtSearch.TextChanged += (s, e) => ApplyFilter();

            _chkGroup = new CheckBox
            {
                Text = "Group similar",
                Location = new Point(510, 37),
                AutoSize = true,
                Checked = true
            };
            _chkGroup.CheckedChanged += (s, e) => ApplyFilter();

            filterBar.Controls.Add(_chkError);
            filterBar.Controls.Add(_chkWarn);
            filterBar.Controls.Add(_chkInfo);
            filterBar.Controls.Add(_chkDebug);
            filterBar.Controls.Add(lblSrc);
            filterBar.Controls.Add(_cmbSource);
            filterBar.Controls.Add(lblSearch);
            filterBar.Controls.Add(_txtSearch);
            filterBar.Controls.Add(_chkGroup);

            // ══════════════════ LIST ══════════════════
            _list = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = false,
                HideSelection = false,
                MultiSelect = false,
                Font = new Font("Consolas", 9f)
            };
            _list.Columns.Add("Time", 80);
            _list.Columns.Add("Level", 60);
            _list.Columns.Add("Source", 130);
            _list.Columns.Add("Message", 600);
            _list.Columns.Add("×", 50);
            _list.SelectedIndexChanged += (s, e) => OnSelectedEntryChanged();

            // ══════════════════ DETAIL ══════════════════
            var detailPanel = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 120,
                Padding = new Padding(8, 4, 8, 8),
                BackColor = SystemColors.Control
            };

            _txtDetail = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                Font = new Font("Consolas", 9f),
                BackColor = Color.White,
                WordWrap = true
            };

            var detailButtons = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 28,
                FlowDirection = FlowDirection.LeftToRight,
                Padding = new Padding(0, 2, 0, 2)
            };

            _btnCopy = new Button
            {
                Text = "Copy",
                Width = 80,
                Height = 24,
                FlatStyle = FlatStyle.System
            };
            _btnCopy.Click += (s, e) => CopySelectedLine();

            _btnCopySimilar = new Button
            {
                Text = "Copy all similar",
                Width = 120,
                Height = 24,
                FlatStyle = FlatStyle.System
            };
            _btnCopySimilar.Click += (s, e) => CopyAllSimilar();

            _lblStatus = new Label
            {
                AutoSize = true,
                Padding = new Padding(14, 6, 0, 0),
                ForeColor = SystemColors.GrayText
            };

            detailButtons.Controls.Add(_btnCopy);
            detailButtons.Controls.Add(_btnCopySimilar);
            detailButtons.Controls.Add(_lblStatus);

            detailPanel.Controls.Add(_txtDetail);
            detailPanel.Controls.Add(detailButtons);

            // ══════════════════ COMPOSITION ══════════════════
            Controls.Add(_list);
            Controls.Add(detailPanel);
            Controls.Add(filterBar);
            Controls.Add(topBar);

            // ── populate file list ──
            PopulateFileList();
            if (_cmbFile.Items.Count > 0)
            {
                _cmbFile.SelectedIndex = 0;   // most recent — triggers LoadSelectedFileAsync
            }
            else
            {
                _lblStatus.Text = "No log files found in " + Paths.LogsDir;
            }

            // re-apply filter when any checkbox flips
            _chkError.CheckedChanged += (s, e) => ApplyFilter();
            _chkWarn.CheckedChanged += (s, e) => ApplyFilter();
            _chkInfo.CheckedChanged += (s, e) => ApplyFilter();
            _chkDebug.CheckedChanged += (s, e) => ApplyFilter();
        }

        // ────────────────────────────────────────────────────────────────────────
        //  HELPERS
        // ────────────────────────────────────────────────────────────────────────

        private static CheckBox MakeLevelCheckBox(string text, Color color, int x)
        {
            return new CheckBox
            {
                Text = text,
                Location = new Point(x, 6),
                AutoSize = true,
                Checked = true,
                ForeColor = color,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold)
            };
        }

        private void PopulateFileList()
        {
            _cmbFile.Items.Clear();
            try
            {
                if (!Directory.Exists(Paths.LogsDir)) return;
                var files = Directory.GetFiles(Paths.LogsDir, "*.log")
                    .OrderByDescending(f => File.GetLastWriteTime(f))
                    .ToList();

                foreach (var f in files)
                    _cmbFile.Items.Add(new FileListItem(f));
            }
            catch (Exception ex)
            {
                _lblStatus.Text = "Failed to enumerate log folder: " + ex.Message;
            }
        }

        private void OpenLogsFolder()
        {
            try
            {
                if (Directory.Exists(Paths.LogsDir))
                    System.Diagnostics.Process.Start("explorer.exe", Paths.LogsDir);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Cannot open logs folder: " + ex.Message, "Log Viewer",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private async void LoadSelectedFileAsync()
        {
            if (!(_cmbFile.SelectedItem is FileListItem item)) return;

            _lblStatus.Text = "Parsing " + Path.GetFileName(item.FullPath) + " ...";
            _btnRefresh.Enabled = false;
            _list.Items.Clear();
            _txtDetail.Clear();

            // Parse off the UI thread
            ParsedLog parsed = await Task.Run(() => LogParser.Parse(item.FullPath));

            _parsed = parsed;
            _btnRefresh.Enabled = true;
            PopulateSessionCombo();
            PopulateSourceCombo();
            ApplyFilter();
            _lblStatus.Text =
                $"{parsed.AllEntries.Count:N0} entries, " +
                $"{parsed.Sessions.Count} session(s), " +
                $"🔴 {parsed.ErrorCount}  🟠 {parsed.WarnCount}  🔵 {parsed.InfoCount}  ⚪ {parsed.DebugCount}";
        }

        private void PopulateSessionCombo()
        {
            _suppressFilterEvent = true;
            _cmbSession.Items.Clear();
            _cmbSession.Items.Add(new SessionItem { Label = "All sessions", Session = null });
            foreach (var s in _parsed.Sessions)
                _cmbSession.Items.Add(new SessionItem { Label = s.DisplayLabel, Session = s });
            _cmbSession.SelectedIndex = _parsed.Sessions.Count > 0 ? _parsed.Sessions.Count : 0; // most recent session
            _suppressFilterEvent = false;
        }

        private void PopulateSourceCombo()
        {
            _suppressFilterEvent = true;
            _cmbSource.Items.Clear();
            _cmbSource.Items.Add("All Sources");
            foreach (var src in _parsed.Sources.OrderBy(s => s))
                _cmbSource.Items.Add(src);
            _cmbSource.SelectedIndex = 0;
            _suppressFilterEvent = false;
        }

        private void OnSessionChanged()
        {
            if (_suppressFilterEvent) return;
            _selectedSession = (_cmbSession.SelectedItem as SessionItem)?.Session;
            ApplyFilter();
        }

        // ────────────────────────────────────────────────────────────────────────
        //  FILTERING + RENDERING
        // ────────────────────────────────────────────────────────────────────────

        private void ApplyFilter()
        {
            if (_suppressFilterEvent || _parsed == null) return;

            IEnumerable<LogEntry> q = _parsed.AllEntries;

            // Session
            if (_selectedSession != null)
                q = q.Where(e => e.SessionIndex == _selectedSession.Index);

            // Level
            var allowedLevels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (_chkError.Checked) { allowedLevels.Add("ERROR"); allowedLevels.Add("FATAL"); allowedLevels.Add("CRITICAL"); }
            if (_chkWarn.Checked) { allowedLevels.Add("WARN"); allowedLevels.Add("WARNING"); }
            if (_chkInfo.Checked) { allowedLevels.Add("INFO"); }
            if (_chkDebug.Checked) { allowedLevels.Add("DEBUG"); allowedLevels.Add("TRACE"); }
            q = q.Where(e => allowedLevels.Contains(e.Level));

            // Source
            if (_cmbSource.SelectedIndex > 0)
            {
                string src = _cmbSource.SelectedItem.ToString();
                q = q.Where(e => string.Equals(e.Source, src, StringComparison.OrdinalIgnoreCase));
            }

            // Text search
            string needle = _txtSearch.Text?.Trim();
            if (!string.IsNullOrEmpty(needle))
                q = q.Where(e => e.Message.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0);

            // Group?
            List<LogEntry> display;
            if (_chkGroup.Checked)
                display = LogParser.GroupSimilar(q);
            else
                display = q.ToList();

            RenderList(display);
        }

        private void RenderList(List<LogEntry> entries)
        {
            _list.BeginUpdate();
            _list.Items.Clear();

            foreach (var e in entries)
            {
                var li = new ListViewItem(e.Timestamp.ToString("HH:mm:ss"));
                li.UseItemStyleForSubItems = false;

                var lvlItem = li.SubItems.Add(e.Level);
                lvlItem.ForeColor = ColorForLevel(e.Level);
                lvlItem.Font = new Font(_list.Font, FontStyle.Bold);

                li.SubItems.Add(e.Source);
                li.SubItems.Add(Truncate(e.Message, 200));
                li.SubItems.Add(e.Count > 1 ? "×" + e.Count : "");

                // highlight whole row subtly for error/warn
                if (e.Level == "ERROR" || e.Level == "FATAL" || e.Level == "CRITICAL")
                    li.BackColor = Color.FromArgb(253, 237, 237);
                else if (e.Level == "WARN" || e.Level == "WARNING")
                    li.BackColor = Color.FromArgb(255, 248, 225);

                li.Tag = e;
                _list.Items.Add(li);
            }

            _list.EndUpdate();

            _lblStatus.Text = _list.Items.Count == 0
                ? "No entries match the current filter."
                : $"Showing {_list.Items.Count:N0} of {_parsed.AllEntries.Count:N0} entries.";
        }

        private static Color ColorForLevel(string level)
        {
            switch (level)
            {
                case "ERROR":
                case "FATAL":
                case "CRITICAL":
                    return ClrError;
                case "WARN":
                case "WARNING":
                    return ClrWarn;
                case "INFO":
                    return ClrInfo;
                default:
                    return ClrDebug;
            }
        }

        private static string Truncate(string s, int max)
        {
            if (string.IsNullOrEmpty(s) || s.Length <= max) return s;
            return s.Substring(0, max) + "…";
        }

        // ────────────────────────────────────────────────────────────────────────
        //  SELECTION / DETAIL / COPY
        // ────────────────────────────────────────────────────────────────────────

        private void OnSelectedEntryChanged()
        {
            if (_list.SelectedItems.Count == 0)
            {
                _txtDetail.Clear();
                _btnCopySimilar.Enabled = false;
                return;
            }

            var e = _list.SelectedItems[0].Tag as LogEntry;
            if (e == null) { _txtDetail.Clear(); return; }

            var sb = new StringBuilder();
            sb.AppendLine(e.RawLine);

            if (e.Count > 1 && e.Duplicates != null)
            {
                sb.AppendLine();
                sb.AppendLine($"— This group contains {e.Count} similar entries:");
                int shown = 0;
                foreach (var d in e.Duplicates)
                {
                    sb.AppendLine("   " + d.RawLine);
                    if (++shown >= 5)
                    {
                        sb.AppendLine($"   … and {e.Duplicates.Count - shown} more.");
                        break;
                    }
                }
            }

            _txtDetail.Text = sb.ToString();
            _btnCopySimilar.Enabled = e.Count > 1;
        }

        private void CopySelectedLine()
        {
            if (_list.SelectedItems.Count == 0) return;
            var e = _list.SelectedItems[0].Tag as LogEntry;
            if (e == null) return;
            try { Clipboard.SetText(e.RawLine); _lblStatus.Text = "Copied 1 line."; }
            catch { /* [CLEANUP] Clipboard may be locked by another process — no-op. */ }
        }

        private void CopyAllSimilar()
        {
            if (_list.SelectedItems.Count == 0) return;
            var e = _list.SelectedItems[0].Tag as LogEntry;
            if (e == null) return;

            var sb = new StringBuilder();
            sb.AppendLine(e.RawLine);
            if (e.Duplicates != null)
                foreach (var d in e.Duplicates) sb.AppendLine(d.RawLine);

            try
            {
                Clipboard.SetText(sb.ToString());
                _lblStatus.Text = $"Copied {e.Count} line(s).";
            }
            catch { /* [CLEANUP] Clipboard busy — no-op. */ }
        }

        // ── Combo item wrappers (override ToString so ComboBox renders nicely) ──

        private sealed class FileListItem
        {
            public string FullPath;
            public FileListItem(string fullPath) { FullPath = fullPath; }
            public override string ToString()
            {
                string name = Path.GetFileName(FullPath);
                try { return $"{name}  ({new FileInfo(FullPath).Length / 1024} KB)"; }
                catch { return name; }
            }
        }

        private sealed class SessionItem
        {
            public string Label;
            public LogSession Session;
            public override string ToString() => Label;
        }

        // ════════════════════════════════════════════════════════════════════════
        //  HOW TO OPEN
        // ════════════════════════════════════════════════════════════════════════
        //
        // A ready-made Form launcher — keeps the "single file" promise. Call from a
        // ribbon button or menu item:
        //
        //     LogViewerPanel.ShowWindow();
        //
        public static void ShowWindow()
        {
            var form = new Form
            {
                Text = "MBI — Log Viewer",
                Width = 1200,
                Height = 700,
                StartPosition = FormStartPosition.CenterScreen,
                MinimizeBox = true,
                MaximizeBox = true,
                ShowInTaskbar = true
            };
            form.Controls.Add(new LogViewerPanel());
            form.Show();   // non-modal so Excel remains usable
        }
    }
}