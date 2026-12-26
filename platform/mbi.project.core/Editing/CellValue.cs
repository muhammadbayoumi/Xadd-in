using System;
using System.Globalization;

namespace mbi.platform.editing
{
    /// <summary>What a cell holds, as Excel's <c>Range.Value2</c> gives it (design 3.6.1).</summary>
    public enum CellKind
    {
        /// <summary>An empty cell: <c>Value2</c> gave <c>null</c>.</summary>
        Empty,

        /// <summary>A number. Dates and times are numbers too, because <c>Value2</c> gives them as doubles.</summary>
        Number,

        /// <summary>Text, exactly as the cell holds it.</summary>
        Text,

        /// <summary>TRUE or FALSE.</summary>
        Boolean,

        /// <summary>An error value such as #DIV/0! or #N/A.</summary>
        Error,
    }

    /// <summary>
    /// One cell's value as <c>Range.Value2</c> gave it (design 3.6.1): never parsed with a culture and never converted.
    /// A number keeps its exact bits, except that -0 and the subnormals become +0, which is what Excel stores
    /// (SP-E1 SP-X5, #128).
    /// </summary>
    public struct CellValue : IEquatable<CellValue>
    {
        // The smallest normal double. Below it Excel stores zero (#128, SP-X5).
        private const double SmallestNormal = 2.2250738585072014E-308;

        private readonly double _number;
        private readonly string _text;
        private readonly bool _boolean;
        private readonly int _errorCode;

        private CellValue(CellKind kind, double number, string text, bool boolean, int errorCode)
        {
            Kind = kind;
            _number = number;
            _text = text;
            _boolean = boolean;
            _errorCode = errorCode;
        }

        /// <summary>An empty cell. It is also the value of <c>default(CellValue)</c>.</summary>
        public static readonly CellValue Empty = default(CellValue);

        /// <summary>What the cell holds.</summary>
        public CellKind Kind { get; }

        /// <summary>The number, when <see cref="Kind"/> is <see cref="CellKind.Number"/>; otherwise 0.</summary>
        public double Number => _number;

        /// <summary>The text, when <see cref="Kind"/> is <see cref="CellKind.Text"/>; otherwise <c>null</c>.</summary>
        public string Text => _text;

        /// <summary>The value, when <see cref="Kind"/> is <see cref="CellKind.Boolean"/>; otherwise <c>false</c>.</summary>
        public bool Boolean => _boolean;

        /// <summary>
        /// Excel's code for the error, such as 2007 for #DIV/0!, when <see cref="Kind"/> is <see cref="CellKind.Error"/>;
        /// otherwise 0. <see cref="ExcelErrors.NameOf"/> gives its name.
        /// </summary>
        public int ErrorCode => _errorCode;

        /// <summary>
        /// Whether the cell looks empty: it is empty, or its text is empty or only white space (a formula that returns ""
        /// gives such text; SP-E1 Q8, #128). A required value, a key and a fully blank row are judged by this.
        /// </summary>
        public bool IsBlank => Kind == CellKind.Empty || (Kind == CellKind.Text && string.IsNullOrWhiteSpace(_text));

        /// <summary>A number. -0 and the subnormals become +0, as Excel stores them; NaN and infinities are refused.</summary>
        public static CellValue FromNumber(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
                throw new ArgumentOutOfRangeException(nameof(value), "A cell cannot hold NaN or an infinity.");
            return new CellValue(CellKind.Number, Math.Abs(value) < SmallestNormal ? 0.0 : value, null, false, 0);
        }

        /// <summary>Text, kept exactly; an empty string is text, not an empty cell.</summary>
        public static CellValue FromText(string value)
        {
            if (value == null) throw new ArgumentNullException(nameof(value));
            return new CellValue(CellKind.Text, 0, value, false, 0);
        }

        /// <summary>TRUE or FALSE.</summary>
        public static CellValue FromBoolean(bool value) => new CellValue(CellKind.Boolean, 0, null, value, 0);

        /// <summary>An error value, from Excel's positive code for it, such as 2042 for #N/A.</summary>
        public static CellValue FromError(int errorCode)
        {
            if (errorCode <= 0) throw new ArgumentOutOfRangeException(nameof(errorCode), "An error code is positive.");
            return new CellValue(CellKind.Error, 0, null, false, errorCode);
        }

        /// <summary>The same kind and the same value; numbers compare by value, text ordinally.</summary>
        public bool Equals(CellValue other)
        {
            if (Kind != other.Kind) return false;
            switch (Kind)
            {
                case CellKind.Number: return _number == other._number;
                case CellKind.Text: return string.Equals(_text, other._text, StringComparison.Ordinal);
                case CellKind.Boolean: return _boolean == other._boolean;
                case CellKind.Error: return _errorCode == other._errorCode;
                default: return true;
            }
        }

        /// <summary>See <see cref="Equals(CellValue)"/>.</summary>
        public override bool Equals(object obj) => obj is CellValue other && Equals(other);

        /// <summary>A hash that agrees with <see cref="Equals(CellValue)"/>.</summary>
        public override int GetHashCode()
        {
            switch (Kind)
            {
                case CellKind.Number: return _number.GetHashCode();
                case CellKind.Text: return StringComparer.Ordinal.GetHashCode(_text);
                case CellKind.Boolean: return _boolean ? 3 : 2;
                case CellKind.Error: return _errorCode;
                default: return 0;
            }
        }

        /// <summary>Equality as <see cref="Equals(CellValue)"/>.</summary>
        public static bool operator ==(CellValue left, CellValue right) => left.Equals(right);

        /// <summary>Inequality as <see cref="Equals(CellValue)"/>.</summary>
        public static bool operator !=(CellValue left, CellValue right) => !left.Equals(right);

        /// <summary>
        /// The value as a person reads it, culture-free: a number in G17 with the invariant culture (design 3.6.6; "R"
        /// can fail to round-trip in a 64-bit .NET Framework process), TRUE or FALSE, the error's name, the text itself,
        /// or "" for an empty cell. Never parsed back.
        /// </summary>
        public override string ToString()
        {
            switch (Kind)
            {
                case CellKind.Number: return _number.ToString("G17", CultureInfo.InvariantCulture);
                case CellKind.Text: return _text;
                case CellKind.Boolean: return _boolean ? "TRUE" : "FALSE";
                case CellKind.Error: return ExcelErrors.NameOf(_errorCode);
                default: return string.Empty;
            }
        }
    }

    /// <summary>Excel's error values and their names (the codes of <c>XlCVError</c>; #128 Q8).</summary>
    public static class ExcelErrors
    {
        /// <summary>The name Excel shows for an error code, such as "#DIV/0!", or "#ERROR(code)" for a code it does not know.</summary>
        public static string NameOf(int errorCode)
        {
            switch (errorCode)
            {
                case 2000: return "#NULL!";
                case 2007: return "#DIV/0!";
                case 2015: return "#VALUE!";
                case 2023: return "#REF!";
                case 2029: return "#NAME?";
                case 2036: return "#NUM!";
                case 2042: return "#N/A";
                case 2043: return "#GETTING_DATA";
                case 2045: return "#SPILL!";
                case 2046: return "#CONNECT!";
                case 2047: return "#BLOCKED!";
                case 2048: return "#UNKNOWN!";
                case 2049: return "#FIELD!";
                case 2050: return "#CALC!";
                default: return "#ERROR(" + errorCode.ToString(CultureInfo.InvariantCulture) + ")";
            }
        }

        /// <summary>The code of an error by the name Excel shows and a file holds, such as "#DIV/0!"; false for a name it does not know.</summary>
        public static bool TryCodeOf(string name, out int errorCode)
        {
            foreach (int code in new[] { 2000, 2007, 2015, 2023, 2029, 2036, 2042, 2043, 2045, 2046, 2047, 2048, 2049, 2050 })
            {
                errorCode = code;
                if (string.Equals(NameOf(code), name, StringComparison.OrdinalIgnoreCase)) return true;
            }
            errorCode = 0;
            return false;
        }
    }
}
