using System;

namespace mbi.stationx.core
{
    /// <summary>
    /// Argument checks for programming errors. A blank or unreadable cell never reaches the core: the table reader
    /// reports it and leaves the row out. So a NaN or an infinity here is a caller's mistake, not a data problem.
    /// </summary>
    internal static class Check
    {
        internal static double Finite(double value, string name)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
                throw new ArgumentOutOfRangeException(name, value, "The core takes finite numbers only.");
            return value;
        }

        internal static T NotNull<T>(T value, string name) where T : class
        {
            if (value == null) throw new ArgumentNullException(name);
            return value;
        }
    }
}
