using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace mbi.stationx.core
{
    /// <summary>World plan coordinates in metres: E to the east, N to the north.</summary>
    public readonly struct PlanPoint
    {
        /// <summary>Creates a point from its easting and northing in metres.</summary>
        public PlanPoint(double e, double n)
        {
            E = e;
            N = n;
        }

        /// <summary>Easting, metres.</summary>
        public double E { get; }

        /// <summary>Northing, metres.</summary>
        public double N { get; }
    }

    /// <summary>Whether an <see cref="Evaluation{T}"/> holds a value, and why not when it does not.</summary>
    public enum EvaluationStatus
    {
        /// <summary>The value exists.</summary>
        Ok = 0,

        /// <summary>
        /// The request lies outside what the object defines, such as a station beyond its first or last row or
        /// element; each method says what else. Never extrapolated, never clamped (design 4.4.1, rule 5).
        /// </summary>
        OutsideRange = 1,

        /// <summary>Two or more answers are equally good, for example a point at a centre of curvature.</summary>
        Ambiguous = 2,
    }

    /// <summary>
    /// A value at a station or a point, or the reason there is none. It is never an extrapolation.
    /// </summary>
    /// <typeparam name="T">The value's type.</typeparam>
    public readonly struct Evaluation<T>
    {
        private Evaluation(EvaluationStatus status, T value, double requested, double rangeFrom, double rangeTo)
        {
            Status = status;
            Value = value;
            Requested = requested;
            RangeFrom = rangeFrom;
            RangeTo = rangeTo;
        }

        /// <summary>A value that exists.</summary>
        public static Evaluation<T> Of(T value)
        {
            return new Evaluation<T>(EvaluationStatus.Ok, value, double.NaN, double.NaN, double.NaN);
        }

        /// <summary>
        /// No value: <paramref name="requested"/> lies outside the range from <paramref name="from"/> to
        /// <paramref name="to"/>; both bounds are NaN when no station range applies.
        /// </summary>
        public static Evaluation<T> Outside(double requested, double from, double to)
        {
            return new Evaluation<T>(EvaluationStatus.OutsideRange, default(T), requested, from, to);
        }

        /// <summary>No single value: two or more answers are equally good.</summary>
        public static Evaluation<T> AmbiguousAt(double requested)
        {
            return new Evaluation<T>(EvaluationStatus.Ambiguous, default(T), requested, double.NaN, double.NaN);
        }

        /// <summary>The same failure, carried to another value type.</summary>
        internal static Evaluation<T> FailedLike<TOther>(Evaluation<TOther> failed)
        {
            if (failed.IsOk)
                throw new ArgumentException("Only a failed evaluation can be carried over.", nameof(failed));
            return new Evaluation<T>(failed.Status, default(T), failed.Requested, failed.RangeFrom, failed.RangeTo);
        }

        /// <summary>Whether the value exists, and why not.</summary>
        public EvaluationStatus Status { get; }

        /// <summary>True when <see cref="Value"/> holds the answer.</summary>
        public bool IsOk
        {
            get { return Status == EvaluationStatus.Ok; }
        }

        /// <summary>The value; <c>default(T)</c> unless <see cref="IsOk"/>.</summary>
        public T Value { get; }

        /// <summary>The station asked for, for the words of the issue; NaN when the request was not a station.</summary>
        public double Requested { get; }

        /// <summary>Start of the range that was not met; NaN when none applies.</summary>
        public double RangeFrom { get; }

        /// <summary>End of the range that was not met; NaN when none applies.</summary>
        public double RangeTo { get; }
    }

    /// <summary>
    /// An object built from inputs, or the issues that stopped it (owner ruling R4: an Error blocks only what it
    /// feeds). Warnings and Info never stop a build.
    /// </summary>
    /// <typeparam name="T">The built object's type.</typeparam>
    public sealed class Built<T> where T : class
    {
        internal Built(T value, IEnumerable<Issue> issues)
        {
            if (issues == null) throw new ArgumentNullException(nameof(issues));
            Issues = new ReadOnlyCollection<Issue>(issues.ToList());
            bool stopped = Issues.Any(i => i.Severity == IssueSeverity.Error);
            if (stopped && value != null)
                throw new ArgumentException("An object stopped by an Error carries no value.", nameof(value));
            if (!stopped && value == null)
                throw new ArgumentException("An object with no Error must carry its value.", nameof(value));
            Value = value;
        }

        /// <summary>The object; null when an Error stopped it.</summary>
        public T Value { get; }

        /// <summary>Every issue found while building, Errors, Warnings and Info alike.</summary>
        public IReadOnlyList<Issue> Issues { get; }

        /// <summary>True when the object was built.</summary>
        public bool IsAvailable
        {
            get { return Value != null; }
        }
    }

    /// <summary>The core's numeric limits (design 4.4.3).</summary>
    public static class Precision
    {
        /// <summary>
        /// A station within this distance (m) of a range's end belongs to the range: the sum of element lengths
        /// may end at 2649.9999999999995 when 2650 was meant.
        /// </summary>
        public const double StationSlack = 1e-9;

        /// <summary>The inverse (a point to its station and offset) stops when |g| is below this (m).</summary>
        public const double InverseStop = 1e-10;

        /// <summary>
        /// A level difference no more than this (m) past the matching tolerance is within it: heights typed to the
        /// millimetre that differ by exactly the tolerance can differ by a hair more in binary, as 17.25 - 17.22 is
        /// 0.030000000000001137 (merge gate, #103; #100).
        /// </summary>
        public const double LevelSlack = 1e-9;
    }
}
