using mbiXaddin.Core;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Telemetry;
using Microsoft.Office.Tools.Ribbon;
using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Linq;
using Excel = Microsoft.Office.Interop.Excel;

namespace mbiXaddin.Features.Redundancy
{
    public sealed class RedundancyCommand : IDisposable
    {
        private const string SourceName = "Redundancy";

        private readonly ILoggerService _logger;
        private readonly ITelemetryService _telemetry;
        private readonly IAddinState _state;
        private readonly RibbonButton _button;
        private readonly SynchronizationContext _uiContext;

        private CancellationTokenSource _cts;
        private volatile bool _isRunning;

        public RedundancyCommand(
            ILoggerService logger,
            ITelemetryService telemetry,
            IAddinState state,
            RibbonButton button)
        {
            _logger = logger;
            _telemetry = telemetry;
            _state = state;
            _button = button;
            _uiContext = SynchronizationContext.Current;
        }

        public async Task ExecuteAsync()
        {
            if (_isRunning)
            {
                MessageBox.Show("Redundancy analysis is already running.", "mbiX",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            _isRunning = true;
            _cts = new CancellationTokenSource();
            var ct = _cts.Token;

            Excel.Application app = Globals.ThisAddIn.Application;
            ReadResult readResult = null;
            RedundancyResult engineResult = null;

            try
            {
                _button.Enabled = false;
                _telemetry?.TrackEvent("Redundancy_Start", SourceName, "User started redundancy analysis");

                // ════════════════════════════════════════
                //  STEP 1: Read data
                // ════════════════════════════════════════
                app.StatusBar = "mbiX: Reading schedule data...";
                readResult = RedundancyExcelReader.ReadFromActiveWorkbook(app);

                // ════════════════════════════════════════
                //  STEP 2: Run engine
                // ════════════════════════════════════════
                var engine = new RedundancyEngine();
                Action<RedundancyProgress> onProgress = p =>
                {
                    _uiContext?.Post(_ =>
                    {
                        try { app.StatusBar = $"mbiX [{p.Phase}]: {p.Message} ({p.Percent}%)"; }
                        catch { }
                    }, null);
                };

                engineResult = await Task.Run(() =>
                    engine.Execute(
                        readResult.Relations,
                        readResult.Activities,
                        readResult.ActivityCount,
                        readResult.CalendarNames,
                        readResult.ActivityIdToIndex,
                        ct,
                        onProgress),
                    ct);

                // ════════════════════════════════════════
                //  STEP 3 & 4: Write back
                // ════════════════════════════════════════
                app.StatusBar = "mbiX: Writing results...";
                RedundancyExcelReader.WriteResults(app, readResult, engine.GetRelations());

                // ════════════════════════════════════════
                //  STEP 5: Detailed Report & Loops
                // ════════════════════════════════════════
                string loopAlertMsg = "";
                if (engineResult.HasCycle && engineResult.AllLoops != null)
                {
                    int loopCount = engineResult.AllLoops.Count;

                    // 1. Build detailed string for the Log file
                    string logLoopDetails = $"Detected {loopCount} circular logic loop(s). Activities involved:\n";
                    for (int i = 0; i < loopCount; i++)
                    {
                        var loop = engineResult.AllLoops[i];
                        string startNode = loop[0];
                        string pathStr = string.Join(" ➔ ", loop);
                        logLoopDetails += $"Loop #{i + 1}: (Start of Loop) {pathStr} ➔ (Back to start: {startNode})\n";
                    }
                    _logger?.LogWarning(logLoopDetails, SourceName);

                    // 2. Build summary string for the MessageBox
                    string uiLoopDetails = "";
                    int displayLimit = Math.Min(loopCount, 5);
                    for (int i = 0; i < displayLimit; i++)
                    {
                        var loop = engineResult.AllLoops[i];
                        string startNode = loop[0];
                        string pathStr = string.Join(" ➔ ", loop);
                        uiLoopDetails += $"   • Loop {i + 1}: (Start) {pathStr} ➔ (Back to: {startNode})\n";
                    }
                    if (loopCount > 5) uiLoopDetails += $"   • ... and {loopCount - 5} more loops (Check Log File).\n";

                    loopAlertMsg =
                        $"⚠️ WARNING: {loopCount} CIRCULAR LOGIC LOOP(S) DETECTED!\n" +
                        $"The tool intelligently bypassed the loops to complete the analysis.\n\n" +
                        $"📌 Loops Found (Check Log file for full details):\n" +
                        $"{uiLoopDetails}\n" +
                        $"━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━\n";
                }

                _logger?.LogInfo(engineResult.Summary, SourceName);
                _telemetry?.TrackEvent("Redundancy_Complete", SourceName,
                    $"Deleted: {engineResult.SamePairDeleted + engineResult.TransitiveDeleted}, Loops: {(engineResult.AllLoops?.Count ?? 0)}");

                string msg =
                    (engineResult.HasCycle ? loopAlertMsg : $"✅ Redundancy Analysis Complete\n━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━\n") +
                    $"Activities analyzed:     {engineResult.TotalActivities:N0}\n" +
                    $"Relations analyzed:      {engineResult.TotalRelations:N0}\n" +
                    $"━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━\n" +
                    $"Same-pair redundant:     {engineResult.SamePairDeleted:N0}\n" +
                    $"Transitive redundant:    {engineResult.TransitiveDeleted:N0}\n" +
                    $"Calendar review:         {engineResult.CalendarReview:N0}\n" +
                    $"━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━\n" +
                    $"Total flagged (Y):       {engineResult.SamePairDeleted + engineResult.TransitiveDeleted:N0}\n" +
                    $"Total for review:        {engineResult.CalendarReview:N0}\n" +
                    $"Clean relations kept:    {engineResult.Kept:N0}\n" +
                    $"━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━\n" +
                    $"Time elapsed:            {engineResult.Elapsed.TotalSeconds:F2}s\n\n" +
                    $"Delete flags and override reasons have been written to the '{readResult.PredSheetName}' sheet.";

                MessageBoxIcon icon = engineResult.HasCycle ? MessageBoxIcon.Warning : MessageBoxIcon.Information;
                MessageBox.Show(msg, "mbiX — Redundancy Analysis", MessageBoxButtons.OK, icon);
            }
            catch (OperationCanceledException)
            {
                app.StatusBar = "mbiX: Redundancy analysis cancelled.";
            }
            catch (Exception ex)
            {
                app.StatusBar = "";
                _logger?.LogError("Redundancy analysis failed.", ex, SourceName);
                MessageBox.Show("An unexpected error occurred:\n\n" + ex.Message, "mbiX — Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                _isRunning = false;
                _button.Enabled = true;
                _cts?.Dispose();
                _cts = null;
                _ = Task.Delay(3000).ContinueWith(_ => {
                    _uiContext?.Post(__ => { try { app.StatusBar = false; } catch { } }, null);
                });
            }
        }

        public void Cancel() => _cts?.Cancel();
        public void Dispose() { _cts?.Cancel(); _cts?.Dispose(); }
    }
}