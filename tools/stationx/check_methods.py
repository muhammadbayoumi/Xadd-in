"""Accuracy of the double-precision methods in sxgeom.py against the 60-digit reference in hiprec.py.

Run from the repository root:  python -I tools/stationx/check_methods.py
Prints the worst absolute error of each method over a set of cases chosen to stress it; facts-geometry.md 1.3 and 1.4
records the results.
"""
import collections
import decimal
import math
import os
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import hiprec as H  # noqa: E402
import sxgeom as G  # noqa: E402

FRESNEL_Z = (0.1, 0.5, 1.0, 1.2533141373155, 1.4142135623731, 2.0, 3.0, 4.0, 5.0, 6.0)
ASYMPTOTIC_FROM = 4.0      # the asymptotic series is measured from this z on

CLOTHOIDS = [
    # (label, k1, k2, L)
    ("straight->R300, L=100 (tau=0.167)", 0.0, 1 / 300, 100.0),
    ("straight->R150, L=37.5 (facts-geometry 7.1)", 0.0, 1 / 150, 37.5),
    ("straight->R1000, L=40 (facts-geometry 7.2)", 0.0, 1 / 1000, 40.0),
    ("R1000->straight, L=40", 1 / 1000, 0.0, 40.0),
    ("straight->R50, L=157.08 (tau=pi/2)", 0.0, 1 / 50, 157.07963267949),
    ("straight->R50, L=314.16 (tau=pi)", 0.0, 1 / 50, 314.15926535898),
    ("R300->R250 left, L=60 (egg-shaped)", 1 / 300, 1 / 250, 60.0),
    ("R250->R300 left, L=60", 1 / 250, 1 / 300, 60.0),
    ("R-400 (right)->R600 (left), L=120 (reverse)", -1 / 400, 1 / 600, 120.0),
    ("R5000->R4999, L=50 (nearly an arc)", 1 / 5000, 1 / 4999, 50.0),
    ("R100->R90, L=200 (long, large phase)", 1 / 100, 1 / 90, 200.0),
]

# Section 3: a clothoid from a straight into R 300 over 100 m, started at survey-size coordinates (E, N, heading)
ORIGIN_CASE = (663394.518, 2705983.679, 3.30)

Fresnel = collections.namedtuple("Fresnel", "z C S series asymptotic")
Clothoid = collections.namedtuple("Clothoid", "label X Y series quadrature reference")
Measures = collections.namedtuple("Measures", "fresnel clothoids origin")


def err(a, b):
    da = decimal.Decimal(a) if isinstance(a, float) else H.dec(a)
    db = decimal.Decimal(b) if isinstance(b, float) else H.dec(b)
    return abs(float(da - db))


def f32(v):
    """v rounded to single precision."""
    return struct.unpack("f", struct.pack("f", v))[0]


def measure():
    """Every error, against the 60-digit reference: Measures(fresnel, clothoids, origin)."""
    fresnel = []
    for z in FRESNEL_Z:
        rc, rs = H.fresnel(z)
        c, s = G.fresnel_cs(z)
        asymptotic = None
        if z >= ASYMPTOTIC_FROM:
            ca, sa = G.fresnel_asymptotic(z)
            asymptotic = max(err(ca, rc), err(sa, rs))
        fresnel.append(Fresnel(z, rc, rs, max(err(c, rc), err(s, rs)), asymptotic))

    # each clothoid by the reference's single-piece series, by its independent parent-clothoid formula, and by the
    # two double methods (the chained series and the Gauss-Legendre quadrature)
    clothoids = []
    for label, k1, k2, L in CLOTHOIDS:
        c = (k2 - k1) / L
        rx, ry, _ = H.spiral_local(k1, c, L)
        px, py, _ = H.spiral_local_parent(k1, c, L)
        x, y, _ = G.spiral_local(k1, c, L)
        xg, yg, _ = G.spiral_local_gl(k1, c, L)
        clothoids.append(Clothoid(label, rx, ry, max(err(x, rx), err(y, ry)), max(err(xg, rx), err(yg, ry)),
                                  max(err(px, rx), err(py, ry))))

    # the same clothoid's end at survey-size coordinates, in double with a local origin and in single precision
    e0, n0, phi0 = ORIGIN_CASE
    rx, ry, _ = H.spiral_local(0.0, 1 / 30000, 100.0)
    ref_e = H.dec(e0) + rx * H.cos(H.dec(phi0)) - ry * H.sin(H.dec(phi0))
    ref_n = H.dec(n0) + rx * H.sin(H.dec(phi0)) + ry * H.cos(H.dec(phi0))
    al = G.Alignment(e0, n0, phi0, 0.0, [G.clothoid(100.0, math.inf, 300.0)])
    e, n, _, _ = al.point(100.0)
    origin = {
        "double": (err(e, ref_e), err(n, ref_n)),
        "single": (abs(f32(e) - float(ref_e)), abs(f32(n) - float(ref_n))),
        "single_local": (abs(f32(e - e0) - float(ref_e - H.dec(e0))), abs(f32(n - n0) - float(ref_n - H.dec(n0)))),
    }
    return Measures(fresnel, clothoids, origin)


def report(m):
    """The measures as printed text."""
    lines = ["1. Fresnel integrals C(z), S(z): |double - reference|"]
    for r in m.fresnel:
        line = "   z=%-16s C=%.16f S=%.16f  err=%.1e" % (r.z, float(r.C), float(r.S), r.series)
        if r.asymptotic is not None:
            line += "  asymptotic err=%.1e" % r.asymptotic
        lines.append(line)
    lines.append("   worst chained-series error: %.1e" % max(r.series for r in m.fresnel))
    lines += ["", "2. Clothoid segments (local frame), errors in metres"]
    for r in m.clothoids:
        lines.append("   %-46s X=%.12f Y=%.12f  series %.1e  GL %.1e  (ref vs parent %.1e)"
                     % (r.label, float(r.X), float(r.Y), r.series, r.quadrature, r.reference))
    lines.append("   worst: chained series %.1e m, Gauss-Legendre %.1e m, reference cross-check %.1e m"
                 % (max(r.series for r in m.clothoids), max(r.quadrature for r in m.clothoids),
                    max(r.reference for r in m.clothoids)))
    lines += ["", "3. Local origin versus raw global coordinates (straight->R300, L=100, start at E=%.3f N=%.3f)"
              % ORIGIN_CASE[:2]]
    lines.append("   double with local origin: dE=%.1e dN=%.1e m" % m.origin["double"])
    lines.append("   the same point in single precision without a local origin: dE=%.3f dN=%.3f m" % m.origin["single"])
    lines.append("   ... and with the local origin subtracted first: dE=%.1e dN=%.1e m" % m.origin["single_local"])
    return "\n".join(lines)


def main():
    print(report(measure()))


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
