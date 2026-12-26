using System;
using System.Globalization;

namespace mbi.platform.editing
{
    /// <summary>
    /// The one place where what Excel's <c>Range.Value2</c> and <c>Range.HasFormula</c> return is given a meaning
    /// (design 3.6.3), as SP-E1 recorded it (#128, question 8): several cells give a 1-based <c>object[,]</c>, also for one
    /// row or one column; one cell, and so a table body of one row and one column, gives a scalar; an empty cell gives
    /// <c>null</c>; a number, a date or a time gives a <c>double</c>; text gives a <c>string</c>; TRUE or FALSE gives a
    /// <c>bool</c>; an error gives an <c>int</c>, 0x800A0000 plus Excel's code.
    /// </summary>
    public static class ExcelValues
    {
        private const int ErrorMask = unchecked((int)0xFFFF0000);
        private const int ErrorBase = unchecked((int)0x800A0000);

        /// <summary>
        /// The meaning of one element of a <c>Value2</c>. False, with an empty cell, for a kind Excel never gives, such as
        /// a <c>decimal</c> or NaN; the reader reports it rather than guess.
        /// </summary>
        public static bool TryRead(object element, out CellValue cell)
        {
            switch (element)
            {
                case null:
                    cell = CellValue.Empty;
                    return true;
                case double number when !double.IsNaN(number) && !double.IsInfinity(number):
                    cell = CellValue.FromNumber(number);
                    return true;
                case string text:
                    cell = CellValue.FromText(text);
                    return true;
                case bool boolean:
                    cell = CellValue.FromBoolean(boolean);
                    return true;
                case int code when (code & ErrorMask) == ErrorBase && (code & 0xFFFF) != 0:
                    cell = CellValue.FromError(code & 0xFFFF);
                    return true;
                default:
                    cell = CellValue.Empty;
                    return false;
            }
        }

        /// <summary>
        /// The element a <c>Value2</c> read gives for a value, and a write takes, an error aside: <c>null</c>, a <c>double</c>, a
        /// <c>string</c>, a <c>bool</c>, or for an error the <c>Int32</c> 0x800A0000 plus its code (SP-E1 Q8, #128).
        /// Excel takes that <c>Int32</c> for a number when it is written, so the host wraps it first (#2010).
        /// <see cref="TryRead"/> of the result gives the value back.
        /// </summary>
        public static object ToValue2(CellValue cell)
        {
            switch (cell.Kind)
            {
                case CellKind.Number:
                    return cell.Number;
                case CellKind.Text:
                    return cell.Text;
                case CellKind.Boolean:
                    return cell.Boolean;
                case CellKind.Error:
                    return ErrorBase + cell.ErrorCode;
                default:
                    return null;
            }
        }

        /// <summary>
        /// The elements of a <c>Value2</c> that covers <paramref name="rows"/> by <paramref name="columns"/> cells, as a
        /// 0-based [row, column] array. A shape that does not fit those counts is the caller's mistake, and throws.
        /// </summary>
        public static object[,] ToGrid(object value2, int rows, int columns)
        {
            return ToGrid(value2, rows, columns, nameof(value2));
        }

        // ToGrid, with the caller's own name for the value in a refusal, so the refusal says which read did not fit.
        internal static object[,] ToGrid(object value2, int rows, int columns, string valueName)
        {
            if (rows < 0) throw new ArgumentOutOfRangeException(nameof(rows));
            if (columns < 0) throw new ArgumentOutOfRangeException(nameof(columns));

            var grid = new object[rows, columns];
            if (rows == 0 || columns == 0)
            {
                if (value2 != null) throw new ArgumentException("No cells give no value.", valueName);
                return grid;
            }

            if (value2 is object[,] array)
            {
                if (array.GetLength(0) != rows || array.GetLength(1) != columns)
                {
                    throw new ArgumentException(string.Format(CultureInfo.InvariantCulture,
                        "The value holds {0} x {1} cells, not {2} x {3}.", array.GetLength(0), array.GetLength(1), rows, columns),
                        valueName);
                }

                int firstRow = array.GetLowerBound(0);
                int firstColumn = array.GetLowerBound(1);
                for (int r = 0; r < rows; r++)
                {
                    for (int c = 0; c < columns; c++)
                        grid[r, c] = array[firstRow + r, firstColumn + c];
                }
                return grid;
            }

            if (value2 is Array) throw new ArgumentException("Value2 never gives an array of that kind.", valueName);
            if (rows != 1 || columns != 1)
            {
                throw new ArgumentException(string.Format(CultureInfo.InvariantCulture,
                    "A single value covers one cell, not {0} x {1}.", rows, columns), valueName);
            }

            grid[0, 0] = value2;
            return grid;
        }

        /// <summary>
        /// The meaning of a body's <c>Range.HasFormula</c>: TRUE or FALSE when every cell agrees, and a null value
        /// (<c>DBNull</c>) when only some cells hold a formula. That answer is unverified until the Excel spike, so both
        /// <c>DBNull</c> and <c>null</c> are read as true: a formula is assumed rather than missed (SR-l).
        /// </summary>
        public static bool ReadHasFormula(object value)
        {
            return ReadHasFormula(value, nameof(value));
        }

        // ReadHasFormula, with the caller's own name for the value in a refusal.
        internal static bool ReadHasFormula(object value, string valueName)
        {
            if (value is bool flag) return flag;
            if (value == null || value is DBNull) return true;
            throw new ArgumentException("HasFormula is TRUE, FALSE or null, never a " + value.GetType().Name + ".", valueName);
        }
    }
}
