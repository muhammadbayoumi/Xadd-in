using System;
using System.Globalization;

namespace mbi.platform.window
{
    /// <summary>Optional host service for windows with editable tables.</summary>
    public interface IHostTableNumbers
    {
        /// <summary>The number format shared by the host's windows.</summary>
        TableNumberFormat TableNumbers { get; }
    }

    /// <summary>The host's number format for table input and display.</summary>
    public sealed class TableNumberFormat
    {
        private readonly Func<NumberFormatInfo> _read;
        private NumberFormatInfo _last;

        /// <summary>Uses the host's reader on the UI thread.</summary>
        public TableNumberFormat(Func<NumberFormatInfo> read)
        {
            _read = read ?? throw new ArgumentNullException(nameof(read));
        }

        /// <summary>Reads once, keeping the last known format if the host is busy or unavailable.</summary>
        public NumberFormatInfo Read()
        {
            try { _last = _read() ?? _last; }
            catch (Exception) { /* The host may refuse a call while its options are open. */ }
            return _last ?? CultureInfo.CurrentCulture.NumberFormat;
        }

        // Long enough for every group size, with the signs a cell can show.
        private const double Sample = -1234567891.5;

        /// <summary>Whether two formats write numbers the same way.</summary>
        internal static bool Same(NumberFormatInfo one, NumberFormatInfo other) => Sample.ToString("N1", one) == Sample.ToString("N1", other);

        /// <summary>Applies the host's separators to the system format.</summary>
        public static NumberFormatInfo From(bool system, string point, string group, NumberFormatInfo windows)
        {
            // Empty or identical separators are unusable. Keep Windows' own format in either case.
            if (system || string.IsNullOrEmpty(point) || string.IsNullOrEmpty(group) || point == group) return windows;
            var format = (NumberFormatInfo)windows.Clone();
            format.NumberDecimalSeparator = point;
            format.NumberGroupSeparator = group;
            return format;
        }
    }
}
