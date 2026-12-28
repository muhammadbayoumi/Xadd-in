using System;

namespace mbi.platform.editing
{
    /// <summary>
    /// One table as Excel gave it in the three reads of design 3.6.3, before it means anything: the header row's
    /// <c>Value2</c>, the body's <c>Value2</c> and the body's <c>HasFormula</c>. The host's Excel layer fills it on Excel's
    /// thread; it holds no COM object, and its shapes are checked here, once (<see cref="ExcelValues"/>).
    /// </summary>
    public sealed class RawTable
    {
        /// <summary>The last row of a sheet.</summary>
        public const int LastSheetRow = 1048576;

        /// <summary>The number of columns of a sheet.</summary>
        public const int SheetColumns = 16384;

        /// <summary>Creates the raw table. The body sits right under the header row, as in every Excel table.</summary>
        /// <param name="excelName">The Excel table's name.</param>
        /// <param name="headerRow">The header row's number on the sheet, counted from 1.</param>
        /// <param name="columnCount">The number of columns, at least 1.</param>
        /// <param name="headerValue2">The header row's <c>Value2</c>.</param>
        /// <param name="rowCount">The number of body rows; 0 when the table has no body.</param>
        /// <param name="bodyValue2">The body's <c>Value2</c>; <c>null</c> when the table has no body.</param>
        /// <param name="hasFormula">The body's <c>HasFormula</c>; ignored when the table has no body.</param>
        /// <param name="bodyFormula">The body's <c>FormulaR1C1</c>, or <c>null</c> where that was not asked: then nobody knows which cells hold one.</param>
        /// <param name="isFormula">
        /// Asks for one cell of the body, by its row and column from 0, whether it holds a formula: where its formula reads as its value does, as that of a text
        /// that begins with "=". Null counts such a cell as a text.
        /// </param>
        public RawTable(string excelName, int headerRow, int columnCount, object headerValue2, int rowCount, object bodyValue2,
                        object hasFormula, object bodyFormula = null, Func<int, int, bool> isFormula = null)
        {
            if (string.IsNullOrWhiteSpace(excelName)) throw new ArgumentException("A table name is required.", nameof(excelName));
            if (columnCount < 1 || columnCount > SheetColumns) throw new ArgumentOutOfRangeException(nameof(columnCount));
            if (rowCount < 0) throw new ArgumentOutOfRangeException(nameof(rowCount));
            if (headerRow < 1 || headerRow > LastSheetRow) throw new ArgumentOutOfRangeException(nameof(headerRow));
            if ((long)headerRow + rowCount > LastSheetRow)
                throw new ArgumentOutOfRangeException(nameof(rowCount), "The body runs past the sheet's last row.");

            ExcelName = excelName;
            HeaderRow = headerRow;
            ColumnCount = columnCount;
            RowCount = rowCount;
            HeaderCells = ExcelValues.ToGrid(headerValue2, 1, columnCount, nameof(headerValue2));
            BodyCells = ExcelValues.ToGrid(bodyValue2, rowCount, columnCount, nameof(bodyValue2));
            HasFormulas = rowCount > 0 && ExcelValues.ReadHasFormula(hasFormula, nameof(hasFormula));
            if (!HasFormulas || bodyFormula == null) return;
            object[,] formulas = ExcelValues.ToGrid(bodyFormula, rowCount, columnCount, nameof(bodyFormula));
            _formulas = new string[rowCount, columnCount];
            for (int r = 0; r < rowCount; r++)
            {
                for (int c = 0; c < columnCount; c++)
                {
                    string formula = formulas[r, c] as string;
                    if (formula == null || formula.Length < 2 || formula[0] != '=') continue;
                    if (!formula.Equals(BodyCells[r, c]) || (isFormula != null && isFormula(r, c))) _formulas[r, c] = formula;
                }
            }
        }

        /// <summary>The Excel table's name.</summary>
        public string ExcelName { get; }

        /// <summary>The header row's number on the sheet.</summary>
        public int HeaderRow { get; }

        /// <summary>The number of columns.</summary>
        public int ColumnCount { get; }

        /// <summary>The number of body rows.</summary>
        public int RowCount { get; }

        internal object[,] HeaderCells { get; }

        internal object[,] BodyCells { get; }

        internal bool HasFormulas { get; }

        /// <summary>Whether it is known which cells hold a formula: there is none, or they were asked for.</summary>
        internal bool TellsFormulas => !HasFormulas || _formulas != null;

        private readonly string[,] _formulas;

        /// <summary>The formula in a cell of the body, relative to its row (R1C1), or null.</summary>
        internal string FormulaAt(int row, int column) => _formulas?[row, column];
    }
}
