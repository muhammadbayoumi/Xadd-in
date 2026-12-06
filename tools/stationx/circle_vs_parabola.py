"""How far the parabola approximation departs from an exact circular vertical curve (facts-geometry.md 2.3).

For a PVI with grades g1, g2 and a circle of radius R tangent to both grade lines, the usual approximation is a
symmetric parabola on the same PVI with length L = R |g2 - g1| (the same K = L / |A|, i.e. the same curvature at
its vertex). The script reports, over the union of both curves' station ranges, the largest elevation difference
and where it occurs, the difference in horizontal length, and the leading-order estimate R g^4 / 8 for the
symmetric case (circle offset at the PVI R(sqrt(1+g^2) - 1) versus the parabola's R g^2 / 2).

Run from the repository root:  python -I tools/stationx/circle_vs_parabola.py
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import hiprec as H  # noqa: E402

CASES = [
    # (label, R, g1, g2)
    ("published crest", 5000, 0.0, -0.01),
    ("second sample's grades", 2800, 0.05, -0.03),
    ("crest +4/-4 %", 10000, 0.04, -0.04),
    ("crest +5/-3 %", 10000, 0.05, -0.03),
    ("sag -6/+6 %", 3000, -0.06, 0.06),
    ("sag -2/+1 %", 20000, -0.02, 0.01),
]


def run(R, g1, g2, n=2000):
    s_v, z_v = H.dec(0), H.dec(100)
    circ = [(s_v - 1000, z_v - 1000 * H.dec(g1), None), (s_v, z_v, ("circ", R)), (s_v + 1000, z_v + 1000 * H.dec(g2), None)]
    L = H.dec(R) * abs(H.dec(g2) - H.dec(g1))
    para = [(s_v - 1000, z_v - 1000 * H.dec(g1), None), (s_v, z_v, ("sym", L)), (s_v + 1000, z_v + 1000 * H.dec(g2), None)]
    G = H.circ_geometry(0, 100, g1, g2, R)
    a = min(G["s_a"], -L / 2)
    b = max(G["s_e"], L / 2)
    worst, at = H.dec(0), H.dec(0)
    for i in range(n + 1):
        s = a + (b - a) * i / n
        zc, _ = H.profile_at(circ, s)
        zp, _ = H.profile_at(para, s)
        d = zc - zp
        if abs(d) > abs(worst):
            worst, at = d, s
    return float(worst), float(at), float(G["Lh"]), float(L), float(G["s_a"]), float(G["s_e"])


def estimate(R, g1, g2):
    """The leading-order departure R g^4 / 8 of the symmetric case, with g the larger grade."""
    g = max(abs(g1), abs(g2))
    return R * g ** 4 / 8


def main():
    print("%-28s %7s %6s %6s | %12s %10s | %11s %10s | %10s"
          % ("case", "R m", "g1", "g2", "max dz mm", "at s m", "Lh circle", "L parab", "R g^4/8 mm"))
    for label, R, g1, g2 in CASES:
        worst, at, lh, L, sa, se = run(R, g1, g2)
        print("%-28s %7d %6.3f %6.3f | %12.4f %10.2f | %11.4f %10.4f | %10.4f"
              % (label, R, g1, g2, worst * 1000, at, lh, L, estimate(R, g1, g2) * 1000))
    print("(dz = circle minus parabola; s measured from the PVI; the circle is the exact curve)")


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
