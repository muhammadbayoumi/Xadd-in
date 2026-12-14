"""Published clothoid and circular vertical curve examples against the StationX reference implementation.

Run from the repository root:  python -I tools/stationx/published.py [--json OUT]

The examples are those of facts-geometry.md section 7, their numbers typed from the published pages:
  7.1  a clothoid out of a straight into an arc, written as a coordinate geometry example whose coordinates are
       printed northing first, then easting;
  7.2  a published test dataset of two alignments without cant: each segment's type, start point, start direction
       (radians, counter-clockwise from the x axis), start and end radius (positive when the curve turns right,
       negative when it turns left, 0 for a straight) and length, and the profile's segments;
  7.3  a printed spiral table in US survey feet, made with approximate formulas.
"""
import argparse
import json
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import hiprec as H  # noqa: E402
import sxgeom as G  # noqa: E402

# 7.1: a clothoid out of a straight into an arc, printed points (northing, easting)
CLOTHOID_EXAMPLE = {
    "BP": (-134492.609300, -31243.259760),
    "KA": (-134462.476634, -31153.264299),
    "PI": (-134454.532630, -31129.538410),
    "KE": (-134449.108977, -31118.255675),
    "CEN": (-134313.917658, -31183.242652),
    "KE2": (-134408.933782, -31067.173982),
}
# 7.2, alignment 1: (id, type, X, Y, dir, R_start, R_end, length); radius + = right, 0 = infinite
DATASET_ALIGNMENT_1 = [
    (1, "LINE", 452413.9199, 4539456.4010, 0.349924146, 0, 0, 234.719412),
    (2, "CLOTHOID", 452634.4150, 4539536.8690, 0.349924146, 0, -1000, 40.000000),
    (3, "CIRCULARARC", 452671.8980, 4539550.8320, 0.369924153, -1000, -1000, 193.464471),
    (4, "CLOTHOID", 452844.4075, 4539637.7370, 0.563388612, -1000, 0, 40.000000),
    (5, "LINE", 452877.9371, 4539659.5480, 0.583388619, 0, 0, 38.981516),
    (6, "CLOTHOID", 452910.4711, 4539681.0210, 0.583388619, 0, 1000, 40.000000),
    (7, "CIRCULARARC", 452944.0007, 4539702.8310, 0.563388612, 1000, 1000, 109.431750),
    (8, "CLOTHOID", 453039.5298, 4539756.1000, 0.453956871, 1000, 0, 40.000000),
    (9, "LINE", 453075.7086, 4539773.1600, 0.433956864, 0, 0, 139.771059),
]
# 7.2, alignment 2 as printed on the dataset's page (its files' values, to the page's precision)
DATASET_ALIGNMENT_2 = [
    (1, "CIRCULARARC", 452460.8898, 4539473.543, 0.198563718, 249.538, 249.538, 22.902068),
    (2, "LINE", 452482.7338, 4539480.396, 0.096588301, 0, 0, 7.9355),
    (3, "LINE", 452490.4064, 4539482.422, 0.096588301, 0, 0, 68.296941),
    (4, "CLOTHOID", 452556.4403, 4539499.858, 0.096588301, 0, -1000, 40),
    (5, "CIRCULARARC", 452595.0453, 4539510.327, 0.118810514, -1000, -1000, 285.242348),
    (6, "CLOTHOID", 452854.5258, 4539626.442, 0.435746458, -1000, 0, 40),
    (7, "LINE", 452888.0554, 4539648.253, 0.457968688, 0, 0, 36.908858),
    (8, "CLOTHOID", 452918.8596, 4539668.585, 0.457968688, 0, 985, 39.698871),
    (9, "CIRCULARARC", 452952.1378, 4539690.23, 0.435577894, 985, 985, 107.491403),
    (10, "CLOTHOID", 453045.9733, 4539742.554, 0.314324199, 985, 0, 39.698871),
    (11, "LINE", 453081.8789, 4539759.487, 0.291933405, 0, 0, 139.921625),
]
# 7.2, the profiles: (id, type, start distance along, horizontal length, start height, g_start, g_end,
# R (+ = crest))
DATASET_PROFILE_1 = [
    (2, "CIRCULARARC", 325.0006, 49.9975, 5.0, 0.0, -0.01, 5000.0),
    (3, "CONSTANTGRADIENT", 374.9981, 250.0038, 4.75, -0.01, -0.01, None),
    (4, "CIRCULARARC", 625.0019, 49.9975, 2.25, -0.01, 0.0, -5000.0),
    (5, "CONSTANTGRADIENT", 674.9994, 201.3688, 2.0, 0.0, 0.0, None),
]
DATASET_PROFILE_2 = [
    (2, "CIRCULARARC", 277.0671, 49.8646, 5.0, 0.0, -0.009973, 5000.0),
    (3, "CONSTANTGRADIENT", 326.9317, 250.9366, 4.7513, -0.009973, -0.009973, None),
    (4, "CIRCULARARC", 577.8683, 49.8646, 2.2487, -0.009973, 0.0, -5000.0),
    (5, "CONSTANTGRADIENT", 627.7329, 200.3636, 2.0, 0.0, 0.0, None),
]
# 7.3: a printed spiral table in US survey feet: its D, Ls and Delta, the R = 5730/D the manual prints, the PI
# station, and the table's own values
SPIRAL_TABLE = {
    "D_deg": 6.0,
    "Ls_ft": 360.0,
    "Delta_deg": 100.0,
    "R_as_printed_ft": 955.0,
    "PI_station": 12010.54,
    "printed": {"DE_deg": 10.8, "DF_deg": 3.6, "t": 179.787, "x": 358.718, "y": 22.570, "Q": 5.645, "R+Q": 960.645,
                "chord CS": 359.432},
}


def kappa_from_dataset(r):
    """The dataset's radius (+ right, 0 = infinite) -> math-frame curvature (+ left)."""
    return 0.0 if r == 0 else -1.0 / r


def segment_end(row):
    _, typ, x, y, d, r1, r2, L = row
    k1, k2 = kappa_from_dataset(r1), kappa_from_dataset(r2)
    kind = {"LINE": "line", "CIRCULARARC": "arc", "CLOTHOID": "clothoid"}[typ]
    al = G.Alignment(x, y, d, 0.0, [G.Element(kind, L, k1, k2)])
    e, n, phi, _ = al.point(L)
    return e, n, phi


def check_dataset_alignment(name, rows, out):
    print("7.2 %s: end of each segment computed from its own published start, against the next start" % name)
    print("   %-3s %-12s %10s %10s %13s" % ("id", "type", "dX mm", "dY mm", "ddir rad"))
    worst = [0.0, 0.0, 0.0]
    for a, b in zip(rows, rows[1:]):
        e, n, phi = segment_end(a)
        dx, dy, dd = (e - b[2]) * 1000, (n - b[3]) * 1000, phi - b[4]
        worst = [max(worst[0], abs(dx)), max(worst[1], abs(dy)), max(worst[2], abs(dd))]
        print("   %-3d %-12s %10.3f %10.3f %13.2e" % (a[0], a[1], dx, dy, dd))
        out.append({"source": "7.2 " + name, "segment": a[0], "type": a[1], "dX_mm": round(dx, 4),
                    "dY_mm": round(dy, 4), "ddir_rad": dd})
    print("   worst |dX| %.3f mm, |dY| %.3f mm, |ddir| %.1e rad" % tuple(worst))
    return worst


def check_dataset_profile(name, rows, out):
    print("7.2 %s profile: exact circle versus the published horizontal length and end height" % name)
    for a, b in zip(rows, rows[1:]):
        if a[1] != "CIRCULARARC":
            continue
        _, _, s0, lh_pub, z0, g1, g2, r = a
        R = abs(r)
        a1, a2 = math.atan(g1), math.atan(g2)
        lh_circle = R * abs(math.sin(a2) - math.sin(a1))
        lh_parab = R * abs(g2 - g1)
        # exact circle through the start point with start grade g1
        if r > 0:      # crest: centre below
            s_c, z_c = s0 + R * math.sin(a1), z0 - R * math.cos(a1)
            z_end = z_c + math.sqrt(R * R - (s0 + lh_circle - s_c) ** 2)
        else:
            s_c, z_c = s0 - R * math.sin(a1), z0 + R * math.cos(a1)
            z_end = z_c - math.sqrt(R * R - (s0 + lh_circle - s_c) ** 2)
        z_parab = z0 + g1 * lh_parab + 0.5 * (g2 - g1) * lh_parab
        print("   seg %d: Lh published %.4f, circle %.7f, parabola L=R|dg| %.4f; end z published %.4f, circle %.7f,"
              " parabola %.7f; next start %.4f at %.4f (circle end station %.4f)"
              % (a[0], lh_pub, lh_circle, lh_parab, b[4], z_end, z_parab, b[4], b[2], s0 + lh_circle))
        out.append({"source": "7.2 %s profile" % name, "segment": a[0], "Lh_published": lh_pub,
                    "Lh_circle": lh_circle, "Lh_parabola": lh_parab, "z_end_published": b[4],
                    "z_end_circle": z_end, "z_end_parabola": z_parab})


def check_clothoid_example(out):
    print("\n7.1: Line BP->KA1-1, Spiral (L=37.5, INF->150, ccw, clothoid), Curve R=150 ccw")
    pts = CLOTHOID_EXAMPLE
    e = lambda k: pts[k][1]  # noqa: E731
    n = lambda k: pts[k][0]  # noqa: E731
    line_len = math.hypot(e("KA") - e("BP"), n("KA") - n("BP"))
    phi0 = math.atan2(n("KA") - n("BP"), e("KA") - e("BP"))
    print("   line length from coordinates %.4f (printed 94.906); heading %.10f rad" % (line_len, phi0))
    al = G.Alignment(e("KA"), n("KA"), phi0, 0.0, [G.clothoid(37.5, math.inf, 150.0)])
    ee, nn, phi1, _ = al.point(37.5)
    st = G.clothoid_standard(37.5, 150.0)
    pi_e = e("KA") + st["T_long"] * math.cos(phi0)
    pi_n = n("KA") + st["T_long"] * math.sin(phi0)
    cen_e = ee - 150.0 * math.sin(phi1)
    cen_n = nn + 150.0 * math.cos(phi1)
    r_ke2 = math.hypot(e("KE2") - cen_e, n("KE2") - cen_n)
    res = {
        "KE1-1 dE mm": (ee - e("KE")) * 1000, "KE1-1 dN mm": (nn - n("KE")) * 1000,
        "PI dE mm": (pi_e - e("PI")) * 1000, "PI dN mm": (pi_n - n("PI")) * 1000,
        "Center dE mm": (cen_e - e("CEN")) * 1000, "Center dN mm": (cen_n - n("CEN")) * 1000,
        "KE1-2 radius - 150 mm": (r_ke2 - 150.0) * 1000,
    }
    for k, v in res.items():
        print("   %-24s %9.3f" % (k, v))
    # tangent check: heading from KA to PI (printed points) and from PI to KE (printed points)
    h_in = math.atan2(n("PI") - n("KA"), e("PI") - e("KA"))
    h_out = math.atan2(n("KE") - n("PI"), e("KE") - e("PI"))
    print("   printed PI: heading KA->PI - line heading = %.2e rad; heading PI->KE - spiral end heading = %.2e rad"
          % (h_in - phi0, h_out - phi1))
    print("   clothoid: A=%.6f tau=%.10f X=%.6f Y=%.6f T_long=%.6f T_short=%.6f"
          % (st["A"], st["tau"], st["X"], st["Y"], st["T_long"], st["T_short"]))
    out.append({"source": "7.1", **{k: round(v, 4) for k, v in res.items()}})
    return res


def check_spiral_table(out):
    print("\n7.3: D = 6 deg 00', Ls = 3.6 stations (360 ft), Delta = 100 deg")
    pub = SPIRAL_TABLE["printed"]
    Ls = SPIRAL_TABLE["Ls_ft"]
    R_printed = SPIRAL_TABLE["R_as_printed_ft"]
    R_arc = 18000 / (math.pi * SPIRAL_TABLE["D_deg"])
    for label, R in (("R = 5730/D = 955.0 ft (as printed)", R_printed),
                     ("R = 18000/(pi D) = 954.9297 ft (arc definition)", R_arc)):
        st = G.clothoid_standard(Ls, R)
        comp = {"DE_deg": math.degrees(st["tau"]), "DF_deg": math.degrees(st["chord_deflection"]), "t": st["k"],
                "x": st["X"], "y": st["Y"], "Q": st["p"], "R+Q": R + st["p"], "chord CS": st["chord"]}
        print("   %s" % label)
        row = {}
        for k in pub:
            print("      %-9s published %10.4f  computed %12.6f  diff %+.4f" % (k, pub[k], comp[k], comp[k] - pub[k]))
            row[k] = {"published": pub[k], "computed": comp[k]}
        out.append({"source": "7.3", "R": R, "values": row})
    # stationing from the printed T
    st = G.clothoid_standard(Ls, R_printed)
    T = st["k"] + (R_printed + st["p"]) * math.tan(math.radians(SPIRAL_TABLE["Delta_deg"] / 2))
    print("   T = t + (R+Q) tan(Delta/2) = %.4f ft (printed 1324.65); TS = %.2f (printed 10685.89)"
          % (T, SPIRAL_TABLE["PI_station"] - T))


def main(argv=None):
    parser = argparse.ArgumentParser(description="The published examples of facts-geometry.md section 7.")
    parser.add_argument("--json", metavar="OUT", help="also write every result to this JSON file")
    args = parser.parse_args(argv)
    out = []
    check_dataset_alignment("alignment 1", DATASET_ALIGNMENT_1, out)
    check_dataset_alignment("alignment 2", DATASET_ALIGNMENT_2, out)
    check_dataset_profile("alignment 1", DATASET_PROFILE_1, out)
    check_dataset_profile("alignment 2", DATASET_PROFILE_2, out)
    check_clothoid_example(out)
    check_spiral_table(out)
    if args.json:
        with open(args.json, "w", encoding="utf-8", newline="\n") as f:
            json.dump(out, f, indent=1)
    return 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())
