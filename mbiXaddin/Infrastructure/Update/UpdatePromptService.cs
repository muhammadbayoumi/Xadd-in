/* ========================================================================================================
 * FILE: UpdatePromptService.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Update
 * --------------------------------------------------------------------------------------------------------
 * Extracted from Bootstrapper.FinalizeStartup() to separate update UI logic from boot pipeline.
 *
 * RESPONSIBILITIES:
 *   1. RouteUpdateResult()        — classify update type (required / normal) after check
 *   2. ShowUpdatePromptIfNeeded() — display the appropriate UI prompt on the UI thread
 *
 * DESIGN:
 *   - Pure UI/decision logic — no pipeline dependencies, no network calls.
 *   - Bootstrapper calls RouteUpdateResult() in the background pipeline (after update check).
 *   - Bootstrapper calls ShowUpdatePromptIfNeeded() in FinalizeStartup (on UI thread).
 *   - All state mutations go through IAddinState (no direct static fields).
 *
 * PIPELINE SAFETY:
 *   This class does NOT affect pipeline ordering. The license check (Stage 3a) still completes
 *   before data sync (Stage 4). This class only runs AFTER the pipeline finishes.
 * ======================================================================================================== */

using mbiXaddin.Core;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.UI.TaskPane;
using System;

namespace mbiXaddin.Infrastructure.Update
{
    /// <summary>
    /// Handles update classification and user-facing prompts.
    /// Registered as a transient — created by Bootstrapper when needed.
    /// </summary>
    public sealed class UpdatePromptService
    {
        private const string SourceName = "UpdatePrompt";

        private readonly IAddinState _state;
        private readonly ILoggerService _logger;

        public UpdatePromptService(IAddinState state, ILoggerService logger)
        {
            _state = state;
            _logger = logger;
        }

        // ════════════════════════════════════════════════════════════
        // STEP 1: Route — called in background pipeline after update check
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// Classifies the update result and sets the appropriate state flags.
        /// Called from RunEnginePipelineAsync after Stage 3b completes.
        /// Does NOT show any UI — that happens in ShowUpdatePromptIfNeeded.
        /// </summary>
        public void RouteUpdateResult(UpdateCheckResult result)
        {
            if (result == null || !result.IsUpdateAvailable) return;

            if (result.IsRequired)
                _logger?.LogInfo("Required update detected. Ribbon will be locked.", SourceName);
            else
                _logger?.LogInfo("Normal update available. Ribbon button updated.", SourceName);
        }

        // ════════════════════════════════════════════════════════════
        // STEP 2: Prompt — called in FinalizeStartup on the UI thread
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// Shows the appropriate update prompt based on current state.
        /// Called from FinalizeStartup after the pipeline completes.
        /// Must run on the UI thread (shows dialogs / TaskPane views).
        /// </summary>
        public void ShowUpdatePromptIfNeeded(ITaskPaneManager taskPaneManager)
        {
            var snap = _state?.Snapshot;
            if (snap == null || snap.UpdateState != UpdateStatus.UpdateAvailable) return;

            if (snap.IsUpdateRequired)
                ShowRequiredUpdateView(snap, taskPaneManager);
        }

        // ════════════════════════════════════════════════════════════
        // INTERNAL — Required Update
        // ════════════════════════════════════════════════════════════

        private void ShowRequiredUpdateView(AddinSnapshot snap, ITaskPaneManager taskPaneManager)
        {
            _logger?.LogInfo("Required update detected. Opening informational View in TaskPane.", SourceName);

            if (taskPaneManager == null) return;

            var updateInfo = new UpdateCheckResult
            {
                NewVersion = snap.NewVersion,
                DownloadUrl = snap.DownloadUrl,
                Sha256 = snap.UpdateSha256,
                ReleaseNotes = snap.UpdateNotes
            };

            taskPaneManager.Show("update_required_view",
                () => new mbiXaddin.UI.TaskPane.Views.SimpleUpdateView(updateInfo, _logger),
                width: 350);
        }
    }
}