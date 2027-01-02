using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using mbi.platform.editing;
using mbi.platform.modules;
using mbi.platform.projects;
using mbiXaddin.Infrastructure.Interop;
using Excel = Microsoft.Office.Interop.Excel;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>An open workbook of Excel, as a project's window works with it (#1956, section 4.3). Excel's thread only.</summary>
    internal sealed class ExcelOpenBook : IOpenBook, IBookData
    {
        private const int TextProperty = 4;
        private readonly WorkbookRef _workbook;
        private readonly Func<string> _path;
        private readonly OpenBooks<Excel.Workbook> _books;
        private readonly IWorkbookTableStore _store;
        private readonly IResultSheets _results;
        private readonly string _questions;

        internal ExcelOpenBook(Excel.Workbook book, WorkbookRef workbook, Func<string> path, OpenBooks<Excel.Workbook> books, IWorkbookTableStore store, IResultSheets results, string questions)
        {
            Workbook = book;
            _workbook = workbook;
            _path = path;
            _books = books;
            _store = store;
            _results = results;
            _questions = questions;
        }

        /// <summary>Excel's own; the anchors' table holds it.</summary>
        internal Excel.Workbook Workbook { get; }

        /// <inheritdoc/>
        public string Path => _path();

        /// <inheritdoc/>
        public IReadOnlyCollection<string> TableNames
        {
            get
            {
                var names = new List<string>();
                Excel.Sheets sheets = null;
                try
                {
                    sheets = Workbook.Worksheets;
                    for (int i = 1; i <= sheets.Count; i++) AddTables(sheets, i, names);
                    return names;
                }
                catch (Exception e) when (e is COMException || e is InvalidComObjectException)
                {
                    // Excel is busy, or the workbook was closed under it. Some of them would say too little.
                    return null;
                }
                finally { ComInterop.Release(sheets); }
            }
        }

        private static void AddTables(Excel.Sheets sheets, int index, List<string> names)
        {
            Excel.Worksheet sheet = null;
            Excel.ListObjects tables = null;
            try
            {
                sheet = (Excel.Worksheet)sheets[index];
                tables = sheet.ListObjects;
                for (int i = 1; i <= tables.Count; i++)
                {
                    Excel.ListObject table = null;
                    try
                    {
                        table = tables[i];
                        names.Add(table.Name);
                    }
                    finally { ComInterop.Release(table); }
                }
            }
            finally
            {
                ComInterop.Release(tables);
                ComInterop.Release(sheet);
            }
        }

        /// <inheritdoc/>
        public ITableStore Cells => _store.StoreFor(_workbook);

        /// <inheritdoc/>
        public WriteResult ReadQuestions(out string questions)
        {
            string read = null;
            WriteResult result = OnProperties(all => read = Find(all, property => Ask(property, "Value", BindingFlags.GetProperty) as string));
            questions = read;
            return result;
        }

        /// <inheritdoc/>
        public WriteResult WriteQuestions(string questions) => OnProperties(all =>
        {
            // One is taken out and put in anew: so 8,000 characters went in and came back whole (measured 2026-12-28).
            string old = Find(all, property =>
            {
                var was = Ask(property, "Value", BindingFlags.GetProperty) as string;
                Ask(property, "Delete", BindingFlags.InvokeMethod);
                return was;
            });
            if (questions == null) return;
            try { Put(all, questions); }
            catch (Exception)
            {
                // The workbook keeps what it had, if Excel takes that.
                try { if (old != null) Put(all, old); }
                catch (Exception e) when (e is COMException || e is TargetInvocationException) { }
                throw;
            }
        });

        private void Put(object all, string questions) => ComInterop.Release(Ask(all, "Add", BindingFlags.InvokeMethod, _questions, false, TextProperty, questions));

        // Excel's own types for these are Office's, which are bound late.
        private static object Ask(object of, string name, BindingFlags how, params object[] with) => of.GetType().InvokeMember(name, how, null, of, with);

        // The questions' property, if the workbook has one.
        private T Find<T>(object all, Func<object, T> act) where T : class
        {
            object property;
            try { property = Ask(all, "Item", BindingFlags.GetProperty, _questions); }
            catch (Exception e) when (e is ArgumentException || (e as TargetInvocationException)?.InnerException is ArgumentException) { return null; }
            try { return act(property); }
            finally { ComInterop.Release(property); }
        }

        /// <inheritdoc/>
        public WriteResult ReadData(out string data)
        {
            string read = null;
            WriteResult result = OnData((all, part, duplicate) =>
            {
                if (duplicate) read = string.Empty;
                else if (part != null) read = (string)Ask(part, "XML", BindingFlags.GetProperty);
                return WriteResult.Written;
            });
            data = read;
            return result;
        }

        /// <inheritdoc/>
        public WriteResult WriteData(string data, string name) => OnData((all, part, duplicate) =>
        {
            if (data == null)
            {
                if (part != null) Ask(part, "Delete", BindingFlags.InvokeMethod);
            }
            else if (part == null)
                ComInterop.Release(Ask(all, "Add", BindingFlags.InvokeMethod | BindingFlags.OptionalParamBinding, data, Type.Missing));
            else if (!(bool)Ask(part, "LoadXML", BindingFlags.InvokeMethod, data))
                return WriteResult.Fail(WriteOutcome.Failed, "Excel could not save the " + name + ". Save again.");
            return WriteResult.Written;
        }, true, data);

        private WriteResult OnData(Func<object, object, bool, WriteResult> action, bool writing = false, string data = null)
        {
            object all = null, matches = null, part = null;
            try
            {
                all = Workbook.CustomXMLParts;
                matches = Ask(all, "SelectByNamespace", BindingFlags.InvokeMethod, ProjectDocument.Namespace);
                int count = (int)Ask(matches, "Count", BindingFlags.GetProperty);
                if (count > 1)
                {
                    if (!writing) return action(all, null, true);
                    ProjectDocument.ReplaceDuplicates(count, index =>
                    {
                        part = Ask(matches, "Item", BindingFlags.GetProperty, index);
                        Ask(part, "Delete", BindingFlags.InvokeMethod);
                        ComInterop.Release(part);
                        part = null;
                    }, value => ComInterop.Release(Ask(all, "Add", BindingFlags.InvokeMethod | BindingFlags.OptionalParamBinding, value, Type.Missing)), data);
                    return WriteResult.Written;
                }
                if (count == 1) part = Ask(matches, "Item", BindingFlags.GetProperty, 1);
                return action(all, part, false);
            }
            catch (InvalidComObjectException)
            {
                return TableWriteMap.Closed;
            }
            catch (Exception e) when (((e as TargetInvocationException)?.InnerException ?? e) is COMException)
            {
                return TableWriteMap.Error(((COMException)((e as TargetInvocationException)?.InnerException ?? e)).ErrorCode, lockedCell: false);
            }
            finally
            {
                ComInterop.Release(part);
                ComInterop.Release(matches);
                ComInterop.Release(all);
            }
        }

        private WriteResult OnProperties(Action<object> act)
        {
            object all = null;
            try
            {
                all = Workbook.CustomDocumentProperties;
                act(all);
                return WriteResult.Written;
            }
            catch (InvalidComObjectException)
            {
                return TableWriteMap.Closed;
            }
            catch (Exception e) when (((e as TargetInvocationException)?.InnerException ?? e) is COMException)
            {
                return TableWriteMap.Error(((COMException)((e as TargetInvocationException)?.InnerException ?? e)).ErrorCode, lockedCell: false);
            }
            finally { ComInterop.Release(all); }
        }

        /// <inheritdoc/>
        public string WriteResults(ProjectFileResults results)
        {
            if (results == null) throw new ArgumentNullException(nameof(results));
            return ResultSheetsCopy.WhyNot(_results.Write(_workbook, results.Sheets, results.InputFingerprint, ProjectFileResults.Agreed));
        }

        /// <inheritdoc/>
        public WriteResult CanSave() => _books.CanSave(Workbook);

        /// <inheritdoc/>
        public WriteResult Save() => _books.Save(Workbook);

        /// <inheritdoc/>
        public void Show(string tableName)
        {
            Excel.Windows windows = null;
            Excel.Window window = null;
            try
            {
                windows = Workbook.Windows;
                if (windows.Count == 0) return;
                window = windows[1];
                if (!window.Visible) window.Visible = true;

                // As it was before it was minimized, maximized too: Excel's own WindowState would not tell which.
                var hwnd = new IntPtr(window.Hwnd);
                if (window.WindowState == Excel.XlWindowState.xlMinimized) NativeShellWindowApi.Instance.Restore(hwnd);
                window.Activate();
                NativeShellWindowApi.Instance.Activate(hwnd);
                if (tableName != null) ShowSheet(tableName);
            }
            catch (Exception e) when (e is COMException || e is InvalidComObjectException)
            {
                // Excel is busy, or the workbook was closed under it: what the window does next says so.
            }
            finally
            {
                ComInterop.Release(window);
                ComInterop.Release(windows);
            }
        }

        // A user can rename a sheet or move a table. Look it up in this workbook
        // after the handover, without unhiding a sheet or changing its selection.
        private void ShowSheet(string tableName)
        {
            Excel.Worksheet sheet = null;
            Excel.ListObject table = null;
            try
            {
                if (ExcelTableStore.Find(Workbook, tableName, out sheet, out table) &&
                    sheet.Visible == Excel.XlSheetVisibility.xlSheetVisible)
                    sheet.Activate();
            }
            finally
            {
                ComInterop.Release(table);
                ComInterop.Release(sheet);
            }
        }
    }
}
