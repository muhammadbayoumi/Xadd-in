/* ========================================================================================================
 * FILE: SyncLogPanel.cs
 * NAMESPACE: mbiXaddin.UI.TaskPane.Views
 * --------------------------------------------------------------------------------------------------------
 * Smart log viewer — reads the current day's log file and displays entries
 * with color-coded severity, source filtering, text search, and auto-scroll.
 *
 * LOG FORMAT (from LoggerService):
 *   [HH:mm:ss.fff] [LEVEL] [Source] Message
 *   [09:57:05.358] [INFO ] [Services] >>> Core Orchestration: Starting <<<
 *
 * FEATURES:
 *   - Color-coded rows: INFO=gray, WARN=orange, ERROR=red, DEBUG=dim, FATAL=red bold
 *   - Filter by level (All / INFO / WARN / ERROR / DEBUG)
 *   - Filter by source (All / Bootstrapper / SyncManager / LicenseService / ...)
 *   - Text search (highlights matches)
 *   - Refresh + auto-scroll to bottom
 *   - Stack trace lines indented and dimmed
 * ======================================================================================================== */

using mbiXaddin.Core;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace mbiXaddin.UI.TaskPane.Views
{
    public sealed class SyncLogPanel : UserControl
    {
        // ── Controls ──
        private readonly ComboBox _cmbLevel;
        private readonly ComboBox _cmbSource;
        private readonly TextBox _txtSearch;
        private readonly Button _btnRefresh;
        private readonly RichTextBox _rtbLog;
        private readonly Label _lblStatus;

        // ── Data ──
        private List<LogEntry> _allEntries = new List<LogEntry>();

        // ── Regex for parsing log lines ──
        private static readonly Regex LogPattern = new Regex(
            @"^\[(\d{2}:\d{2}:\d{2}\.\d{3})\]\s+\[(\w+\s*)\]\s+\[([^\]]+)\]\s+(.*)",
            RegexOptions.Compiled);

        // ── Theme ──
        private static readonly Color BgDark = Color.FromArgb(30, 30, 30);
        private static readonly Color BgToolbar = Color.FromArgb(45, 45, 48);
        private static readonly Color TextDefault = Color.FromArgb(212, 212, 212);
        private static readonly Color TextInfo = Color.FromArgb(180, 180, 180);
        private static readonly Color TextDebug = Color.FromArgb(120, 120, 120);
        private static readonly Color TextWarn = Color.FromArgb(227, 168, 52);
        private static readonly Color TextError = Color.FromArgb(244, 71, 71);
        private static readonly Color TextFatal = Color.FromArgb(255, 50, 50);
        private static readonly Color TextTrace = Color.FromArgb(100, 100, 100);
        private static readonly Color TextStack = Color.FromArgb(90, 90, 90);
        private static readonly Color AccentBlue = Color.FromArgb(0, 122, 204);

        // ════════════════════════════════════════════════════════════
        // CONSTRUCTOR
        // ════════════════════════════════════════════════════════════

        public SyncLogPanel()
        {
            SuspendLayout();
            Dock = DockStyle.Fill;
            BackColor = BgDark;

            // ── Toolbar ──
            var toolbar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 64,
                BackColor = BgToolbar,
                Padding = new Padding(8, 6, 8, 6)
            };

            // Row 1: Level + Source
            var lblLevel = CreateToolbarLabel("Level:", 8, 8);
            _cmbLevel = CreateCombo(50, 5, 90);
            _cmbLevel.Items.AddRange(new object[] { "All", "INFO", "WARN", "ERROR", "DEBUG", "FATAL", "TRACE" });
            _cmbLevel.SelectedIndex = 0;
            _cmbLevel.SelectedIndexChanged += (s, e) => ApplyFilters();

            var lblSource = CreateToolbarLabel("Source:", 150, 8);
            _cmbSource = CreateCombo(200, 5, 130);
            _cmbSource.Items.Add("All");
            _cmbSource.SelectedIndex = 0;
            _cmbSource.SelectedIndexChanged += (s, e) => ApplyFilters();

            // Row 2: Search + Refresh
            var lblSearch = CreateToolbarLabel("Search:", 8, 36);
            _txtSearch = new TextBox
            {
                Location = new Point(50, 34),
                Width = 210,
                Height = 22,
                Font = new Font("Segoe UI", 8.25f),
                BackColor = Color.FromArgb(60, 60, 60),
                ForeColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };
            _txtSearch.TextChanged += (s, e) => ApplyFilters();

            _btnRefresh = new Button
            {
                Text = "⟳ Refresh",
                Location = new Point(270, 33),
                Width = 75,
                Height = 24,
                FlatStyle = FlatStyle.Flat,
                BackColor = AccentBlue,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            _btnRefresh.FlatAppearance.BorderSize = 0;
            _btnRefresh.Click += (s, e) => LoadAndDisplay();

            toolbar.Controls.AddRange(new Control[]
            {
                lblLevel, _cmbLevel, lblSource, _cmbSource,
                lblSearch, _txtSearch, _btnRefresh
            });

            // ── Status bar ──
            _lblStatus = new Label
            {
                Dock = DockStyle.Bottom,
                Height = 22,
                BackColor = BgToolbar,
                ForeColor = TextDefault,
                Font = new Font("Segoe UI", 8f),
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(8, 0, 0, 0),
                Text = "Ready"
            };

            // ── Log display ──
            _rtbLog = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                BackColor = BgDark,
                ForeColor = TextDefault,
                Font = new Font("Consolas", 9f),
                WordWrap = false,
                ScrollBars = RichTextBoxScrollBars.Both,
                DetectUrls = false
            };

            Controls.Add(_rtbLog);
            Controls.Add(_lblStatus);
            Controls.Add(toolbar);

            ResumeLayout(true);
        }

        // ════════════════════════════════════════════════════════════
        // PUBLIC: Load log file
        // ════════════════════════════════════════════════════════════

        public void LoadAndDisplay()
        {
            _allEntries.Clear();
            _cmbSource.Items.Clear();
            _cmbSource.Items.Add("All");

            string logPath = GetTodayLogPath();
            if (logPath == null || !File.Exists(logPath))
            {
                _lblStatus.Text = "No log file found for today.";
                _rtbLog.Clear();
                _rtbLog.AppendText("No log file found.\n\nExpected: " + (logPath ?? "unknown"));
                return;
            }

            try
            {
                // Read with sharing (log file may be open by LoggerService)
                string[] lines;
                using (var fs = new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var sr = new StreamReader(fs))
                {
                    lines = sr.ReadToEnd().Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
                }

                // Parse lines
                LogEntry current = null;
                var sources = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                foreach (var line in lines)
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;

                    var match = LogPattern.Match(line);
                    if (match.Success)
                    {
                        // New log entry
                        if (current != null) _allEntries.Add(current);

                        current = new LogEntry
                        {
                            Time = match.Groups[1].Value,
                            Level = match.Groups[2].Value.Trim(),
                            Source = match.Groups[3].Value.Trim(),
                            Message = match.Groups[4].Value
                        };
                        sources.Add(current.Source);
                    }
                    else if (current != null)
                    {
                        // Continuation line (stack trace, etc.)
                        current.Message += "\n" + line;
                    }
                }
                if (current != null) _allEntries.Add(current);

                // Populate source filter
                foreach (var src in sources.OrderBy(s => s))
                    _cmbSource.Items.Add(src);
                _cmbSource.SelectedIndex = 0;

                ApplyFilters();
            }
            catch (Exception ex)
            {
                _lblStatus.Text = "Error reading log: " + ex.Message;
                _rtbLog.Clear();
                _rtbLog.AppendText("Error: " + ex.Message);
            }
        }

        // ════════════════════════════════════════════════════════════
        // FILTER + RENDER
        // ════════════════════════════════════════════════════════════

        private void ApplyFilters()
        {
            string levelFilter = _cmbLevel.SelectedItem?.ToString();
            string sourceFilter = _cmbSource.SelectedItem?.ToString();
            string searchText = _txtSearch.Text?.Trim();

            var filtered = _allEntries.AsEnumerable();

            // Level filter
            if (!string.IsNullOrEmpty(levelFilter) && levelFilter != "All")
                filtered = filtered.Where(e =>
                    string.Equals(e.Level, levelFilter, StringComparison.OrdinalIgnoreCase));

            // Source filter
            if (!string.IsNullOrEmpty(sourceFilter) && sourceFilter != "All")
                filtered = filtered.Where(e =>
                    string.Equals(e.Source, sourceFilter, StringComparison.OrdinalIgnoreCase));

            // Text search
            if (!string.IsNullOrEmpty(searchText))
                filtered = filtered.Where(e =>
                    e.Message.IndexOf(searchText, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    e.Source.IndexOf(searchText, StringComparison.OrdinalIgnoreCase) >= 0);

            var list = filtered.ToList();
            RenderEntries(list);
            _lblStatus.Text = $"{list.Count} of {_allEntries.Count} entries  |  {GetTodayLogPath() ?? "—"}";
        }

        private void RenderEntries(List<LogEntry> entries)
        {
            _rtbLog.SuspendLayout();
            _rtbLog.Clear();

            foreach (var entry in entries)
            {
                // Time
                AppendColored($"[{entry.Time}] ", TextDebug);

                // Level
                Color levelColor = GetLevelColor(entry.Level);
                string levelPad = entry.Level.PadRight(5);
                AppendColored($"[{levelPad}] ", levelColor);

                // Source
                AppendColored($"[{entry.Source}] ", AccentBlue);

                // Message (may contain newlines for stack traces)
                var msgLines = entry.Message.Split('\n');
                AppendColored(msgLines[0], levelColor);
                _rtbLog.AppendText("\n");

                // Stack trace lines (indented, dimmed)
                for (int i = 1; i < msgLines.Length; i++)
                {
                    AppendColored("         " + msgLines[i], TextStack);
                    _rtbLog.AppendText("\n");
                }
            }

            // Auto-scroll to bottom
            if (_rtbLog.TextLength > 0)
            {
                _rtbLog.SelectionStart = _rtbLog.TextLength;
                _rtbLog.ScrollToCaret();
            }

            _rtbLog.ResumeLayout();
        }

        // ════════════════════════════════════════════════════════════
        // HELPERS
        // ════════════════════════════════════════════════════════════

        private void AppendColored(string text, Color color)
        {
            int start = _rtbLog.TextLength;
            _rtbLog.AppendText(text);
            _rtbLog.Select(start, text.Length);
            _rtbLog.SelectionColor = color;
            _rtbLog.SelectionLength = 0;
        }

        private static Color GetLevelColor(string level)
        {
            switch (level.ToUpperInvariant())
            {
                case "INFO": return TextInfo;
                case "DEBUG": return TextDebug;
                case "WARN": return TextWarn;
                case "ERROR": return TextError;
                case "FATAL": return TextFatal;
                case "TRACE": return TextTrace;
                default: return TextDefault;
            }
        }

        private static string GetTodayLogPath()
        {
            try
            {
                string fileName = $"{Identity.ProductCode}_{DateTime.Today:yyyyMMdd}.log";
                return Path.Combine(Paths.LogsDir, fileName);
            }
            catch { return null; }
        }

        private static Label CreateToolbarLabel(string text, int x, int y)
        {
            return new Label
            {
                Text = text,
                Location = new Point(x, y),
                AutoSize = true,
                ForeColor = TextDefault,
                Font = new Font("Segoe UI", 8f),
                BackColor = Color.Transparent
            };
        }

        private static ComboBox CreateCombo(int x, int y, int width)
        {
            return new ComboBox
            {
                Location = new Point(x, y),
                Width = width,
                Height = 22,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 8.25f),
                BackColor = Color.FromArgb(60, 60, 60),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
        }

        // ════════════════════════════════════════════════════════════
        // LOG ENTRY MODEL
        // ════════════════════════════════════════════════════════════

        private sealed class LogEntry
        {
            public string Time { get; set; }
            public string Level { get; set; }
            public string Source { get; set; }
            public string Message { get; set; }
        }
    }
}