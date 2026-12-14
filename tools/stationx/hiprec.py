"""High-precision reference for the StationX geometry (Python decimal, 60 significant digits).

Used to produce the expected values of the test vectors and to measure the error of the double-precision
implementation in sxgeom.py. It shares no code with sxgeom.py and, where it can, uses a different algorithm:
  - clothoid segment: the local power series evaluated in ONE piece at 60 digits (sxgeom chains double pieces), and,
    independently, the "parent clothoid" formula through the power series of the normalized Fresnel integrals
    (facts-geometry.md 1.3);
  - circular vertical curve: the circle equation with a 60-digit square root.
Same conventions as sxgeom.py (math frame: heading counter-clockwise from east, curvature and offsets + left).
"""
from decimal import Decimal as D, getcontext

getcontext().prec = 60

ZERO, ONE, TWO = D(0), D(1), D(2)


def dec(x):
    """Decimal from a number written in decimal (str round trip keeps the decimal intent of the input)."""
    if isinstance(x, D):
        return x
    return D(repr(x)) if isinstance(x, float) else D(x)


def pi():
    getcontext().prec += 4
    three = D(3)
    lasts, t, s, n, na, d, da = 0, three, 3, 1, 0, 0, 24
    while s != lasts:
        lasts = s
        n, na = n + na, na + 8
        d, da = d + da, da + 32
        t = (t * n) / d
        s += t
    getcontext().prec -= 4
    return +s


PI = pi()
TWO_PI = 2 * PI
HALF_PI = PI / 2


def _reduce(x):
    k = (x / TWO_PI).to_integral_value()
    return x - k * TWO_PI


def cos(x):
    x = _reduce(x)
    getcontext().prec += 4
    i, lasts, s, fact, num, sign = 0, 0, ONE, 1, ONE, 1
    while s != lasts:
        lasts = s
        i += 2
        fact *= i * (i - 1)
        num *= x * x
        sign = -sign
        s += num / fact * sign
    getcontext().prec -= 4
    return +s


def sin(x):
    x = _reduce(x)
    getcontext().prec += 4
    i, lasts, s, fact, num, sign = 1, 0, x, 1, x, 1
    while s != lasts:
        lasts = s
        i += 2
        fact *= i * (i - 1)
        num *= x * x
        sign = -sign
        s += num / fact * sign
    getcontext().prec -= 4
    return +s


def sqrt(x):
    return x.sqrt()


def atan(x):
    if x == 0:
        return ZERO
    if x < 0:
        return -atan(-x)
    if x > 1:
        return HALF_PI - atan(ONE / x)
    getcontext().prec += 6
    halvings = 0
    while x > D("0.05"):
        x = x / (ONE + sqrt(ONE + x * x))
        halvings += 1
    s, term, n, x2 = x, x, 1, x * x
    while True:
        term = -term * x2
        n += 2
        add = term / n
        if abs(add) < D(10) ** (-(getcontext().prec + 2)):
            break
        s += add
    s = s * (2 ** halvings)
    getcontext().prec -= 6
    return +s


def atan2(y, x):
    if x > 0:
        return atan(y / x)
    if x < 0:
        return atan(y / x) + (PI if y >= 0 else -PI)
    return HALF_PI if y > 0 else (-HALF_PI if y < 0 else ZERO)


# ----------------------------------------------------------------------------------------------------------------
# Clothoid segment
# ----------------------------------------------------------------------------------------------------------------

def spiral_local(k1, c, t):
    """(x, y, heading) at arc length t of a curve starting at the origin with heading 0, curvature k1 and curvature
    rate c, by the local power series in one piece (no chaining):
        integral_0^t exp(i(k1 u + c u^2/2)) du = t * sum_n i^n/n! * sum_j C(n,j) a^(n-j) b^j / (n+j+1),
        a = k1 t, b = c t^2 / 2."""
    k1, c, t = dec(k1), dec(c), dec(t)
    if t == 0:
        return ZERO, ZERO, ZERO
    a = k1 * t
    b = c * t * t / 2
    theta = abs(a) + abs(b)
    eps = D(10) ** (-(getcontext().prec + 5))
    re = ZERO
    im = ZERO
    inv_fact = ONE
    tail = ONE
    ap, bp = [ONE], [ONE]
    n = 0
    while True:
        if n > 0:
            ap.append(ap[-1] * a)
            bp.append(bp[-1] * b)
            inv_fact /= n
            tail = tail * theta / n
        q = ZERO
        binom = 1
        for j in range(n + 1):
            q += binom * ap[n - j] * bp[j] / (n + j + 1)
            binom = binom * (n - j) // (j + 1)
        term = q * inv_fact
        r = n % 4
        if r == 0:
            re += term
        elif r == 1:
            im += term
        elif r == 2:
            re -= term
        else:
            im -= term
        if n > 4 and tail * theta < eps:
            break
        n += 1
        if n > 400:
            raise ArithmeticError("series did not converge")
    return t * re, t * im, a + b


def fresnel(z):
    """Normalized Fresnel integrals C(z), S(z) by their power series (facts-geometry.md 1.3), 60 digits:
    C = sum (-1)^n (pi/2)^(2n) z^(4n+1) / ((2n)! (4n+1)), S = sum (-1)^n (pi/2)^(2n+1) z^(4n+3) / ((2n+1)! (4n+3))."""
    z = dec(z)
    getcontext().prec += 30          # the alternating series loses digits for large z
    h = PI / 2
    c = ZERO
    s = ZERO
    n = 0
    eps = D(10) ** (-(getcontext().prec))
    pw = ONE                         # (pi/2)^(2n) or ^(2n+1) handled below
    fact2n = ONE                     # (2n)!
    while True:
        tc = (-1) ** n * h ** (2 * n) / (fact2n * (4 * n + 1)) * z ** (4 * n + 1)
        fact2n1 = fact2n * (2 * n + 1)
        ts = (-1) ** n * h ** (2 * n + 1) / (fact2n1 * (4 * n + 3)) * z ** (4 * n + 3)
        c += tc
        s += ts
        if n > 3 and abs(tc) < eps and abs(ts) < eps:
            break
        n += 1
        fact2n = fact2n1 * (2 * n)
    getcontext().prec -= 30
    return +c, +s


def spiral_local_parent(k1, c, t):
    """Same integral as spiral_local through the parent clothoid (completing the square):
        k1 u + c u^2/2 = (c/2)(u + k1/c)^2 - k1^2/(2c);  integral_0^w exp(i c u^2/2) du = A (C(w/A) + i sgn(c) S(w/A)),
        A = sqrt(pi/|c|).  Independent of spiral_local; valid for c != 0 (the reference uses it as a cross-check)."""
    k1, c, t = dec(k1), dec(c), dec(t)
    sg = ONE if c > 0 else -ONE
    A = sqrt(PI / abs(c))
    w0 = k1 / c
    c0, s0 = fresnel(w0 / A)
    c1, s1 = fresnel((t + w0) / A)
    gx, gy = A * (c1 - c0), A * sg * (s1 - s0)
    ph = -(k1 * k1) / (2 * c)
    cp, sp = cos(ph), sin(ph)
    return gx * cp - gy * sp, gx * sp + gy * cp, k1 * t + c * t * t / 2


# ----------------------------------------------------------------------------------------------------------------
# Alignment, offsets
# ----------------------------------------------------------------------------------------------------------------

def element_local(kind, length, k1, k2, t):
    length, k1, k2, t = dec(length), dec(k1), dec(k2), dec(t)
    if kind == "line":
        return t, ZERO, ZERO, ZERO
    if kind == "arc":
        return sin(k1 * t) / k1, (ONE - cos(k1 * t)) / k1, k1 * t, k1
    c = (k2 - k1) / length
    x, y, dphi = spiral_local(k1, c, t)
    return x, y, dphi, k1 + c * t


class Alignment:
    """elements: list of (kind, length, k1, k2) with math-frame curvature."""

    def __init__(self, start_e, start_n, start_heading, start_station, elements):
        self.e0, self.n0 = dec(start_e), dec(start_n)
        self.phi0, self.s0 = dec(start_heading), dec(start_station)
        self.el = [(k, dec(L), dec(a), dec(b)) for k, L, a, b in elements]
        self.starts = []
        s, x, y, phi = self.s0, ZERO, ZERO, self.phi0
        for kind, L, a, b in self.el:
            self.starts.append((s, x, y, phi))
            lx, ly, dphi, _ = element_local(kind, L, a, b, L)
            cp, sp = cos(phi), sin(phi)
            x, y = x + lx * cp - ly * sp, y + lx * sp + ly * cp
            phi += dphi
            s += L
        self.s_end = s

    def point(self, s, v=0):
        s, v = dec(s), dec(v)
        i = len(self.el) - 1
        while i > 0 and s < self.starts[i][0]:
            i -= 1
        kind, L, a, b = self.el[i]
        s_i, x_i, y_i, phi_i = self.starts[i]
        lx, ly, dphi, k = element_local(kind, L, a, b, s - s_i)
        cp, sp = cos(phi_i), sin(phi_i)
        x = x_i + lx * cp - ly * sp
        y = y_i + lx * sp + ly * cp
        phi = phi_i + dphi
        x -= v * sin(phi)
        y += v * cos(phi)
        return self.e0 + x, self.n0 + y, phi, k


# ----------------------------------------------------------------------------------------------------------------
# Profile
# ----------------------------------------------------------------------------------------------------------------

def profile_at(pvis, s):
    """pvis: [(station, elevation, curve)] as in sxgeom.Profile; returns (z, grade) at s, 60 digits."""
    p = [(dec(a), dec(b), c) for a, b, c in pvis]
    s = dec(s)
    g = [(z2 - z1) / (s2 - s1) for (s1, z1, _), (s2, z2, _) in zip(p, p[1:])]
    for i in range(1, len(p) - 1):
        s_v, z_v, c = p[i]
        if c is None:
            continue
        g1, g2 = g[i - 1], g[i]
        if c[0] == "sym":
            L = dec(c[1])
            s_a = s_v - L / 2
            if s_a <= s <= s_v + L / 2:
                x = s - s_a
                r = (g2 - g1) / L
                return z_v - g1 * L / 2 + g1 * x + r * x * x / 2, g1 + r * x
        elif c[0] == "unsym":
            L1, L2 = dec(c[1]), dec(c[2])
            if s_v - L1 <= s <= s_v + L2:
                gm = (g1 * L1 + g2 * L2) / (L1 + L2)
                if s <= s_v:
                    x = s - (s_v - L1)
                    r1 = (gm - g1) / L1
                    return z_v - g1 * L1 + g1 * x + r1 * x * x / 2, g1 + r1 * x
                y = (s_v + L2) - s
                r2 = (g2 - gm) / L2
                return z_v + g2 * L2 - g2 * y + r2 * y * y / 2, g2 - r2 * y
        elif c[0] == "circ":
            R = dec(c[1])
            cg = circ_geometry(s_v, z_v, g1, g2, R)
            a1, dl, s_a, z_a, s_e = cg["a1"], cg["dl"], cg["s_a"], cg["z_a"], cg["s_e"]
            if s_a <= s <= s_e:
                if dl > 0:
                    s_c, z_c = s_a - R * sin(a1), z_a + R * cos(a1)
                    h = s - s_c
                    root = sqrt(R * R - h * h)
                    return z_c - root, h / root
                s_c, z_c = s_a + R * sin(a1), z_a - R * cos(a1)
                h = s - s_c
                root = sqrt(R * R - h * h)
                return z_c + root, -h / root
    for i in range(len(p) - 1):
        if s <= p[i + 1][0] or i == len(p) - 2:
            return p[i][1] + g[i] * (s - p[i][0]), g[i]


def circ_geometry(s_v, z_v, g1, g2, R):
    s_v, z_v, g1, g2, R = map(dec, (s_v, z_v, g1, g2, R))
    a1, a2 = atan(g1), atan(g2)
    dl = a2 - a1
    T = R * sin(abs(dl) / 2) / cos(abs(dl) / 2)
    return {"a1": a1, "dl": dl, "T": T, "s_a": s_v - T * cos(a1), "z_a": z_v - T * sin(a1),
            "s_e": s_v + T * cos(a2), "z_e": z_v + T * sin(a2), "Lh": T * (cos(a1) + cos(a2)), "arc": R * abs(dl)}


def crossfall_rise(ql, qr, crown, v):
    ql, qr, crown, v = map(dec, (ql, qr, crown, v))
    z_c = ql * crown if crown <= 0 else -qr * crown
    return z_c + ql * (v - crown) if v >= crown else z_c + qr * (crown - v)


# ----------------------------------------------------------------------------------------------------------------
# Crossfall table, bridge axis, inverse, section placement, level comparison (60 digits)
# ----------------------------------------------------------------------------------------------------------------

def crossfall_at(rows, s):
    """rows: [(station, qL, qR, crown)] linear between rows; returns (qL, qR, crown) at s."""
    r = sorted([tuple(map(dec, row)) for row in rows])
    s = dec(s)
    if len(r) == 1:
        return r[0][1:]
    if s < r[0][0] or s > r[-1][0]:
        raise ValueError("station outside the crossfall table")
    for a, b in zip(r, r[1:]):
        if s <= b[0]:
            t = (s - a[0]) / (b[0] - a[0])
            return tuple(a[i] + t * (b[i] - a[i]) for i in (1, 2, 3))
    return r[-1][1:]


def rise(rows, s, v):
    ql, qr, c = crossfall_at(rows, s)
    return crossfall_rise(ql, qr, c, v)


def offset_value(table, s):
    r = sorted([(dec(a), dec(b)) for a, b in table])
    s = dec(s)
    if len(r) == 1:
        return r[0][1], ZERO
    for (s1, d1), (s2, d2) in zip(r, r[1:]):
        if s <= s2:
            k = (d2 - d1) / (s2 - s1)
            return d1 + k * (s - s1), k
    raise ValueError("station outside the offset table")


def bridge_axis_point(al, table, s):
    d, dd = offset_value(table, s)
    e, n, phi, k = al.point(s, d)
    return e, n, phi, k, d, atan2(dd, ONE - k * d)


def section_frame(al, table, s, skew=0):
    e, n, phi, k, d, _ = bridge_axis_point(al, table, s)
    return e, n, phi + HALF_PI + dec(skew), d


def station_offset(al, e, n, s_guess):
    """Newton on g(s) = (P - C(s)) . T(s) from a starting station (60 digits)."""
    e, n, s = dec(e), dec(n), dec(s_guess)
    for _ in range(100):
        x, y, phi, k = al.point(s)
        cp, sp = cos(phi), sin(phi)
        g = (e - x) * cp + (n - y) * sp
        v = -(e - x) * sp + (n - y) * cp
        step = g / (ONE - k * v)
        s += step
        if abs(step) < D(10) ** -45:
            break
    x, y, phi, k = al.point(s)
    return s, -(e - x) * sin(phi) + (n - y) * cos(phi)


def place_point(al, table, pvis, xrows, s, dX, dY, skew=0, surfacing=0, mode="shear", s_guess=None):
    """Mirror of sxgeom.place_point at 60 digits. For a skewed section the point's station is refined from s_guess
    (the double value), which does not bias the 60-digit root."""
    s, dX, dY, skew, surfacing = map(dec, (s, dX, dY, skew, surfacing))
    e_b, n_b, psi, d = section_frame(al, table, s, skew)
    z_road, _ = profile_at(pvis, s)
    z_ref = z_road + rise(xrows, s, d) - surfacing
    ux, uy = cos(psi), sin(psi)
    if mode == "shear":
        e, n = e_b + dX * ux, n_b + dX * uy
        if skew == 0:
            s_p, v_p = s, d + dX
        else:
            s_p, v_p = station_offset(al, e, n, s if s_guess is None else s_guess)
        z_p, _ = profile_at(pvis, s_p)
        return e, n, z_ref + dY + (z_p + rise(xrows, s_p, v_p)) - (z_road + rise(xrows, s, d))
    # rotate (orthogonal sections, central-difference slope along +dX at the axis point, as sxgeom.place_point)
    if skew != 0:
        raise NotImplementedError("rotation is defined here for orthogonal sections only")
    q = (rise(xrows, s, d + D("0.001")) - rise(xrows, s, d - D("0.001"))) / D("0.002")
    a = atan(q)
    h = dX * cos(a) - dY * sin(a)
    return e_b + h * ux, n_b + h * uy, z_ref + dX * sin(a) + dY * cos(a)


def level_comparison(z_road, rise_v, surfacing, depth, bearing, founding, thickness, designer):
    z_road, rise_v, surfacing, depth, bearing, founding, thickness, designer = map(
        dec, (z_road, rise_v, surfacing, depth, bearing, founding, thickness, designer))
    z_str = z_road + rise_v - surfacing
    z_pier = z_str - depth - bearing
    z_ftop = founding + thickness
    h_cur = z_pier - z_ftop
    return {"z_road": z_road, "z_structure": z_str, "z_pier_top": z_pier, "z_foundation_top": z_ftop,
            "h_current": h_cur, "h_designer": designer, "diff_current_minus_designer": h_cur - designer,
            "diff_designer_minus_current": designer - h_cur}
