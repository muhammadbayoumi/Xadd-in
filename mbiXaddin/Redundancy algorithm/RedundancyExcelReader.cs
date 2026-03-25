using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Excel = Microsoft.Office.Interop.Excel;

namespace mbiXaddin.Features.Redundancy
{
    /// <summary>
    /// Reads TASK and TASKPRED sheets from the active Excel workbook
    /// via a single bulk Range.Value read (one COM call per sheet).
    /// Auto-detects column positions from P6 header row (row 1).
    /// </summary>
    public static class RedundancyExcelReader
    {
        // ═══════════════════════════════════════════════════════════
        //  P6 header names (row 1) — these are stable across exports
        // ═══════════════════════════════════════════════════════════

        // TASK sheet
        private const string H_TASK_CODE = "task_code";
        private const string H_DURATION = "target_drtn_hr_cnt";
        private const string H_CALENDAR = "clndr_id";

        // TASKPRED sheet
        private const string H_PRED = "pred_task_id";
        private const string H_SUCC = "task_id";
        private const string H_TYPE = "pred_type";
        private const string H_LAG = "lag_hr_cnt";
        private const string H_DELETE = "delete_record_flag";

        // ═══════════════════════════════════════════════════════════
        //  PUBLIC: Read everything in two bulk COM calls
        // ═══════════════════════════════════════════════════════════

        public static ReadResult ReadFromActiveWorkbook(Excel.Application app)
        {
            var wb = app.ActiveWorkbook
                ?? throw new InvalidOperationException("No workbook is open.");

            Excel.Worksheet wsTask = null;
            Excel.Worksheet wsPred = null;

            try
            {
                wsTask = FindSheet(wb, "TASK");
                wsPred = FindSheet(wb, "TASKPRED");
            }
            catch
            {
                throw new InvalidOperationException(
                    "Cannot find required sheets. Expected sheet names: 'TASK' and 'TASKPRED'.\n" +
                    "Please open the P6 export file (.xlsx) first.");
            }

            // ── Read TASK sheet in one shot ──
            var taskMap = DetectTaskColumns(wsTask);
            if (!taskMap.IsTaskValid)
                throw new InvalidOperationException(
                    $"TASK sheet: missing required columns. Need: {H_TASK_CODE}, {H_DURATION}, {H_CALENDAR}");

            var taskData = ReadSheetData(wsTask);

            // ── Read TASKPRED sheet in one shot ──
            var predMap = DetectPredColumns(wsPred);
            if (!predMap.IsPredValid)
                throw new InvalidOperationException(
                    $"TASKPRED sheet: missing required columns. Need: {H_PRED}, {H_SUCC}, {H_TYPE}, {H_LAG}, {H_DELETE}");

            var predData = ReadSheetData(wsPred);

            // ── Parse TASK data ──
            var activityIdToIndex = new Dictionary<string, int>(taskData.GetLength(0));
            var calendarMap = new Dictionary<string, int>(8);
            var calendarNames = new List<string>(8);
            int actCount = 0;

            // First pass: count and map
            int taskRows = taskData.GetLength(0);
            int taskCols = taskData.GetLength(1);

            // Estimate: rows - 2 header rows
            var activities = new ActivityInfo[taskRows];

            for (int row = 2; row < taskRows; row++) // 0-indexed; skip row 0 (P6 names) and row 1 (display names)
            {
                string taskCode = CellStr(taskData, row, taskMap.TaskCode);
                if (string.IsNullOrEmpty(taskCode)) continue;

                double dur = CellDouble(taskData, row, taskMap.Duration);
                string calName = CellStr(taskData, row, taskMap.CalendarId) ?? "";

                if (!calendarMap.TryGetValue(calName, out int calIdx))
                {
                    calIdx = calendarNames.Count;
                    calendarMap[calName] = calIdx;
                    calendarNames.Add(calName);
                }

                int idx = actCount;
                activityIdToIndex[taskCode] = idx;
                activities[idx] = new ActivityInfo
                {
                    Index = idx,
                    Id = taskCode,       // <--- تمت إضافة هذا السطر لتمرير اسم النشاط
                    DurationDays = dur,
                    CalendarIdx = calIdx
                }; actCount++;
            }

            // Trim
            Array.Resize(ref activities, actCount);

            // ── Parse TASKPRED data ──
            int predRows = predData.GetLength(0);
            var relations = new Relation[predRows];
            int relCount = 0;
            var skippedActivities = new HashSet<string>();

            for (int row = 2; row < predRows; row++) // skip 2 header rows
            {
                string predId = CellStr(predData, row, predMap.PredId);
                string succId = CellStr(predData, row, predMap.SuccId);
                string typeStr = CellStr(predData, row, predMap.PredType);
                double lag = CellDouble(predData, row, predMap.Lag);

                if (string.IsNullOrEmpty(predId) || string.IsNullOrEmpty(succId)) continue;

                // Map activity IDs to indices
                if (!activityIdToIndex.TryGetValue(predId, out int predIdx))
                {
                    skippedActivities.Add(predId);
                    continue;
                }
                if (!activityIdToIndex.TryGetValue(succId, out int succIdx))
                {
                    skippedActivities.Add(succId);
                    continue;
                }

                // Parse type
                RelType relType;
                switch ((typeStr ?? "").Trim().ToUpperInvariant())
                {
                    case "FS": relType = RelType.FS; break;
                    case "SS": relType = RelType.SS; break;
                    case "FF": relType = RelType.FF; break;
                    case "SF": relType = RelType.SF; break;
                    default: relType = RelType.FS; break; // default to FS
                }

                relations[relCount] = new Relation
                {
                    PredIdx = predIdx,
                    SuccIdx = succIdx,
                    Type = relType,
                    LagDays = lag,
                    ExcelRow = row + 1, // convert to 1-based Excel row
                    Verdict = DeleteVerdict.Keep
                };
                relCount++;
            }

            Array.Resize(ref relations, relCount);

            return new ReadResult
            {
                Activities = activities,
                Relations = relations,
                ActivityCount = actCount,
                RelationCount = relCount,
                CalendarNames = calendarNames.ToArray(),
                ActivityIdToIndex = activityIdToIndex,
                DeleteFlagColumn = predMap.DeleteFlag + 1, // convert to 1-based for Excel
                PredSheetName = wsPred.Name,
                SkippedActivities = skippedActivities
            };
        }

        // ═══════════════════════════════════════════════════════════
        //  Write results back to the TASKPRED sheet
        // ═══════════════════════════════════════════════════════════

        // ═══════════════════════════════════════════════════════════
        //  Write results back to the TASKPRED sheet (With Reasons)
        // ═══════════════════════════════════════════════════════════

        public static void WriteResults(Excel.Application app, ReadResult data, Relation[] relations)
        {
            var wb = app.ActiveWorkbook;
            Excel.Worksheet ws = (Excel.Worksheet)wb.Sheets[data.PredSheetName];

            // Turn off screen updates for speed
            bool prevScreen = app.ScreenUpdating;
            bool prevEvents = app.EnableEvents;
            var prevCalc = app.Calculation;

            try
            {
                app.ScreenUpdating = false;
                app.EnableEvents = false;
                app.Calculation = Excel.XlCalculation.xlCalculationManual;

                int col = data.DeleteFlagColumn;

                // 1. Add Headers for the new Reason column (col + 1)
                // P6 will ignore this column during import, so it is safe.
                ws.Cells[1, col + 1].Value2 = "mbix_delete_reason";
                ws.Cells[2, col + 1].Value2 = "mbiX Remarks";

                // Build a 2D array of values to write in one shot
                int maxRow = 0;
                for (int i = 0; i < relations.Length; i++)
                {
                    if (relations[i].ExcelRow > maxRow)
                        maxRow = relations[i].ExcelRow;
                }

                // 2. Expand range to cover TWO columns (Flags column + Remarks column)
                Excel.Range flagRange = ws.Range[
                    ws.Cells[3, col],          // Top-Left (Row 3, DeleteFlagColumn)
                    ws.Cells[maxRow, col + 1]  // Bottom-Right (MaxRow, RemarksColumn)
                ];

                // Create a 2D array with 2 columns
                object[,] flagValues = new object[maxRow - 2, 2];

                // Initialize with empty
                for (int i = 0; i < flagValues.GetLength(0); i++)
                {
                    flagValues[i, 0] = null; // Column 1: The Y / REVIEW flag
                    flagValues[i, 1] = null; // Column 2: The Reason text
                }

                // Write verdicts and reasons
                for (int i = 0; i < relations.Length; i++)
                {
                    ref Relation r = ref relations[i];
                    int arrayRow = r.ExcelRow - 3; // ExcelRow is 1-based, array starts at row 3
                    if (arrayRow < 0 || arrayRow >= flagValues.GetLength(0)) continue;

                    switch (r.Verdict)
                    {
                        case DeleteVerdict.DeleteSamePair:
                            flagValues[arrayRow, 0] = "D";
                            flagValues[arrayRow, 1] = r.ReasonText;
                            break;

                        case DeleteVerdict.DeleteTransitive:
                            flagValues[arrayRow, 0] = "D";
                            flagValues[arrayRow, 1] = r.ReasonText;
                            break;

                        case DeleteVerdict.Review:
                            flagValues[arrayRow, 0] = "REVIEW";
                            flagValues[arrayRow, 1] = r.ReasonText; // <--- يطبع اسم النشاط المتعارض

                            // جلب اسم (كود) النشاط المتعارض من المصفوفة
                            string confTask = "Unknown";
                            if (r.ConflictingActivityIdx >= 0)
                            {
                                confTask = data.Activities[r.ConflictingActivityIdx].Id;
                            }

                            // رسالة دقيقة جداً تخبر المهندس أين ينظر تحديداً
                            flagValues[arrayRow, 1] = $"Calendar Mismatch: Review indirect path via Activity ({confTask})";
                            break;

                        default:
                            flagValues[arrayRow, 0] = null;
                            flagValues[arrayRow, 1] = null;
                            break;
                    }
                }

                // Single COM write for BOTH columns simultaneously (Blazing fast)
                flagRange.Value2 = flagValues;

                // Release COM
                Marshal.ReleaseComObject(flagRange);
            }
            finally
            {
                app.Calculation = prevCalc;
                app.EnableEvents = prevEvents;
                app.ScreenUpdating = prevScreen;
            }
        }
        // ═══════════════════════════════════════════════════════════
        //  PRIVATE HELPERS
        // ═══════════════════════════════════════════════════════════

        private static Excel.Worksheet FindSheet(Excel.Workbook wb, string name)
        {
            foreach (Excel.Worksheet ws in wb.Worksheets)
            {
                if (ws.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                    return ws;
            }
            throw new KeyNotFoundException($"Sheet '{name}' not found.");
        }

        /// <summary>
        /// Read entire used range into a 2D object array — ONE COM call.
        /// This is the key performance trick: avoids cell-by-cell interop.
        /// </summary>
        private static object[,] ReadSheetData(Excel.Worksheet ws)
        {
            Excel.Range used = ws.UsedRange;
            object[,] raw = (object[,])used.Value2;
            Marshal.ReleaseComObject(used);

            // Excel arrays are 1-based; convert to 0-based
            int rows = raw.GetLength(0);
            int cols = raw.GetLength(1);
            var data = new object[rows, cols];

            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                    data[r, c] = raw[r + 1, c + 1];

            return data;
        }

        private static SheetColumnMap DetectTaskColumns(Excel.Worksheet ws)
        {
            var map = new SheetColumnMap();
            Excel.Range headerRange = ws.Range["A1", ws.Cells[1, ws.UsedRange.Columns.Count]];
            object[,] headers = (object[,])headerRange.Value2;
            Marshal.ReleaseComObject(headerRange);

            int cols = headers.GetLength(1);
            for (int c = 1; c <= cols; c++)
            {
                string h = (headers[1, c] ?? "").ToString().Trim().ToLowerInvariant();
                if (h == H_TASK_CODE) map.TaskCode = c - 1;
                else if (h == H_DURATION) map.Duration = c - 1;
                else if (h == H_CALENDAR) map.CalendarId = c - 1;
            }

            return map;
        }

        private static SheetColumnMap DetectPredColumns(Excel.Worksheet ws)
        {
            var map = new SheetColumnMap();
            Excel.Range headerRange = ws.Range["A1", ws.Cells[1, ws.UsedRange.Columns.Count]];
            object[,] headers = (object[,])headerRange.Value2;
            Marshal.ReleaseComObject(headerRange);

            int cols = headers.GetLength(1);
            for (int c = 1; c <= cols; c++)
            {
                string h = (headers[1, c] ?? "").ToString().Trim().ToLowerInvariant();
                if (h == H_PRED) map.PredId = c - 1;
                else if (h == H_SUCC) map.SuccId = c - 1;
                else if (h == H_TYPE) map.PredType = c - 1;
                else if (h == H_LAG) map.Lag = c - 1;
                else if (h == H_DELETE) map.DeleteFlag = c - 1;
            }

            return map;
        }

        private static string CellStr(object[,] data, int row, int col)
        {
            if (row >= data.GetLength(0) || col >= data.GetLength(1)) return null;
            return data[row, col]?.ToString()?.Trim();
        }

        private static double CellDouble(object[,] data, int row, int col)
        {
            if (row >= data.GetLength(0) || col >= data.GetLength(1)) return 0;
            var val = data[row, col];
            if (val == null) return 0;
            if (val is double d) return d;
            if (double.TryParse(val.ToString(), out double parsed)) return parsed;
            return 0;
        }
    }

    // ═══════════════════════════════════════════════════════════
    //  Result container from reading
    // ═══════════════════════════════════════════════════════════

    public sealed class ReadResult
    {
        public ActivityInfo[] Activities;
        public Relation[] Relations;
        public int ActivityCount;
        public int RelationCount;
        public string[] CalendarNames;
        public Dictionary<string, int> ActivityIdToIndex;
        public int DeleteFlagColumn; // 1-based Excel column
        public string PredSheetName;
        public HashSet<string> SkippedActivities;
    }
}