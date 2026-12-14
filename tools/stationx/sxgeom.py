"""StationX geometry, reference implementation in double precision (pure Python, no third-party packages).

This is the independent implementation of the facts in docs/stationx/facts-geometry.md. It is a reference, not product
code: the product is C# (modules/stationx/mbi.stationx.core). Every function here is written so that it ports line by
line.

Conventions (the "math frame"; see facts-geometry.md section 1.1 for the mapping to other programs):
  - Plan coordinates E (east), N (north) in metres. Internally every computation uses x = E - E0, y = N - N0 relative
    to a local origin (E0, N0) = the alignment start point, so that no large coordinate enters a subtraction or a
    trigonometric function.
  - Heading phi: radians, counter-clockwise from +E (east). Azimuth (bearing) from north, clockwise = 90 deg - phi.
  - Curvature kappa = 1/R: positive when the axis turns left (counter-clockwise), negative when it turns right.
  - Lateral offset v: positive to the LEFT of the axis, looking toward increasing stations.
  - Station s: the distance along the alignment (horizontal projection), metres.
  - Grades g: dz/ds (decimal, 0.05 = 5 %). Crossfall slopes: decimal, per side, measured outward from the crown,
    positive = rising away from the crown (so a normal crown is -0.02 on both sides).
"""
import math

# ----------------------------------------------------------------------------------------------------------------
# 1. Horizontal elements
# ----------------------------------------------------------------------------------------------------------------

PHASE_PER_PIECE = 1.0      # maximum |phase| handled by one local series evaluation (radians); longer -> chained pieces
SERIES_REL_STOP = 1e-17    # stop the series when the term is below this fraction of the running sum


def _local_series(a, b):
    """Return (P, Q) = integral_0^1 (cos theta(w), sin theta(w)) dw with theta(w) = a*w + b*w^2.

    Power series of exp(i*theta) integrated term by term:
        integral_0^1 theta(w)^n dw = sum_j C(n, j) a^(n-j) b^j / (n + j + 1).
    Converges for every a, b; with |a| + |b| <= 1 (the caller chains pieces) the rounding error stays below
    e * 2^-53 relative and about 20 terms reach 1e-17.
    """
    theta = abs(a) + abs(b)          # bound of |theta(w)| on [0, 1]
    ap = [1.0]                       # a^i
    bp = [1.0]                       # b^j
    re = 0.0
    im = 0.0
    inv_fact = 1.0                   # 1 / n!
    tail = 1.0                       # theta^n / n!
    for n in range(0, 61):
        if n > 0:
            ap.append(ap[-1] * a)
            bp.append(bp[-1] * b)
            inv_fact /= n
            tail *= theta / n
        q = 0.0                      # q_n = integral_0^1 theta(w)^n dw
        binom = 1.0                  # C(n, j)
        for j in range(n + 1):
            q += binom * ap[n - j] * bp[j] / (n + j + 1)
            binom = binom * (n - j) / (j + 1)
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
        # remaining terms are bounded by theta^(n+1)/(n+1)! * e^theta
        if n >= 2 and tail * theta / (n + 1) * 3.0 <= SERIES_REL_STOP * (abs(re) + abs(im)):
            return re, im
    raise ArithmeticError("local series did not converge (phase too large)")


def spiral_local(k1, c, t):
    """Local-frame integral of a linear-curvature curve: start at (0, 0) with heading 0 and curvature k1,
    curvature rate c = dkappa/ds. Returns (x, y, heading) at arc length t >= 0.

    The curve is split into m equal pieces so that each piece has |phase| = |k| h + |c| h^2 / 2 <= PHASE_PER_PIECE;
    each piece is evaluated by _local_series in its own frame and rotated by the heading at its start (computed
    directly from k1 and c, never accumulated). Straight (k1 = c = 0) and arc (c = 0) are special cases of the same
    formula, but callers use the closed forms for them.
    """
    if t == 0.0:
        return 0.0, 0.0, 0.0
    kmax = max(abs(k1), abs(k1 + c * t))
    phase = kmax * t + 0.5 * abs(c) * t * t
    m = max(1, int(math.ceil(phase / PHASE_PER_PIECE)))
    h = t / m
    x = 0.0
    y = 0.0
    for i in range(m):
        u = i * h
        k_u = k1 + c * u                       # curvature at the piece start
        th_u = k1 * u + 0.5 * c * u * u        # heading at the piece start
        p, q = _local_series(k_u * h, 0.5 * c * h * h)
        cu = math.cos(th_u)
        su = math.sin(th_u)
        x += h * (p * cu - q * su)
        y += h * (p * su + q * cu)
    return x, y, k1 * t + 0.5 * c * t * t


def _gauss_legendre(n):
    """Nodes and weights of n-point Gauss-Legendre quadrature on [-1, 1] (Newton on P_n)."""
    nodes, weights = [], []
    for i in range(1, n + 1):
        z = math.cos(math.pi * (i - 0.25) / (n + 0.5))
        for _ in range(100):
            p1, p2 = 1.0, 0.0
            for j in range(1, n + 1):
                p3 = p2
                p2 = p1
                p1 = ((2 * j - 1) * z * p2 - (j - 1) * p3) / j
            pp = n * (z * p1 - p2) / (z * z - 1.0)
            z1 = z
            z = z1 - p1 / pp
            if abs(z - z1) < 1e-16:
                break
        nodes.append(z)
        weights.append(2.0 / ((1.0 - z * z) * pp * pp))
    return nodes, weights


_GL10 = _gauss_legendre(10)


def spiral_local_gl(k1, c, t, max_phase=0.25):
    """Second, independent method for the same integral: 10-point Gauss-Legendre on pieces whose heading change is
    at most max_phase. Used only as a cross-check of spiral_local."""
    if t == 0.0:
        return 0.0, 0.0, 0.0
    kmax = max(abs(k1), abs(k1 + c * t))
    phase = kmax * t + 0.5 * abs(c) * t * t
    m = max(1, int(math.ceil(phase / max_phase)))
    h = t / m
    nodes, weights = _GL10
    x = y = 0.0
    for i in range(m):
        a = i * h
        for z, w in zip(nodes, weights):
            u = a + 0.5 * h * (z + 1.0)
            th = k1 * u + 0.5 * c * u * u
            x += 0.5 * h * w * math.cos(th)
            y += 0.5 * h * w * math.sin(th)
    return x, y, k1 * t + 0.5 * c * t * t


def element_local(kind, length, k1, k2, t):
    """(x, y, dphi, kappa) of a point at distance t along an element, in the element's local frame (start at the
    origin, heading 0). kind: 'line', 'arc', 'clothoid'."""
    if kind == "line":
        return t, 0.0, 0.0, 0.0
    if kind == "arc":
        k = k1
        if k == 0.0:
            return t, 0.0, 0.0, 0.0
        half = 0.5 * k * t
        # chord form: stable for small k*t (no 1 - cos cancellation)
        chord = t * (math.sin(half) / half) if half != 0.0 else t
        return chord * math.cos(half), chord * math.sin(half), k * t, k
    if kind == "clothoid":
        c = (k2 - k1) / length
        x, y, dphi = spiral_local(k1, c, t)
        return x, y, dphi, k1 + c * t
    raise ValueError(kind)


class Element:
    """One horizontal element. kappa_start / kappa_end follow the math-frame sign (+ = left)."""

    def __init__(self, kind, length, kappa_start=0.0, kappa_end=None):
        if length <= 0:
            raise ValueError("element length must be positive")
        self.kind = kind
        self.length = float(length)
        self.k1 = float(kappa_start)
        self.k2 = float(kappa_start if kappa_end is None else kappa_end)
        if kind == "line" and (self.k1 != 0.0 or self.k2 != 0.0):
            raise ValueError("a line has zero curvature")
        if kind == "arc" and (self.k1 == 0.0 or self.k1 != self.k2):
            raise ValueError("an arc has one non-zero curvature")
        if kind == "clothoid" and self.k1 == self.k2:
            raise ValueError("a clothoid needs two different curvatures")

    def curvature(self, t):
        return self.k1 + (self.k2 - self.k1) * t / self.length


def line(length):
    return Element("line", length)


def arc(length, radius_left):
    """radius_left > 0 turns left, < 0 turns right."""
    return Element("arc", length, 1.0 / radius_left, 1.0 / radius_left)


def clothoid(length, radius_start_left=math.inf, radius_end_left=math.inf):
    """Radii with the math-frame sign; math.inf (either sign) = straight."""
    k1 = 0.0 if math.isinf(radius_start_left) else 1.0 / radius_start_left
    k2 = 0.0 if math.isinf(radius_end_left) else 1.0 / radius_end_left
    return Element("clothoid", length, k1, k2)


class Alignment:
    """An alignment: start point (E, N), start heading, start station, list of elements (G1: each element starts with
    the end position and heading of the previous one)."""

    def __init__(self, start_e, start_n, start_heading, start_station, elements, origin=None):
        self.e0, self.n0 = (start_e, start_n) if origin is None else origin
        self.start_x = start_e - self.e0
        self.start_y = start_n - self.n0
        self.phi0 = float(start_heading)
        self.s0 = float(start_station)
        self.elements = list(elements)
        self._starts = []        # (s, x, y, phi) at each element start
        s, x, y, phi = self.s0, self.start_x, self.start_y, self.phi0
        for el in self.elements:
            self._starts.append((s, x, y, phi))
            lx, ly, dphi, _ = element_local(el.kind, el.length, el.k1, el.k2, el.length)
            cph, sph = math.cos(phi), math.sin(phi)
            x, y = x + lx * cph - ly * sph, y + lx * sph + ly * cph
            phi += dphi
            s += el.length
        self.s_end = s
        self._end = (s, x, y, phi)

    def _locate(self, s, tol=1e-9):
        if s < self.s0 - tol or s > self.s_end + tol:
            raise ValueError("station %.6f outside the alignment [%.6f, %.6f]" % (s, self.s0, self.s_end))
        for i in range(len(self.elements) - 1, -1, -1):
            if s >= self._starts[i][0] - tol or i == 0:
                return i
        return 0

    def point_local(self, s):
        """(x, y, phi, kappa) on the axis at station s (local coordinates)."""
        i = self._locate(s)
        el = self.elements[i]
        s_i, x_i, y_i, phi_i = self._starts[i]
        t = min(max(s - s_i, 0.0), el.length)
        lx, ly, dphi, k = element_local(el.kind, el.length, el.k1, el.k2, t)
        c, sn = math.cos(phi_i), math.sin(phi_i)
        return x_i + lx * c - ly * sn, y_i + lx * sn + ly * c, phi_i + dphi, k

    def point(self, s, v=0.0):
        """World (E, N), heading phi and curvature at station s, offset v (+ left)."""
        x, y, phi, k = self.point_local(s)
        x -= v * math.sin(phi)
        y += v * math.cos(phi)
        return self.e0 + x, self.n0 + y, phi, k

    def element_starts(self):
        return [(s, self.e0 + x, self.n0 + y, phi) for (s, x, y, phi) in self._starts] + \
               [(self._end[0], self.e0 + self._end[1], self.n0 + self._end[2], self._end[3])]

    # -- inverse: point -> (station, offset) ------------------------------------------------------------------
    def station_offset(self, e, n, step_phase=0.05, step_len=10.0, tol=1e-10):
        """Robust inverse: the station of the foot of the perpendicular from (e, n) and the signed offset (+ left).

        g(s) = (P - C(s)) . T(s) is continuous along a G1 alignment and decreases through every local minimum of the
        distance (g' = -(1 - kappa v) < 0 while |kappa v| < 1). The axis is scanned in steps (heading change <=
        step_phase and length <= step_len); every sign change + -> - is refined by Newton's method safeguarded by
        bisection; the root with the smallest |v| wins. Returns (s, v, info) where info lists all candidates.
        Only a root where g falls through 0 is a foot: where g rises through 0 the point is at a farthest point of
        the axis, such as a point on an end normal beyond the centre of curvature (#100, item 13). That holds at a
        grid node as anywhere else (#106, item 6).
        """
        px, py = e - self.e0, n - self.n0

        def g(s):
            x, y, phi, k = self.point_local(s)
            return (px - x) * math.cos(phi) + (py - y) * math.sin(phi)

        def gd(s):
            x, y, phi, k = self.point_local(s)
            v = -(px - x) * math.sin(phi) + (py - y) * math.cos(phi)
            return -(1.0 - k * v)

        grid = [self.s0]
        for i, el in enumerate(self.elements):
            s_i = self._starts[i][0]
            kmax = max(abs(el.k1), abs(el.k2))
            m = max(1, int(math.ceil(el.length / step_len)), int(math.ceil(kmax * el.length / step_phase)))
            for j in range(1, m + 1):
                grid.append(s_i + el.length * j / m)
        grid[-1] = self.s_end
        cands = []
        gv = [g(s) for s in grid]
        for a, b, ga, gb in zip(grid, grid[1:], gv, gv[1:]):
            if ga >= 0.0 and gb < 0.0:
                lo, hi = a, b
                # a zero of g at the node a is the foot only where g falls there; where it rises, the fall is inside
                s = a if ga == 0.0 and gd(a) < 0.0 else 0.5 * (a + b)
                for _ in range(100):
                    gs = g(s)
                    if abs(gs) < tol:
                        break
                    if gs > 0:
                        lo = s
                    else:
                        hi = s
                    d = gd(s)
                    s_new = s - gs / d if d != 0 else 0.5 * (lo + hi)
                    if not (lo < s_new < hi):
                        s_new = 0.5 * (lo + hi)
                    if abs(s_new - s) < 1e-13:
                        s = s_new
                        break
                    s = s_new
                x, y, phi, k = self.point_local(s)
                v = -(px - x) * math.sin(phi) + (py - y) * math.cos(phi)
                cands.append((s, v))
        # a foot at either end counts where g falls there and its root, s - g / g', lies within the 1e-9 m slack of
        # that end, widened by the rounding of the point's own coordinates over 1 - kappa v (#100, item 13)
        rounding = 4.0 * 2.0 ** -52 * max(1.0, abs(e), abs(n))
        for end in (self.s0, self.s_end):
            d = gd(end)
            reach = max(1e-9, rounding / -d) if d < 0.0 else 0.0
            if d < 0.0 and abs(g(end) / d) <= reach and not any(abs(s - end) <= max(reach, 1e-7) for s, _ in cands):
                x, y, phi, k = self.point_local(end)
                cands.append((end, -(px - x) * math.sin(phi) + (py - y) * math.cos(phi)))
        # de-duplicate roots found twice at a grid node
        uniq = []
        for s, v in cands:
            if not any(abs(s - s2) < 1e-7 for s2, _ in uniq):
                uniq.append((s, v))
        if not uniq:
            return None, None, {"reason": "no perpendicular foot on the axis (point before the start or after the end)"}
        uniq.sort(key=lambda sv: abs(sv[1]))
        s, v = uniq[0]
        info = {"candidates": uniq}
        if len(uniq) > 1 and abs(abs(uniq[1][1]) - abs(v)) < 1e-6:
            info["ambiguous"] = True
        return s, v, info


# ----------------------------------------------------------------------------------------------------------------
# 1b. A secondary axis at a lateral offset from the alignment
# ----------------------------------------------------------------------------------------------------------------

class OffsetLaw:
    """Lateral offset of the secondary axis from the alignment, d(s) (+ left): constant, or linear between stations."""

    def __init__(self, table):
        # table: list of (station, offset); one row = constant
        self.rows = sorted((float(s), float(d)) for s, d in table)

    def value(self, s):
        r = self.rows
        if len(r) == 1:
            return r[0][1], 0.0
        if s < r[0][0] - 1e-9 or s > r[-1][0] + 1e-9:
            raise ValueError("station outside the offset table")
        for (s1, d1), (s2, d2) in zip(r, r[1:]):
            if s <= s2 + 1e-12:
                slope = (d2 - d1) / (s2 - s1)
                return d1 + slope * (s - s1), slope
        return r[-1][1], 0.0


def bridge_axis_point(al, law, s):
    """The secondary axis's point at the alignment's station s: (E, N, phi, kappa, d, psi), phi and kappa the
    alignment's, psi the angle between the secondary axis's tangent and the alignment's (0 when d is constant)."""
    d, dd = law.value(s)
    e, n, phi, k = al.point(s, d)
    psi = math.atan2(dd, 1.0 - k * d)
    return e, n, phi, k, d, psi


# ----------------------------------------------------------------------------------------------------------------
# 2. Vertical profile (PVI based)
# ----------------------------------------------------------------------------------------------------------------

class Profile:
    """PVIs [(station, elevation, curve)] where curve is None, ('sym', L), ('unsym', L1, L2) or ('circ', R).
    The first and last PVI carry no curve. Grades are straight lines between consecutive PVIs."""

    def __init__(self, pvis):
        self.p = [(float(s), float(z), c) for s, z, c in pvis]
        if len(self.p) < 2:
            raise ValueError("a profile needs at least two PVIs")
        for (s1, _, _), (s2, _, _) in zip(self.p, self.p[1:]):
            if not s2 > s1:
                raise ValueError("PVI stations must increase")
        if self.p[0][2] is not None or self.p[-1][2] is not None:
            raise ValueError("the first and last PVI carry no curve")
        self.g = [(z2 - z1) / (s2 - s1) for (s1, z1, _), (s2, z2, _) in zip(self.p, self.p[1:])]
        self.curves = []          # (s_begin, s_end, evaluator)
        for i in range(1, len(self.p) - 1):
            s_v, z_v, c = self.p[i]
            if c is None:
                continue                                # an angle point: the grade changes with no curve
            g1, g2 = self.g[i - 1], self.g[i]
            if c[0] == "sym":
                cv = _sym_parabola(s_v, z_v, g1, g2, c[1])
            elif c[0] == "unsym":
                cv = _unsym_parabola(s_v, z_v, g1, g2, c[1], c[2])
            elif c[0] == "circ":
                cv = _circular(s_v, z_v, g1, g2, c[1])
            else:
                raise ValueError(c)
            # the curve must lie on its own two grade lines: it may end at, never pass, the neighbouring PVIs
            if cv[0] < self.p[i - 1][0] - 1e-9 or cv[1] > self.p[i + 1][0] + 1e-9:
                raise ValueError("the vertical curve passes a neighbouring PVI (PVI %d)" % i)
            self.curves.append(cv)
        for (a1, b1, _), (a2, b2, _) in zip(self.curves, self.curves[1:]):
            if b1 > a2 + 1e-9:
                raise ValueError("vertical curves overlap")

    def at(self, s):
        """(elevation, grade) at station s."""
        if s < self.p[0][0] - 1e-9 or s > self.p[-1][0] + 1e-9:
            raise ValueError("station %.6f outside the profile" % s)
        for a, b, f in self.curves:
            if a - 1e-12 <= s <= b + 1e-12:
                return f(s)
        for i in range(len(self.p) - 1):
            s1, z1, _ = self.p[i]
            s2, _, _ = self.p[i + 1]
            if s <= s2 + 1e-12 or i == len(self.p) - 2:
                return z1 + self.g[i] * (s - s1), self.g[i]


def _sym_parabola(s_v, z_v, g1, g2, L):
    s_a = s_v - 0.5 * L
    z_a = z_v - g1 * 0.5 * L
    r = (g2 - g1) / L

    def f(s):
        x = s - s_a
        return z_a + g1 * x + 0.5 * r * x * x, g1 + r * x
    return s_a, s_v + 0.5 * L, f


def _unsym_parabola(s_v, z_v, g1, g2, L1, L2):
    """Two parabolas joined at the PVI station with a common tangent (facts-geometry.md 2.2):
    grade there gm = (g1 L1 + g2 L2) / (L1 + L2); offset at the PVI M = L1 L2 (g2 - g1) / (2 (L1 + L2))."""
    s_a, s_e = s_v - L1, s_v + L2
    z_a, z_e = z_v - g1 * L1, z_v + g2 * L2
    gm = (g1 * L1 + g2 * L2) / (L1 + L2)
    r1, r2 = (gm - g1) / L1, (g2 - gm) / L2

    def f(s):
        if s <= s_v:
            x = s - s_a
            return z_a + g1 * x + 0.5 * r1 * x * x, g1 + r1 * x
        y = s_e - s
        return z_e - g2 * y + 0.5 * r2 * y * y, g2 - r2 * y
    return s_a, s_e, f


def circular_vc_geometry(s_v, z_v, g1, g2, R):
    """Exact circle of radius R tangent to both grade lines in the (s, z) plane.
    Returns dict with BVC, EVC, centre, horizontal length, crest/sag."""
    a1, a2 = math.atan(g1), math.atan(g2)
    delta = a2 - a1
    sag = delta > 0
    T = R * math.tan(0.5 * abs(delta))               # tangent length along the grade lines
    s_a, z_a = s_v - T * math.cos(a1), z_v - T * math.sin(a1)
    s_e, z_e = s_v + T * math.cos(a2), z_v + T * math.sin(a2)
    if sag:
        s_c, z_c = s_a - R * math.sin(a1), z_a + R * math.cos(a1)
    else:
        s_c, z_c = s_a + R * math.sin(a1), z_a - R * math.cos(a1)
    return {"sag": sag, "T": T, "s_a": s_a, "z_a": z_a, "s_e": s_e, "z_e": z_e, "s_c": s_c, "z_c": z_c,
            "Lh": s_e - s_a, "Lh_formula": R * abs(math.sin(a2) - math.sin(a1)), "arc": R * abs(delta)}


def _circular(s_v, z_v, g1, g2, R):
    G = circular_vc_geometry(s_v, z_v, g1, g2, R)
    s_c, z_c, sag = G["s_c"], G["z_c"], G["sag"]
    z_apex = z_c - R if sag else z_c + R               # lowest (sag) or highest (crest) point of the full circle

    def f(s):
        h = s - s_c
        root = math.sqrt(R * R - h * h)
        drop = h * h / (R + root)                       # R - sqrt(R^2 - h^2) without cancellation
        if sag:
            return z_apex + drop, h / root
        return z_apex - drop, -h / root
    return G["s_a"], G["s_e"], f


# ----------------------------------------------------------------------------------------------------------------
# 3. Crossfall: rows at stations, linear between rows; one slope (a plane) or two slopes about a crown
# ----------------------------------------------------------------------------------------------------------------

class Crossfall:
    """rows: (station, q_left, q_right, crown_v). Slopes are outward from the crown, + = rising away from the crown.
    A one-slope row is q_right = -q_left (a plane through the axis; crown_v is then irrelevant, give 0)."""

    def __init__(self, rows):
        self.rows = sorted((float(s), float(ql), float(qr), float(c)) for s, ql, qr, c in rows)

    def at(self, s):
        r = self.rows
        if len(r) == 1:
            return r[0][1:]
        if s < r[0][0] - 1e-9 or s > r[-1][0] + 1e-9:
            raise ValueError("station %.6f outside the crossfall table" % s)
        for a, b in zip(r, r[1:]):
            if s <= b[0] + 1e-12:
                t = (s - a[0]) / (b[0] - a[0])
                return tuple(a[i] + t * (b[i] - a[i]) for i in (1, 2, 3))
        return r[-1][1:]

    def rise(self, s, v):
        """Elevation of the deck reference surface at lateral v (+ left) minus the elevation at the axis (v = 0)."""
        ql, qr, c = self.at(s)
        z_c = ql * c if c <= 0 else -qr * c           # crown elevation relative to the axis
        if v >= c:
            return z_c + ql * (v - c)
        return z_c + qr * (c - v)


# ----------------------------------------------------------------------------------------------------------------
# 4. Placing a section, 5. level comparison
# ----------------------------------------------------------------------------------------------------------------

def section_frame(al, law, s, skew=0.0):
    """Reference point of a section placed at the alignment's station s on the secondary axis, and the direction psi
    (radians, counter-clockwise from +E) of its local +dX axis. +dX points LEFT when skew = 0; skew rotates the section
    line counter-clockwise (seen from above) from the alignment's normal."""
    e, n, phi, k, d, _ = bridge_axis_point(al, law, s)
    return e, n, phi + 0.5 * math.pi + skew, d


def place_point(al, law, prof, xf, s, dX, dY, skew=0.0, surfacing=0.0, mode="shear"):
    """World (E, N, Z) of a section point (dX + left along the section line, dY + up) of the section at station s.

    shear (recommended): plan position B + dX u; Z = Z_ref + dY + [surface(P) - surface(B)], i.e. every point keeps
        its vertical distance to the deck reference surface above it; webs stay vertical.
    rotate: the section is turned rigidly about the longitudinal axis through B by alpha = atan(slope of the surface
        along +dX at B); horizontal position B + (dX cos a - dY sin a) u, Z = Z_ref + dX sin a + dY cos a.
    Z_ref = profile(s) + rise(s, d) - surfacing   (the structure elevation on the secondary axis).
    """
    e_b, n_b, psi, d = section_frame(al, law, s, skew)
    z_road, _ = prof.at(s)
    z_ref = z_road + xf.rise(s, d) - surfacing
    ux, uy = math.cos(psi), math.sin(psi)
    if mode == "shear":
        e, n = e_b + dX * ux, n_b + dX * uy
        if skew == 0.0:
            s_p, v_p = s, d + dX
        else:
            s_p, v_p, _ = al.station_offset(e, n)
        z_road_p, _ = prof.at(s_p)
        surf_p = z_road_p + xf.rise(s_p, v_p)
        surf_b = z_road + xf.rise(s, d)
        return e, n, z_ref + dY + (surf_p - surf_b)
    if mode == "rotate":
        if skew != 0.0:
            raise NotImplementedError("rotation is defined here for orthogonal sections only")
        q = (xf.rise(s, d + 1e-3) - xf.rise(s, d - 1e-3)) / 2e-3   # slope along +dX (= + left) at the axis point
        a = math.atan(q)
        h = dX * math.cos(a) - dY * math.sin(a)
        return e_b + h * ux, n_b + h * uy, z_ref + dX * math.sin(a) + dY * math.cos(a)
    raise ValueError(mode)


def level_comparison(z_road, rise_to_bridge_axis, surfacing, depth, bearing_height, founding_level,
                     foundation_thickness, designer_height):
    """The quantities StationX reports at a support (ruling 14: information, never pass/fail)."""
    z_structure = z_road + rise_to_bridge_axis - surfacing
    z_pier_top = z_structure - depth - bearing_height
    z_foundation_top = founding_level + foundation_thickness
    h_current = z_pier_top - z_foundation_top
    return {
        "z_road": z_road,
        "z_structure": z_structure,
        "z_pier_top": z_pier_top,
        "z_foundation_top": z_foundation_top,
        "h_current": h_current,
        "h_designer": designer_height,
        "diff_current_minus_designer": h_current - designer_height,
        "diff_designer_minus_current": designer_height - h_current,   # the sample workbooks' sign
    }


# ----------------------------------------------------------------------------------------------------------------
# Helpers: standard clothoid quantities and normalized Fresnel integrals
# ----------------------------------------------------------------------------------------------------------------

def clothoid_standard(L, R):
    """Quantities of a clothoid from a straight (k = 0) to radius R over length L (unsigned).
    X, Y end coordinates in the tangent frame; tau = L / (2R); shift p (also written Q or Delta R); abscissa k of the
    shifted circle's PC (also written t); long and short tangents; chord; deflection of the chord."""
    x, y, tau = spiral_local(0.0, 1.0 / (R * L), L)
    p = y - R * (1.0 - math.cos(tau))
    k = x - R * math.sin(tau)
    return {"A": math.sqrt(R * L), "tau": tau, "X": x, "Y": y, "p": p, "k": k,
            "T_long": x - y / math.tan(tau), "T_short": y / math.sin(tau),
            "chord": math.hypot(x, y), "chord_deflection": math.atan2(y, x)}


def fresnel_cs(z):
    """Normalized Fresnel integrals C(z) = integral_0^z cos(pi w^2 / 2) dw and S(z) = integral_0^z sin(pi w^2 / 2) dw
    in double precision, for real z (facts-geometry.md 1.3).
    C + iS = integral_0^z exp(i pi w^2 / 2) dw = spiral_local(0, pi, z): the same chained local series (the Fresnel
    power series is its first piece)."""
    sgn = -1.0 if z < 0 else 1.0
    x, y, _ = spiral_local(0.0, math.pi, abs(z))
    return sgn * x, sgn * y


def fresnel_asymptotic(z, terms=12):
    """C(z), S(z) from the auxiliary functions f and g and their asymptotic series (facts-geometry.md 1.3):
    C = 1/2 + f sin(x) - g cos(x), S = 1/2 - f cos(x) - g sin(x), x = pi z^2 / 2; for large z only (used as a check
    of fresnel_cs)."""
    x = 0.5 * math.pi * z * z
    f = 0.0
    g = 0.0
    for m in range(terms):
        # (1/2)_{2m} for f, (1/2)_{2m+1} for g
        pf = 1.0
        for j in range(2 * m):
            pf *= 0.5 + j
        pg = pf * (0.5 + 2 * m)
        f += (-1) ** m * pf / x ** (2 * m)
        g += (-1) ** m * pg / x ** (2 * m + 1)
    f /= math.pi * z
    g /= math.pi * z
    c = 0.5 + f * math.sin(x) - g * math.cos(x)
    s = 0.5 - f * math.cos(x) - g * math.sin(x)
    return c, s
