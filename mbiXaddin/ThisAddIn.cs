using mbiXaddin.Core;
using mbiXaddin.Bootstrap;
using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Excel = Microsoft.Office.Interop.Excel;
using mbiXaddin.Infrastructure.UI;
using mbiXaddin.UI.TaskPane;
using mbiXaddin.EmailIntegration.Infrastructure;


namespace mbiXaddin
{
    public partial class ThisAddIn
    {
        private int _isShutdownProcessed = 0;

        // ════════════════════════════════════════════════════════════════════════════════════════
        // TILE SIZE AT PHASE 0 — the one ribbon property that cannot be decided at menu-open time.
        //
        // Everything else about a menu's shape is read when the user opens it. `ItemSize` — the 32px
        // "tiles" look — cannot be: it is frozen before any menu is ever opened, and there is no
        // getItemSize callback anywhere in VSTO for Invalidate() to re-read. Setting it from
        // ItemsLoading throws InvalidOperationException("Component is read only").
        //
        // So it is read HERE instead, once, from the same sheet column as every other shape. The
        // trade is honest and small: a MENU_LAYOUT edit changes a menu's STRUCTURE on the next sync,
        // and its SIZE on the next Excel start.
        //
        // WHY THIS METHOD AND NOWHERE ELSE. The read-only flag is not a flag anyone sets — it is
        // RibbonComponentImpl.manager != null, first written inside OfficeRibbonImpl.RaiseLoadEvent,
        // which stamps the ribbon, propagates the stamp to every child, and only THEN calls the Load
        // handler. Load is therefore already past the deadline, as is ThisAddIn_Startup (the log
        // shows the ribbon loading before the Bootstrapper finishes, every session). There is a
        // second, earlier deadline as well: RibbonFactory.get_RibbonXml serialises itemSize once and
        // caches the string, so a later write is a silent no-op even where it would not throw.
        // CreateRibbonObjects() precedes both — it is the call that manufactures the ribbon, before
        // any RibbonManagerImpl exists.
        //
        // WHY EVERY LINE IS GUARDED. VSTO invokes this from inside Office's ribbon query with no
        // try/catch of its own, so an exception escaping here costs the ENTIRE ribbon, not just the
        // tile size. The ribbon instance is therefore constructed first and returned on every path,
        // including the catch. Measured live before shipping: the database was readable and the
        // assignment succeeded, twice, at 145 ms and 158 ms.
        // ════════════════════════════════════════════════════════════════════════════════════════

        /// <summary>
        /// What happened at phase 0, held until there is a logger to say it to. No ILoggerService
        /// exists this early — <see cref="Bootstrapper"/> has not run — and a decision nobody can
        /// see is exactly the failure the MENU_LAYOUT work has been chasing all along.
        /// </summary>
        private static readonly System.Collections.Generic.List<string> _startupNotes =
            new System.Collections.Generic.List<string>();

        protected override Microsoft.Office.Tools.Ribbon.IRibbonExtension[] CreateRibbonObjects()
        {
            var ribbon = new mbiXRibbon();

            // VSTO/Office shadow-copies managed assemblies but not the native SQLite x86/x64 interop
            // DLLs. System.Data.SQLite is used both by the add-in core and the EmailIntegration module,
            // so deploy the interop before any SQLite connection is opened.
            SQLiteInteropDeployer.EnsureInteropPresent();

            try
            {
                var sw = Stopwatch.StartNew();
                var wantTiles = ReadTileControls();
                sw.Stop();

                if (wantTiles.Count == 0)
                {
                    // Not silent, but not noisy either: Debug-level, because "no menu asked for
                    // tiles" is the normal state of a sheet with the column left blank.
                    _startupNotes.Add($"DEBUG|No control asked for Tiles ({sw.ElapsedMilliseconds} ms).");
                }
                else
                {
                    ApplyTileSize(ribbon, wantTiles, sw.ElapsedMilliseconds);
                }
            }
            catch (Exception ex)
            {
                _startupNotes.Add(
                    $"WARN|Tile sizing skipped at startup: {ex.GetType().Name}: {ex.Message}. " +
                    "Menus render at regular size; every other part of MENU_LAYOUT is unaffected.");
            }

            return new Microsoft.Office.Tools.Ribbon.IRibbonExtension[] { ribbon };
        }

        /// <summary>
        /// Finds the menus by name and makes them Large, reporting each one either way.
        ///
        /// By reflection over the ribbon's own fields rather than a hard-coded list: the sheet decides
        /// WHICH menus want tiles, so a hard-coded name here would put half the decision back in code
        /// — the exact split this column exists to remove. A name in the sheet that matches no control
        /// is reported rather than ignored, because a typo in CONTROL_KEY is otherwise indistinguishable
        /// from the feature not working.
        /// </summary>
        private static void ApplyTileSize(
            mbiXRibbon ribbon,
            System.Collections.Generic.HashSet<string> wantTiles,
            long readMs)
        {
            var byName = new System.Collections.Generic.Dictionary<string, Microsoft.Office.Tools.Ribbon.RibbonMenu>(
                StringComparer.OrdinalIgnoreCase);

            foreach (var f in typeof(mbiXRibbon).GetFields(
                         System.Reflection.BindingFlags.Instance |
                         System.Reflection.BindingFlags.NonPublic |
                         System.Reflection.BindingFlags.Public))
            {
                if (!typeof(Microsoft.Office.Tools.Ribbon.RibbonMenu).IsAssignableFrom(f.FieldType)) continue;

                var m = f.GetValue(ribbon) as Microsoft.Office.Tools.Ribbon.RibbonMenu;
                if (m != null && !string.IsNullOrEmpty(m.Name)) byName[m.Name] = m;
            }

            var applied = new System.Collections.Generic.List<string>();

            foreach (string control in wantTiles)
            {
                Microsoft.Office.Tools.Ribbon.RibbonMenu menu;
                if (!byName.TryGetValue(control, out menu))
                {
                    _startupNotes.Add(
                        $"WARN|MENU_LAYOUT=Tiles names control '{control}', which is not a menu on this " +
                        "ribbon. Check CONTROL_KEY against the control names in mbiXRibbon.Designer.cs.");
                    continue;
                }

                try
                {
                    menu.ItemSize = Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
                    applied.Add(control);
                }
                catch (Exception ex)
                {
                    _startupNotes.Add(
                        $"WARN|'{control}' asked for Tiles but ItemSize was already frozen at startup " +
                        $"({ex.Message}). It renders as Grouped — same structure, regular icons.");
                }
            }

            if (applied.Count > 0)
                _startupNotes.Add(
                    $"INFO|Tiles applied at startup to {string.Join(", ", applied)} " +
                    $"(read in {readMs} ms). A MENU_LAYOUT change to the tile SIZE takes effect on the " +
                    "next Excel start; every other part of the shape applies on the next sync.");
        }

        /// <summary>
        /// Which controls want tiles, straight from the sheet.
        ///
        /// The rule matches the renderer's exactly: a control whose content is ONE top-level row is
        /// drawn directly into the control itself, so that row's layout governs the control. A control
        /// with several top-level rows wraps each in a sub-menu the add-in creates at runtime — and
        /// those are not frozen, so they already honour Tiles without any of this.
        ///
        /// Deliberately NOT via LocalDbManager, which is wrong for this moment twice over: its builder
        /// sets FailIfMissing=false and it runs PRAGMA journal_mode=WAL, so it would CREATE and WRITE
        /// a database inside a folder Paths.Initialize() has not made yet.
        ///
        /// FIRST RUN is the normal case here, not an edge case: on a fresh install the data folder does
        /// not exist and _SYS_RIBBON_CONTROLS is created later by the background prime. Every miss
        /// returns an empty set, which means regular size — the same thing a blank cell means.
        /// </summary>
        private static System.Collections.Generic.HashSet<string> ReadTileControls()
        {
            var result = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (!System.IO.File.Exists(Paths.DatabaseFullPath)) return result;

            // VSTO/Office shadow-copies managed assemblies but not the native SQLite.Interop DLL.
            // Ensure the correct x86/x64 interop is next to System.Data.SQLite before the first
            // connection is opened; otherwise Excel can throw BadImageFormatException.
            SQLiteInteropDeployer.EnsureInteropPresent();

            // Read Only + FailIfMissing guarantee no stray empty database is left behind. BusyTimeout
            // caps the contended-file case (a second Excel, OneDrive, antivirus) the Bootstrapper
            // already documents elsewhere.
            using (var cn = new System.Data.SQLite.SQLiteConnection(
                "Data Source=" + Paths.DatabaseFullPath +
                ";Version=3;Read Only=True;FailIfMissing=True;Pooling=False;BusyTimeout=250"))
            {
                cn.Open();

                using (var exists = cn.CreateCommand())
                {
                    exists.CommandText =
                        "SELECT name FROM sqlite_master WHERE type='table' AND name='_SYS_RIBBON_CONTROLS'";
                    if (exists.ExecuteScalar() == null) return result;
                }

                using (var cmd = cn.CreateCommand())
                {
                    // HAVING COUNT(*)=1 IS the "sole top-level row" rule; with one row, MAX() is that
                    // row's own value. A control with two rows is excluded here rather than guessed at.
                    cmd.CommandText =
                        "SELECT CONTROL_KEY, MAX(MENU_LAYOUT) FROM _SYS_RIBBON_CONTROLS " +
                        "WHERE IS_ACTIVE = 1 AND (PARENT_KEY IS NULL OR TRIM(PARENT_KEY) = '') " +
                        "GROUP BY CONTROL_KEY HAVING COUNT(*) = 1";

                    using (var r = cmd.ExecuteReader())
                        while (r.Read())
                        {
                            if (r.IsDBNull(0) || r.IsDBNull(1)) continue;

                            // The same parser the renderer uses, not a string compare: one definition
                            // of what "Tiles" spells, so the size and the structure can never disagree
                            // about what the cell said.
                            bool unrecognised;
                            var layout = Core.UI.MenuLayoutParser.Parse(r.GetString(1), out unrecognised);

                            if (Core.UI.MenuLayoutParser.UsesLargeIcons(layout)) result.Add(r.GetString(0));
                        }
                }
            }

            return result;
        }

        /// <summary>Writes the phase-0 notes to the developer log, now that one exists.</summary>
        private static void FlushStartupNotes()
        {
            if (_startupNotes.Count == 0) return;

            try
            {
                var log = AddinServices.Get<Core.Logging.ILoggerService>();
                if (log == null) return;

                foreach (string note in _startupNotes)
                {
                    int bar = note.IndexOf('|');
                    string level = bar > 0 ? note.Substring(0, bar) : "INFO";
                    string text = bar > 0 ? note.Substring(bar + 1) : note;

                    if (level == "WARN") log.LogWarning(text, "RibbonStartup");
                    else if (level == "DEBUG") log.LogDebug(text, "RibbonStartup");
                    else log.LogInfo(text, "RibbonStartup");
                }
            }
            catch { /* a log line is never worth a startup failure */ }
            finally { _startupNotes.Clear(); }
        }

        /// <summary>
        /// Entry point when Excel loads the add-in.
        /// The golden rule: this method must never throw any exception.
        /// </summary>
        private void ThisAddIn_Startup(object sender, EventArgs e)
        {
            Debug.WriteLine("[TRACE] ThisAddIn_Startup fired by Excel.");

            // ── Global Safety Nets — MUST be first before any other code ──
            // Prevents Excel from automatically disabling the Add-in (hard-disable) on any uncaught exception.
            // Without this: any Task.Run without try/catch = the Add-in disappears from the Ribbon.
            AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
            TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

            try
            {
                MessageFilter.Register();
                Bootstrapper.Initialize(this.Application);

                var taskPaneManager = AddinServices.Get<ITaskPaneManager>();
                taskPaneManager.Attach(this.CustomTaskPanes);

                // Phase 0 ran before any logger existed. Say now what was decided then.
                FlushStartupNotes();
            }
            catch (Exception ex)
            {
                // Catch everything — if we reach here the system is in a bad state
                // but most importantly: we never allow the exception to reach Excel
                Debug.WriteLine($"[CRITICAL] {Identity.StorageKey} failed to start: {ex}");
#if DEBUG
                try
                {
                    System.Windows.Forms.MessageBox.Show(
                        Identity.Product + " Initialization Error:\n" + ex.Message,
                        "Startup Error",
                        System.Windows.Forms.MessageBoxButtons.OK,
                        System.Windows.Forms.MessageBoxIcon.Error);
                }
                catch { /* even MessageBox may fail — ignore */ }
#endif
            }
        }

        /// <summary>
        /// Exit point when Excel closes or the add-in is disabled.
        /// </summary>
        private void ThisAddIn_Shutdown(object sender, EventArgs e)
        {
            // Ensure the shutdown logic runs only once
            if (Interlocked.Exchange(ref _isShutdownProcessed, 1) == 1) return;

            try
            {
                // 1. Shut down the Ribbon first (unhook events + clean up commands)
                ShutdownRibbon();

                // 2. Shut down all services and background tasks
                Bootstrapper.Shutdown();

                // 3. Remove the COM filter (last thing)
                MessageFilter.Revoke();

                // 4. Unbind the global handlers
                AppDomain.CurrentDomain.UnhandledException -= OnUnhandledException;
                TaskScheduler.UnobservedTaskException -= OnUnobservedTaskException;
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Shutdown Error: " + ex.Message);
            }
        }

        // ═══════════════════════════════════════════════════════════
        // Global Exception Safety Nets
        // ═══════════════════════════════════════════════════════════

        /// <summary>
        /// Catches any unhandled exception on any thread.
        /// Without this, the exception reaches Excel and the add-in is hard-disabled.
        /// </summary>
        private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs args)
        {
            var ex = args.ExceptionObject as Exception;
            Debug.WriteLine($"[FATAL] Unhandled exception: {ex?.Message}");
            try
            {
                if (AddinServices.IsInitialized)
                {
                    AddinServices.Get<Core.Logging.ILoggerService>()
                        ?.LogCritical("Unhandled domain exception caught by global handler.", ex, "GlobalHandler");

                    // Persist SYNCHRONOUSLY to the telemetry outbox: the funnel bridge is async and
                    // would not survive the imminent process termination, so report it directly here
                    // (the outbox INSERT is synchronous; the row is sent on the next launch).
                    AddinServices.Get<Infrastructure.Telemetry.ITelemetryService>()
                        ?.TrackException(ex, "GlobalHandler (unhandled)", "FATAL");
                }
            }
            catch { /* Logger/telemetry may be dead — swallow to protect Excel */ }
        }

        /// <summary>
        /// Catches any Task that faulted without an await/ContinueWith.
        /// SetObserved() prevents a process crash on .NET 4.x (ThrowUnobservedTaskExceptions).
        /// </summary>
        private static void OnUnobservedTaskException(object sender, UnobservedTaskExceptionEventArgs args)
        {
            args.SetObserved(); // critical: prevents a full process crash
            Debug.WriteLine($"[WARN] Unobserved task exception: {args.Exception?.InnerException?.Message}");
            var ex = args.Exception?.InnerException ?? args.Exception;
            try
            {
                if (AddinServices.IsInitialized)
                {
                    AddinServices.Get<Core.Logging.ILoggerService>()
                        ?.LogError("Unobserved task exception caught by global handler.", ex, "GlobalHandler");

                    // Persist synchronously to the telemetry outbox (see OnUnhandledException).
                    AddinServices.Get<Infrastructure.Telemetry.ITelemetryService>()
                        ?.TrackException(ex, "GlobalHandler (unobserved task)", "ERROR");
                }
            }
            catch { /* Logger/telemetry may be dead */ }
        }

        /// <summary>
        /// Clean up the Ribbon safely.
        /// </summary>
        private void ShutdownRibbon()
        {
            try
            {
                var ribbons = Globals.Ribbons;
                if (ribbons?.mbiXRibbon != null)
                {
                    ribbons.mbiXRibbon.Shutdown();
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Ribbon Shutdown Error: " + ex.Message);
            }
        }

        #region VSTO generated code
        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InternalStartup()
        {
            this.Startup += new EventHandler(ThisAddIn_Startup);
            this.Shutdown += new EventHandler(ThisAddIn_Shutdown);
        }
        #endregion
    }
}