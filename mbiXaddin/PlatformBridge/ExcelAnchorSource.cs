/* ========================================================================================================
 * FILE: ExcelAnchorSource.cs
 * NAMESPACE: mbiXaddin.PlatformBridge
 * --------------------------------------------------------------------------------------------------------
 * The host's IAnchorSource (design 3.2.2 step 2, STATIONX-DESIGN.md:940-942), and the place a workbook's stable key is
 * minted (3.2.1, :928-930). It holds one RCW per workbook in a WorkbookKeyTable: the runtime hands back that same RCW
 * for the same workbook while it lives, so reference equality finds the workbook again after a Save As or a rename.
 *
 * The table owns exactly one fetch of each workbook. A second fetch of a held workbook is released at once, which only
 * gives back that fetch's count; the held one stays alive. Every other Excel object is released in a finally (Rule 5).
 * A closed workbook is dropped and released the next time the active workbook is read; ReleaseAll lets go of the rest
 * at shutdown, so no held RCW keeps Excel's process alive after the user quits.
 *
 * ONE TABLE, AND ITS RELEASE ORDER (agreed with the two-way lane, #557). The workbook session (SH-4) takes the
 * Workbook from this table by key and holds no second RCW; its events hang on this one for the window's life (design
 * 3.6.6, risk R10). So a held workbook is released only when Excel has closed it (its RCW fails on Name), never while
 * it is open. A session unsubscribes in its window's OnHandleDestroyed cleanup or once the workbook is gone, never on
 * WorkbookBeforeClose, which a Cancel at the save prompt leaves open and still raising events (SP-E2, #130). ReleaseAll
 * runs last in IShellHost.Shutdown, after every window and session has closed (task 7).
 *
 * The decision itself is AnchorRules.Decide, which Platform.Tests proves; this file only reads Excel. H1 task 5, #557.
 * ======================================================================================================== */

using System;
using System.Runtime.InteropServices;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbiXaddin.Infrastructure.Interop;
using Excel = Microsoft.Office.Interop.Excel;

namespace mbiXaddin.PlatformBridge
{
    internal sealed class ExcelAnchorSource : IAnchorSource
    {
        private readonly Func<Excel.Application> _application;
        private readonly WorkbookKeyTable<Excel.Workbook> _keys;

        /// <param name="application">Excel's application object; the add-in's, which this class never releases.</param>
        /// <param name="keys">The held workbooks and their keys.</param>
        public ExcelAnchorSource(Func<Excel.Application> application, WorkbookKeyTable<Excel.Workbook> keys)
        {
            _application = application ?? throw new ArgumentNullException(nameof(application));
            _keys = keys ?? throw new ArgumentNullException(nameof(keys));
        }

        /// <summary>
        /// The reference for Excel's active workbook, minted once per workbook; null when no workbook is active (none is
        /// open, or a Protected View window is in front). The press calls it. UI thread only.
        /// </summary>
        public WorkbookRef ForActiveWorkbook()
        {
            Prune();

            Excel.Workbook book = _application().ActiveWorkbook;
            if (book == null) return null;

            bool added = false;
            try
            {
                return _keys.RefFor(book, book.Name, out added);
            }
            finally
            {
                // Held already: this fetch's count goes back, and the table's own keeps the RCW alive.
                if (!added) ComInterop.Release(book);
            }
        }

        /// <summary>
        /// Holds a workbook that Excel just handed over, in a list, in an event or by opening it, as <see cref="ForActiveWorkbook"/> holds the active one: this
        /// fetch's count goes back where it is held already. UI thread only.
        /// </summary>
        /// <param name="fetched">The workbook; the caller uses it no more.</param>
        /// <param name="held">The same one, which stays the table's: never released by the caller.</param>
        internal WorkbookRef Hold(Excel.Workbook fetched, out Excel.Workbook held)
        {
            bool added = false;
            try
            {
                WorkbookRef workbook = _keys.RefFor(fetched, fetched.Name, out added);
                held = fetched;
                return workbook;
            }
            finally
            {
                if (!added) ComInterop.Release(fetched);
            }
        }

        /// <inheritdoc />
        public AnchorResult Resolve(WorkbookRef workbook)
        {
            Excel.Application app = _application();
            try
            {
                Excel.Workbook book = null;
                bool held = workbook != null && _keys.TryFind(workbook.Key, out book);
                bool protectedView = ProtectedViewActive(app);
                if (!held) return AnchorRules.Decide(new AnchorFacts(null, protectedView, false, IntPtr.Zero, IntPtr.Zero));

                return AnchorRules.Decide(new AnchorFacts(
                    workbook, protectedView, book.MultiUserEditing, ActiveWindowOf(app, book), FirstVisibleWindow(book)));
            }
            catch (COMException)
            {
                // The workbook went away while it was read: there is nothing to own the window.
                return AnchorResult.Refused(AnchorRefusal.NoWorkbook);
            }
        }

        /// <summary>
        /// The held workbook of <paramref name="workbook"/>; false when it is not held or has closed (#638). The RCW stays the
        /// table's: the caller never releases it. UI thread only.
        /// </summary>
        internal bool TryFindHeld(WorkbookRef workbook, out Excel.Workbook book)
        {
            book = null;
            if (workbook == null || !_keys.TryFind(workbook.Key, out Excel.Workbook held) || IsClosed(held)) return false;
            book = held;
            return true;
        }

        /// <summary>Lets go of every held workbook: the host's shutdown, before Excel quits.</summary>
        public void ReleaseAll()
        {
            foreach (Excel.Workbook book in _keys.Clear()) ComInterop.Release(book);
        }

        /// <summary>Drops and releases each held workbook that has closed: its RCW then fails on any member. UI thread only.</summary>
        internal void Prune()
        {
            foreach (Excel.Workbook book in _keys.RemoveWhere(IsClosed)) ComInterop.Release(book);
        }

        private static bool IsClosed(Excel.Workbook book)
        {
            try
            {
                return book.Name == null;
            }
            catch (InvalidComObjectException)
            {
                return true;
            }
            catch (COMException ex)
            {
                // Only a disconnected workbook has closed. Any other failure (Excel busy, a rejected call) keeps the book
                // held, so its shared RCW stays alive for the session that holds it; the next prune checks it again.
                return AnchorRules.MeansClosed(ex.ErrorCode);
            }
        }

        private static bool ProtectedViewActive(Excel.Application app)
        {
            Excel.ProtectedViewWindow window = null;
            try
            {
                window = app.ActiveProtectedViewWindow;
                return window != null;
            }
            finally
            {
                ComInterop.Release(window);
            }
        }

        // Excel's active window when it shows this workbook; zero otherwise.
        private static IntPtr ActiveWindowOf(Excel.Application app, Excel.Workbook book)
        {
            Excel.Workbook active = null;
            Excel.Window window = null;
            try
            {
                active = app.ActiveWorkbook;
                if (!ReferenceEquals(active, book)) return IntPtr.Zero;
                window = app.ActiveWindow;
                return window == null ? IntPtr.Zero : new IntPtr(window.Hwnd);
            }
            finally
            {
                ComInterop.Release(window);
                // The same RCW as the held book when it is active: this gives back only this fetch's count.
                ComInterop.Release(active);
            }
        }

        // The workbook's first visible window; zero when it has none (a hidden workbook).
        private static IntPtr FirstVisibleWindow(Excel.Workbook book)
        {
            Excel.Windows windows = null;
            try
            {
                windows = book.Windows;
                int count = windows.Count;
                for (int i = 1; i <= count; i++)
                {
                    Excel.Window window = null;
                    try
                    {
                        window = windows[i];
                        if (window.Visible) return new IntPtr(window.Hwnd);
                    }
                    finally
                    {
                        ComInterop.Release(window);
                    }
                }

                return IntPtr.Zero;
            }
            finally
            {
                ComInterop.Release(windows);
            }
        }
    }
}
