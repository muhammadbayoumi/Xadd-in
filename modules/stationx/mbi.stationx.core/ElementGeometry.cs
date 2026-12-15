using System;

namespace mbi.stationx.core
{
    /// <summary>
    /// One element in its own frame: starting at the origin with heading 0 (facts-geometry 1.2-1.3). The road axis
    /// rotates and moves the result to the element's start.
    /// </summary>
    internal static class ElementGeometry
    {
        /// <summary>The largest |phase| one series evaluation handles (radians); longer clothoids are chained.</summary>
        private const double PhasePerPiece = 1.0;

        /// <summary>The series stops when the remaining terms are below this fraction of the sum.</summary>
        private const double SeriesRelativeStop = 1e-17;

        /// <summary>
        /// Terms the series may take. With |a| + |b| &lt;= 1 it converges in about 20; reaching the cap is a bug, never
        /// a data problem.
        /// </summary>
        private const int MaxTerms = 61;

        /// <summary>
        /// The point, turn and curvature at distance <paramref name="t"/> along an element in its own frame.
        /// Straight: (t, 0). Arc: the chord form, which has no 1 - cos cancellation for a small κt. Clothoid: the
        /// chained local series, never through a parent clothoid, so a nearly circular transition is safe.
        /// </summary>
        internal static void Local(ElementKind kind, double length, double k1, double k2, double t,
                                   out double x, out double y, out double turn, out double curvature)
        {
            switch (kind)
            {
                case ElementKind.Straight:
                    x = t;
                    y = 0.0;
                    turn = 0.0;
                    curvature = 0.0;
                    return;
                case ElementKind.Arc:
                {
                    double half = 0.5 * k1 * t;
                    double chord = half == 0.0 ? t : t * (Math.Sin(half) / half);
                    x = chord * Math.Cos(half);
                    y = chord * Math.Sin(half);
                    turn = k1 * t;
                    curvature = k1;
                    return;
                }
                case ElementKind.Clothoid:
                {
                    double rate = (k2 - k1) / length;
                    Spiral(k1, rate, t, out x, out y, out turn);
                    curvature = k1 + rate * t;
                    return;
                }
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown element kind.");
            }
        }

        /// <summary>
        /// A curve whose curvature is linear in length: start at the origin with heading 0 and curvature
        /// <paramref name="k1"/>, curvature rate <paramref name="rate"/>. The length is cut into equal pieces of
        /// |phase| &lt;= 1; each piece runs the series in its own frame and is turned by the heading at its start,
        /// computed directly from k1 and the rate, never accumulated (facts-geometry 1.3).
        /// </summary>
        internal static void Spiral(double k1, double rate, double t, out double x, out double y, out double turn)
        {
            turn = k1 * t + 0.5 * rate * t * t;
            x = 0.0;
            y = 0.0;
            if (t == 0.0) return;

            double kMax = Math.Max(Math.Abs(k1), Math.Abs(k1 + rate * t));
            double phase = kMax * t + 0.5 * Math.Abs(rate) * t * t;
            int pieces = Math.Max(1, (int)Math.Ceiling(phase / PhasePerPiece));
            double h = t / pieces;
            var aPowers = new double[MaxTerms];
            var bPowers = new double[MaxTerms];
            for (int i = 0; i < pieces; i++)
            {
                double u = i * h;
                double kU = k1 + rate * u;
                double headingU = k1 * u + 0.5 * rate * u * u;
                double p;
                double q;
                LocalSeries(kU * h, 0.5 * rate * h * h, aPowers, bPowers, out p, out q);
                double cos = Math.Cos(headingU);
                double sin = Math.Sin(headingU);
                x += h * (p * cos - q * sin);
                y += h * (p * sin + q * cos);
            }
        }

        /// <summary>
        /// (P, Q) = ∫0^1 (cos θ(w), sin θ(w)) dw with θ(w) = a w + b w²: the power series of exp(iθ) integrated term by
        /// term, with ∫0^1 θ(w)^n dw = Σj C(n, j) a^(n-j) b^j / (n + j + 1). With |a| + |b| &lt;= 1 the rounding stays
        /// below e·2^-53 relative and about 20 terms reach 1e-17.
        /// </summary>
        private static void LocalSeries(double a, double b, double[] aPowers, double[] bPowers,
                                        out double p, out double q)
        {
            double bound = Math.Abs(a) + Math.Abs(b);
            aPowers[0] = 1.0;
            bPowers[0] = 1.0;
            double re = 0.0;
            double im = 0.0;
            double inverseFactorial = 1.0;
            double tail = 1.0;
            for (int n = 0; n < MaxTerms; n++)
            {
                if (n > 0)
                {
                    aPowers[n] = aPowers[n - 1] * a;
                    bPowers[n] = bPowers[n - 1] * b;
                    inverseFactorial /= n;
                    tail *= bound / n;
                }
                double integral = 0.0;
                double binomial = 1.0;
                for (int j = 0; j <= n; j++)
                {
                    integral += binomial * aPowers[n - j] * bPowers[j] / (n + j + 1);
                    binomial = binomial * (n - j) / (j + 1);
                }
                double term = integral * inverseFactorial;
                switch (n % 4)
                {
                    case 0: re += term; break;
                    case 1: im += term; break;
                    case 2: re -= term; break;
                    default: im -= term; break;
                }
                // The remaining terms are bounded by bound^(n+1) / (n+1)! * e^bound.
                if (n >= 2 && tail * bound / (n + 1) * 3.0 <= SeriesRelativeStop * (Math.Abs(re) + Math.Abs(im)))
                {
                    p = re;
                    q = im;
                    return;
                }
            }
            throw new InvalidOperationException("The clothoid series did not converge; a piece's phase was too large.");
        }
    }
}
