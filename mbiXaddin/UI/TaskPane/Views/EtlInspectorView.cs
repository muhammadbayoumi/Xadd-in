/* ========================================================================================================
 * FILE: EtlInspectorView.cs
 * NAMESPACE: mbiXaddin.UI.TaskPane.Views
 * --------------------------------------------------------------------------------------------------------
 * ETL Inspector — select any table and see the complete data pipeline:
 *   1. Source: where data comes from (URL, region, license, version)
 *   2. Column Mapping: how raw TSV headers map to schema columns
 *   3. Transforms: what processing is applied to each value
 *   4. Pipeline: step-by-step flow from download to database
 *
 * Uses MetadataRegistry to read all metadata — no DB queries needed.
 * Async loading with spinner. SystemColors for native look.
 * ======================================================================================================== */

using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Models;
using mbiXaddin.Infrastructure.Services;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace mbiXaddin.UI.TaskPane.Views
{
    public sealed class EtlInspectorView : UserControl, IActivatable
    {
        private readonly MetadataRegistry _registry;

        private readonly ComboBox _cmbEntity;
        private readonly Panel _contentPanel;
        private readonly Label _spinner;
        private bool _loading;

        // ════════════════════════════════════════════════════════════
        // CONSTRUCTOR
        // ════════════════════════════════════════════════════════════

        public EtlInspectorView(MetadataRegistry registry)
        {
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));

            Dock = DockStyle.Fill;
            BackColor = SystemColors.Window;

            // ── Header ──
            var header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 50,
                Padding = new Padding(12, 8, 12, 4),
                BackColor = SystemColors.Window
            };

            header.Controls.Add(new Label
            {
                Text = "Entity:",
                Location = new Point(12, 14),
                AutoSize = true,
                Font = SystemFonts.MessageBoxFont,
                ForeColor = SystemColors.ControlText
            });

            _cmbEntity = new ComboBox
            {
                Location = new Point(60, 11),
                Width = 260,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = SystemFonts.MessageBoxFont,
                FlatStyle = FlatStyle.System
            };
            _cmbEntity.SelectedIndexChanged += async (s, e) => await LoadEntityAsync();
            header.Controls.Add(_cmbEntity);

            var sep = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = SystemColors.ControlLight };

            // ── Spinner ──
            _spinner = new Label
            {
                Text = "●  Loading...",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font(SystemFonts.MessageBoxFont.FontFamily, 11f),
                ForeColor = SystemColors.Highlight,
                Visible = false
            };

            // ── Content ──
            _contentPanel = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                Padding = new Padding(12, 8, 12, 8),
                BackColor = SystemColors.Window
            };

            Controls.Add(_contentPanel);
            Controls.Add(_spinner);
            Controls.Add(sep);
            Controls.Add(header);
        }

        // ════════════════════════════════════════════════════════════
        // IActivatable
        // ════════════════════════════════════════════════════════════

        public async void OnActivated()
        {
            await LoadEntityListAsync();
        }

        // ════════════════════════════════════════════════════════════
        // LOAD ENTITY LIST
        // ════════════════════════════════════════════════════════════

        private async Task LoadEntityListAsync()
        {

            if (_loading) return;   // ← أضف هذا
            _loading = true;        // ← أضف هذا
            // DEBUG: check registry state
            string debugInfo = "";

            var entities = await Task.Run(() =>
            {
                try
                {
                    if (_registry == null)
                    {
                        debugInfo = "ERROR: _registry is NULL";
                        return new List<string>();
                    }

                    int count = _registry.Count;
                    var all = _registry.GetAll();
                    var keys = _registry.GetAllKeys();

                    debugInfo = $"Registry.Count={count}, GetAll()={all.Count}, Keys={keys.Count}\n" +
                                $"Diagnostics: {_registry.GetDiagnostics()}";

                    if (all.Count == 0)
                        return new List<string>();

                    return all.OrderBy(c => c.EntityKey)
                        .Select(c => c.EntityKey)
                        .ToList();
                }
                catch (Exception ex)
                {
                    debugInfo = $"EXCEPTION: {ex.Message}";
                    return new List<string>();
                }
            });

            Action updateUi = () =>
            {
                _cmbEntity.Items.Clear();
                foreach (var e in entities) _cmbEntity.Items.Add(e);

                if (_cmbEntity.Items.Count > 0)
                    _cmbEntity.SelectedIndex = 0;
                else
                {
                    _contentPanel.Controls.Clear();
                    _contentPanel.Controls.Add(new Label
                    {
                        Text = $"No entities found.\n\n{debugInfo}\n\nRun a data sync first.",
                        Dock = DockStyle.Fill,
                        TextAlign = ContentAlignment.TopLeft,
                        Font = SystemFonts.MessageBoxFont,
                        ForeColor = SystemColors.GrayText,
                        Padding = new Padding(12)
                    });
                }
                _loading = false;
            };

            if (InvokeRequired) BeginInvoke(updateUi);
            else updateUi();
        }        // ════════════════════════════════════════════════════════════
        // LOAD ENTITY ETL DETAILS
        // ════════════════════════════════════════════════════════════

        private async Task LoadEntityAsync()
        {
            if (_loading) return;
            string entityKey = _cmbEntity.SelectedItem?.ToString();
            if (string.IsNullOrEmpty(entityKey)) return;

            _loading = true;
            ShowSpinner(true);

            var data = await Task.Run(() => CollectEtlData(entityKey));

            Action updateUi = () =>
            {
                BuildContent(data);
                ShowSpinner(false);
                _loading = false;
            };

            if (InvokeRequired) BeginInvoke(updateUi);
            else updateUi();
        }

        private void ShowSpinner(bool show)
        {
            Action act = () => { _spinner.Visible = show; _contentPanel.Visible = !show; };
            if (InvokeRequired) BeginInvoke(act);
            else act();
        }

        // ════════════════════════════════════════════════════════════
        // COLLECT DATA (background)
        // ════════════════════════════════════════════════════════════

        private EtlData CollectEtlData(string entityKey)
        {
            var data = new EtlData { EntityKey = entityKey };

            try
            {
                var ctx = _registry.Get(entityKey);
                if (ctx == null) { data.Error = "Entity not found in registry."; return data; }

                var def = ctx.Definition;
                data.DisplayName = def?.DISPLAY_NAME ?? entityKey;
                data.EntityType = def?.ENTITY_TYPE?.ToString() ?? "—";
                data.Strategy = def?.STORAGE_STRATEGY.ToString() ?? "—";
                data.LicenseTier = def?.LICENSE_TIER.ToString() ?? "—";
                data.IsActive = ctx.IsActive;
                data.ColumnCount = ctx.HasColumns ? ctx.Columns.Count : 0;

                // PK
                var pk = ctx.PrimaryKeyColumn;
                data.PrimaryKey = pk != null ? $"{pk.ATTRIBUTE_KEY} ({pk.DATA_TYPE})" : "None";

                // Sources
                if (ctx.Sources != null)
                {
                    foreach (var src in ctx.Sources)
                    {
                        data.Sources.Add(new SourceInfo
                        {
                            SourceKey = src.SOURCE_KEY,
                            ProfileKey = src.PROFILE_KEY,
                            Region = string.IsNullOrEmpty(src.SOURCE_REGION) ? "GLOBAL" : src.SOURCE_REGION,
                            Uri = src.SOURCE_URI ?? "—",
                            Version = src.VERSION_TAG ?? "—",
                            License = src.MIN_LICENSE_REQ.ToString(),
                            IsActive = src.IS_ACTIVE,
                            Label = src.DISPLAY_LABEL ?? src.SOURCE_KEY
                        });
                    }
                }

                // Mappings (per profile)
                if (ctx.Maps != null)
                {
                    foreach (var kv in ctx.Maps)
                    {
                        string profileKey = kv.Key;
                        var mappings = kv.Value;
                        if (mappings == null) continue;

                        foreach (var map in mappings)
                        {
                            data.Mappings.Add(new MappingInfo
                            {
                                ProfileKey = profileKey,
                                TargetCol = map.TARGET_ATTRIBUTE_KEY,
                                SourceType = map.SOURCE_TYPE.ToString(),
                                MatchMode = map.MATCH_MODE.ToString(),
                                Expression = map.SOURCE_EXPRESSION ?? "—",
                                Transform = map.TRANSFORM_CHAIN ?? "—",
                                HasTransform = map.HasTransform
                            });
                        }
                    }
                }

                // Columns with semantic roles
                if (ctx.HasColumns)
                {
                    foreach (var col in ctx.Columns.OrderBy(c => c.ORDINAL_POS))
                    {
                        if (col.SEMANTIC_ROLE != SemanticRole.NONE)
                        {
                            data.SemanticColumns.Add(new SemanticInfo
                            {
                                Column = col.ATTRIBUTE_KEY,
                                Role = col.SEMANTIC_ROLE.ToString(),
                                DataType = col.DATA_TYPE.ToString()
                            });
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                data.Error = ex.Message;
            }

            return data;
        }

        // ════════════════════════════════════════════════════════════
        // BUILD UI
        // ════════════════════════════════════════════════════════════

        private void BuildContent(EtlData data)
        {
            _contentPanel.SuspendLayout();
            _contentPanel.Controls.Clear();
            int y = 0;

            if (!string.IsNullOrEmpty(data.Error))
            {
                y = AddSection("Error", y);
                y = AddRow("Details", data.Error, Color.FromArgb(205, 49, 49), y);
                _contentPanel.ResumeLayout(true);
                return;
            }

            // ── Entity Definition ──
            y = AddSection("Entity Definition", y);
            y = AddRow("Entity", data.EntityKey, SystemColors.Highlight, y);
            y = AddRow("Display", data.DisplayName, SystemColors.ControlText, y);
            y = AddRow("Type", data.EntityType, SystemColors.ControlText, y);
            y = AddRow("Strategy", data.Strategy, SystemColors.ControlText, y);
            y = AddRow("License", data.LicenseTier, SystemColors.ControlText, y);
            y = AddRow("Primary Key", data.PrimaryKey, SystemColors.ControlText, y);
            y = AddRow("Columns", data.ColumnCount.ToString(), SystemColors.ControlText, y);
            y += 6;

            // ── Sources ──
            y = AddSection($"Sources ({data.Sources.Count})", y);
            if (data.Sources.Count == 0)
            {
                y = AddRow("", "No active sources — table will be empty after sync.", Color.FromArgb(215, 130, 20), y);
            }
            else
            {
                foreach (var src in data.Sources)
                {
                    Color activeColor = src.IsActive ? Color.FromArgb(16, 137, 62) : Color.FromArgb(205, 49, 49);
                    y = AddRow("Source", $"● {src.Label}", activeColor, y);
                    y = AddRow("Profile", src.ProfileKey, SystemColors.ControlText, y);
                    y = AddRow("Region", src.Region, SystemColors.ControlText, y);
                    y = AddRow("Version", src.Version, SystemColors.ControlText, y);
                    y = AddRow("License", src.License, SystemColors.ControlText, y);

                    // Truncate long URLs
                    string uri = src.Uri.Length > 55 ? src.Uri.Substring(0, 52) + "..." : src.Uri;
                    y = AddRow("URI", uri, SystemColors.GrayText, y);
                    y += 4;
                }
            }
            y += 4;

            // ── Column Mappings ──
            y = AddSection($"Column Mappings ({data.Mappings.Count})", y);
            if (data.Mappings.Count == 0)
            {
                y = AddRow("", "No mappings defined.", SystemColors.GrayText, y);
            }
            else
            {
                // Group by profile
                var grouped = data.Mappings.GroupBy(m => m.ProfileKey);
                foreach (var group in grouped)
                {
                    y = AddRow("Profile", group.Key, SystemColors.Highlight, y);

                    foreach (var map in group)
                    {
                        string arrow = map.SourceType == "Constant"
                            ? $"= \"{map.Expression}\""
                            : map.SourceType == "Context"
                                ? $"← context.{map.Expression}"
                                : $"← \"{map.Expression}\"";

                        string line = $"{map.TargetCol}  {arrow}";
                        y = AddRow("", line, SystemColors.ControlText, y);

                        // Show transform if present
                        if (map.HasTransform)
                        {
                            y = AddRow("", $"  ↳ Transform: {map.Transform}", Color.FromArgb(120, 120, 180), y);
                        }

                        // Show match mode if not Exact
                        if (map.SourceType == "Header" && map.MatchMode != "Exact")
                        {
                            y = AddRow("", $"  ↳ Match: {map.MatchMode}", SystemColors.GrayText, y);
                        }
                    }
                    y += 4;
                }
            }
            y += 4;

            // ── Semantic Roles ──
            if (data.SemanticColumns.Count > 0)
            {
                y = AddSection($"Engine Columns ({data.SemanticColumns.Count})", y);
                foreach (var sc in data.SemanticColumns)
                {
                    y = AddRow(sc.Role, $"{sc.Column} ({sc.DataType})", SystemColors.Highlight, y);
                }
                y += 4;
            }

            // ── Pipeline Summary ──
            y = AddSection("Pipeline Steps", y);
            int step = 1;
            y = AddRow($"Step {step++}", "Download TSV from SOURCE_URI", SystemColors.ControlText, y);
            y = AddRow($"Step {step++}", $"Parse {data.ColumnCount} columns from raw headers", SystemColors.ControlText, y);
            y = AddRow($"Step {step++}", $"Apply {data.Mappings.Count} column mapping(s)", SystemColors.ControlText, y);

            int transforms = data.Mappings.Count(m => m.HasTransform);
            if (transforms > 0)
                y = AddRow($"Step {step++}", $"Run {transforms} transform chain(s)", SystemColors.ControlText, y);

            y = AddRow($"Step {step++}", "Validate mandatory fields & data types", SystemColors.ControlText, y);
            y = AddRow($"Step {step++}", $"BulkInsert via {data.Strategy}", SystemColors.ControlText, y);
            y = AddRow($"Step {step++}", "Update _SYS_SYNC_STATE", SystemColors.ControlText, y);

            _contentPanel.ResumeLayout(true);
        }

        // ════════════════════════════════════════════════════════════
        // ROW BUILDERS
        // ════════════════════════════════════════════════════════════

        private int AddSection(string title, int y)
        {
            _contentPanel.Controls.Add(new Label
            {
                Text = title,
                Location = new Point(0, y),
                Size = new Size(_contentPanel.ClientSize.Width - 24, 20),
                Font = new Font(SystemFonts.MessageBoxFont.FontFamily, 8.75f, FontStyle.Bold),
                ForeColor = SystemColors.ControlText,
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top
            });
            y += 20;

            _contentPanel.Controls.Add(new Panel
            {
                Location = new Point(0, y),
                Size = new Size(_contentPanel.ClientSize.Width - 24, 1),
                BackColor = SystemColors.ControlLight,
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top
            });
            return y + 5;
        }

        private int AddRow(string label, string value, Color valueColor, int y)
        {
            if (!string.IsNullOrEmpty(label))
            {
                _contentPanel.Controls.Add(new Label
                {
                    Text = label,
                    Location = new Point(4, y),
                    Size = new Size(75, 18),
                    Font = SystemFonts.MessageBoxFont,
                    ForeColor = SystemColors.GrayText,
                    TextAlign = ContentAlignment.MiddleLeft
                });
            }

            int valueX = string.IsNullOrEmpty(label) ? 16 : 82;
            _contentPanel.Controls.Add(new Label
            {
                Text = value ?? "—",
                Location = new Point(valueX, y),
                Size = new Size(_contentPanel.ClientSize.Width - valueX - 24, 18),
                Font = SystemFonts.MessageBoxFont,
                ForeColor = valueColor,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top
            });
            return y + 19;
        }

        // ════════════════════════════════════════════════════════════
        // DATA MODELS
        // ════════════════════════════════════════════════════════════

        private sealed class EtlData
        {
            public string EntityKey, DisplayName, EntityType, Strategy, LicenseTier, PrimaryKey, Error;
            public bool IsActive;
            public int ColumnCount;
            public List<SourceInfo> Sources = new List<SourceInfo>();
            public List<MappingInfo> Mappings = new List<MappingInfo>();
            public List<SemanticInfo> SemanticColumns = new List<SemanticInfo>();
        }

        private sealed class SourceInfo
        {
            public string SourceKey, ProfileKey, Region, Uri, Version, License, Label;
            public bool IsActive;
        }

        private sealed class MappingInfo
        {
            public string ProfileKey, TargetCol, SourceType, MatchMode, Expression, Transform;
            public bool HasTransform;
        }

        private sealed class SemanticInfo
        {
            public string Column, Role, DataType;
        }
    }
}