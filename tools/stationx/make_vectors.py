"""Write the StationX geometry test vectors into tests/StationX.Core.Tests/vectors/. The two samples come from the
owner's workbooks, which never enter the repository: they are written only with --samples DIR, the workbooks' folder.

Expected values come from hiprec.py (60 significant digits, its own algorithms). Each case is also computed with
sxgeom.py (double, the method the C# core ports); the script prints the largest difference per file and kind, which
must stay far below the tolerances. Inputs are written as given; expected values are written as the nearest double.

Run from the repository root:  python -I tools/stationx/make_vectors.py [--out DIR] [--samples DIR]
Then check_vectors.py and mutation_check.py confirm the files.
"""
import argparse
import decimal
import json
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import check_vectors as CV  # noqa: E402
import hiprec as H  # noqa: E402
import published as P  # noqa: E402
import samples as SB  # noqa: E402
import sxgeom as G  # noqa: E402

# Every committed vector file carries these two strings. They stay as they are so that a regenerated file matches
# the committed one byte for byte: changing either changes every file.
GENERATED = "2026-12-03"
GENERATOR = "geometry/make_vectors.py (expected values: geometry/hiprec.py, 60 digits)"

# The ids of the published cases, as the committed vectors have them. The C# harness chooses how to check a
# published case by its id (tests/StationX.Core.Tests/Harness/VectorRunner.cs), so an id changes only together with
# the harness and the committed files.
IDS = {
    "clothoid example": "PUB-JLANDXML-P63",          # facts-geometry.md 7.1
    "dataset segment": "PUB-AL22-A1-SEG%d",          # 7.2: alignment 1, one case per segment
    "dataset vertical segment": "V-AL22-A1-SEG%d",   # 2.3 and 7.2: alignment 1's circular vertical curves
    "spiral table": "PUB-WSDOT-M22-97",              # 7.3
}

CONVENTIONS = {
    "frame": "right-handed plan frame; E east, N north, metres; implementations compute relative to a local origin",
    "heading": "radians, counter-clockwise from +E; azimuth from north (clockwise) = pi/2 - heading",
    "curvature": "1/m, positive when the axis turns left (counter-clockwise); 0 = straight",
    "offset": "metres, positive to the LEFT of the axis looking toward increasing stations",
    "station": "metres along the road axis (horizontal)",
    "grade": "dz/ds, decimal (0.05 = 5 %)",
    "crossfall": "rows (station, qL, qR, crown offset); each slope decimal, measured outward from the crown, "
                 "positive = rising away from the crown; a one-slope row has qR = -qL",
    "section": "dX metres along the section line, positive LEFT when skew = 0; dY metres, positive up; skew radians, "
               "counter-clockwise seen from above; psi = direction of +dX (radians, counter-clockwise from +E)",
    "theta_deg": "sample bridges only: the workbook's theta, degrees counter-clockwise from +E toward the workbook's "
                 "+dX side",
}
TOLERANCES = {
    "length": {"abs": 1e-6, "for": "coordinates, stations, offsets, lengths, elevations, heights (m)"},
    "angle": {"abs": 1e-9, "for": "headings, directions, spiral angles (rad); 1e-9 rad = 1e-6 m at 1 km"},
    "angle_deg": {"abs": 5.7e-8, "for": "angles given in degrees (= 1e-9 rad)"},
    "grade": {"rel": 1e-9, "floor": 1e-3, "rule": "|actual - expected| <= rel * max(|expected|, floor)",
              "for": "grades, slopes"},
    "curvature": {"rel": 1e-9, "floor": 1e-6, "rule": "|actual - expected| <= rel * max(|expected|, floor)",
                  "for": "curvature (1/m)"},
    "coefficient": {"rel": 1e-9, "floor": 1e-3, "rule": "|actual - expected| <= rel * max(|expected|, floor)",
                    "for": "Fresnel values and other dimensionless coefficients"},
}
# the largest |double - reference| per (file, kind), filled while the files are written
DIFFS = {}


def fl(x):
    return float(x)


def note_diff(name, kind, a, b):
    """Track |double - reference| per file and kind."""
    x = decimal.Decimal(a) if isinstance(a, float) else H.dec(a)
    y = decimal.Decimal(b) if isinstance(b, float) else H.dec(b)
    d = abs(float(x - y))
    key = (name, kind)
    DIFFS[key] = max(DIFFS.get(key, 0.0), d)


def write(folder, name, title, cases, extra=None):
    """Write one vector file into folder as the committed files are: UTF-8, indent 1, LF, no final newline."""
    ids = [c["id"] for c in cases]
    dup = sorted({i for i in ids if ids.count(i) > 1})
    if dup:
        raise ValueError("%s: case ids are not unique: %s" % (name, dup))
    doc = {"schema": "stationx-geometry-vectors/1", "file": name, "title": title, "generated": GENERATED,
           "generator": GENERATOR, "conventions": CONVENTIONS, "tolerances": TOLERANCES,
           "kinds": "each expected field is checked with the tolerance of its kind; see check_vectors.py",
           "cases": cases}
    if extra:
        doc.update(extra)
    with open(os.path.join(folder, name), "w", encoding="utf-8", newline="\n") as fh:
        json.dump(doc, fh, indent=1, ensure_ascii=False)
    print("wrote %-28s %3d cases" % (name, len(cases)))


# ----------------------------------------------------------------------------------------------------------------
# 1. Fresnel integrals
# ----------------------------------------------------------------------------------------------------------------

def v_fresnel(folder):
    cases = []
    for z in (0.1, 0.5, 1.0, 1.2533141373155002, 1.4142135623730951, 2.0, 3.0, 4.0, 6.0):
        c, s = H.fresnel(z)
        dc, ds = G.fresnel_cs(z)
        note_diff("fresnel.json", "coefficient", dc, c)
        note_diff("fresnel.json", "coefficient", ds, s)
        cases.append({"id": "FRESNEL-z%s" % z, "source": "analytic",
                      "ref": "facts-geometry.md 1.3: the definitions of C and S, and their power series summed at 60 digits",
                      "inputs": {"z": z}, "expected": {"C": fl(c), "S": fl(s)}})
    write(folder, "fresnel.json", "Normalized Fresnel integrals C(z), S(z)", cases)


# ----------------------------------------------------------------------------------------------------------------
# 2. Single horizontal elements
# ----------------------------------------------------------------------------------------------------------------

ELEMENTS = [
    # id, kind, length, radius_start_left, radius_end_left (inf = straight), note
    ("LINE-100", "line", 100.0, math.inf, math.inf, "straight"),
    ("ARC-L300", "arc", 150.0, 300.0, 300.0, "arc turning left"),
    ("ARC-R450", "arc", 120.0, -450.0, -450.0, "arc turning right"),
    ("CLO-0-L300", "clothoid", 100.0, math.inf, 300.0, "clothoid from a straight into a left arc R 300"),
    ("CLO-L300-0", "clothoid", 100.0, 300.0, math.inf, "clothoid from a left arc R 300 into a straight"),
    ("CLO-0-R250", "clothoid", 80.0, math.inf, -250.0, "clothoid from a straight into a right arc R 250"),
    ("CLO-L300-L250", "clothoid", 60.0, 300.0, 250.0, "egg-shaped: left R 300 to left R 250"),
    ("CLO-L250-L300", "clothoid", 60.0, 250.0, 300.0, "egg-shaped: left R 250 to left R 300"),
    ("CLO-R400-L600", "clothoid", 120.0, -400.0, 600.0, "reverse: right R 400 to left R 600 through an inflection"),
    ("CLO-L5000-L4999", "clothoid", 50.0, 5000.0, 4999.0, "nearly circular transition"),
    ("CLO-0-L50-90DEG", "clothoid", 157.07963267948966, math.inf, 50.0, "spiral angle pi/2"),
]
START = (500000.0, 2700000.0, 0.6)   # E, N, heading of every single-element case


def kap(r):
    return 0.0 if math.isinf(r) else 1.0 / r


def v_elements(folder):
    cases = []
    e0, n0, ph0 = START
    for cid, kind, L, r1, r2, note in ELEMENTS:
        k1, k2 = kap(r1), kap(r2)
        hal = H.Alignment(e0, n0, ph0, 0.0, [(kind, L, k1, k2)])
        gal = G.Alignment(e0, n0, ph0, 0.0, [G.Element(kind, L, k1, k2)])
        pts = []
        for t in (0.0, L / 3.0, L / 2.0, L):
            e, n, phi, k = hal.point(t)
            ge, gn, gphi, gk = gal.point(t)
            for kk, a, b in (("length", ge, e), ("length", gn, n), ("angle", gphi, phi), ("curvature", gk, k)):
                note_diff("horizontal_elements.json", kk, a, b)
            pts.append({"t": t, "E": fl(e), "N": fl(n), "heading": fl(phi), "curvature": fl(k)})
        case = {"id": "H-" + cid, "source": "analytic",
                "ref": "facts-geometry.md 1.2; expected by the 60-digit local series (hiprec.spiral_local), "
                       "cross-checked by the parent-clothoid Fresnel formula",
                "note": note,
                "inputs": {"start_E": e0, "start_N": n0, "start_heading": ph0, "kind": kind, "length": L,
                           "curvature_start": k1, "curvature_end": k2},
                "expected": {"points": pts}}
        if kind == "clothoid" and (k1 == 0.0) != (k2 == 0.0):
            R = abs(1.0 / (k2 if k1 == 0.0 else k1))
            x, y, tau = H.spiral_local(0, 1 / (H.dec(R) * H.dec(L)), L)
            p = y - H.dec(R) * (1 - H.cos(tau))
            kk = x - H.dec(R) * H.sin(tau)
            tl = x - y * H.cos(tau) / H.sin(tau)
            ts = y / H.sin(tau)
            std = {"A": fl(H.sqrt(H.dec(R) * H.dec(L))), "tau": fl(tau), "X": fl(x), "Y": fl(y), "p": fl(p),
                   "k": fl(kk), "T_long": fl(tl), "T_short": fl(ts)}
            g = G.clothoid_standard(L, R)
            for key in ("A", "X", "Y", "p", "k", "T_long", "T_short"):
                note_diff("horizontal_elements.json", "length", g[key], std[key])
            case["expected"]["standard_quantities"] = std
            case["expected"]["standard_quantities_note"] = ("tangent frame of the straight end; R = %g; "
                                                            "tau = L/(2R); p = Y - R(1 - cos tau); k = X - R sin tau"
                                                            % R)
        cases.append(case)
    write(folder, "horizontal_elements.json", "Single horizontal elements: station to (E, N, heading, curvature)", cases)


# ----------------------------------------------------------------------------------------------------------------
# 3. A multi-element alignment: forward points, offsets and the inverse
# ----------------------------------------------------------------------------------------------------------------

ALIGN = {
    "start_E": 663000.0, "start_N": 2705000.0, "start_heading": 3.0, "start_station": 1000.0,
    "elements": [
        ["line", 120.0, 0.0, 0.0],
        ["clothoid", 80.0, 0.0, 1 / 300],
        ["arc", 150.0, 1 / 300, 1 / 300],
        ["clothoid", 80.0, 1 / 300, 0.0],
        ["line", 60.0, 0.0, 0.0],
        ["clothoid", 90.0, 0.0, -1 / 450],
        ["arc", 120.0, -1 / 450, -1 / 450],
        ["clothoid", 40.0, -1 / 450, -1 / 300],
        ["arc", 60.0, -1 / 300, -1 / 300],
        ["clothoid", 70.0, -1 / 300, 0.0],
        ["line", 100.0, 0.0, 0.0],
    ],
}


def alignments(spec):
    hal = H.Alignment(spec["start_E"], spec["start_N"], spec["start_heading"], spec["start_station"],
                      [tuple(e) for e in spec["elements"]])
    gal = G.Alignment(spec["start_E"], spec["start_N"], spec["start_heading"], spec["start_station"],
                      [G.Element(k, L, a, b) for k, L, a, b in spec["elements"]])
    return hal, gal


def v_alignment(folder):
    hal, gal = alignments(ALIGN)
    name = "alignment.json"
    starts = []
    for (s, x, y, phi), (kind, L, a, b) in zip(hal.starts, hal.el):
        starts.append({"station": fl(s), "E": fl(hal.e0 + x), "N": fl(hal.n0 + y), "heading": fl(phi)})
    e, n, phi, k = hal.point(hal.s_end)
    starts.append({"station": fl(hal.s_end), "E": fl(e), "N": fl(n), "heading": fl(phi)})
    for st, gst in zip(starts, gal.element_starts()):
        note_diff(name, "length", gst[0], st["station"])
        note_diff(name, "length", gst[1], st["E"])
        note_diff(name, "length", gst[2], st["N"])
        note_diff(name, "angle", gst[3], st["heading"])
    cases = [{"id": "AL-ELEMENT-ENDS", "source": "analytic", "ref": "facts-geometry.md 1.2",
              "inputs": {"alignment": ALIGN}, "expected": {"element_starts_and_end": starts}}]
    stations = [1000.0, 1060.0, 1120.0, 1150.0, 1200.0, 1275.0, 1350.0, 1390.0, 1430.0, 1460.0, 1490.0, 1535.0,
                1580.0, 1640.0, 1700.0, 1720.0, 1740.0, 1770.0, 1800.0, 1835.0, 1870.0, 1920.0, 1970.0]
    fwd, inv = [], []
    for s in stations:
        for v in (0.0, 7.5, -12.0):
            e, n, phi, k = hal.point(s, v)
            ge, gn, gphi, gk = gal.point(s, v)
            note_diff(name, "length", ge, e)
            note_diff(name, "length", gn, n)
            note_diff(name, "angle", gphi, phi)
            note_diff(name, "curvature", gk, k)
            fwd.append({"station": s, "offset": v, "E": fl(e), "N": fl(n), "heading": fl(phi), "curvature": fl(k)})
            gs, gv, info = gal.station_offset(fl(e), fl(n))
            assert gs is not None, (s, v)
            note_diff(name, "length", gs, s)
            note_diff(name, "length", gv, v)
            inv.append({"E": fl(e), "N": fl(n), "station": s, "offset": v})
    cases.append({"id": "AL-FORWARD", "source": "analytic", "ref": "facts-geometry.md 1.2 and 1.5",
                  "inputs": {"alignment": "AL-ELEMENT-ENDS"}, "expected": {"points": fwd}})
    cases.append({"id": "AL-INVERSE", "source": "analytic",
                  "ref": "facts-geometry.md 1.6; points generated by the forward computation, so the answer is "
                         "exact by construction",
                  "inputs": {"alignment": "AL-ELEMENT-ENDS"}, "expected": {"points": inv}})
    # points with no perpendicular foot: before the start and after the end
    e0, n0, phi0, _ = hal.point(1000.0)
    eb, nb = e0 - 5 * H.cos(phi0) + 3 * (-H.sin(phi0)), n0 - 5 * H.sin(phi0) + 3 * H.cos(phi0)
    e1, n1, phi1, _ = hal.point(hal.s_end)
    ea, na = e1 + 8 * H.cos(phi1), n1 + 8 * H.sin(phi1)
    for (ee, nn) in ((eb, nb), (ea, na)):
        gs, _, _ = gal.station_offset(fl(ee), fl(nn))
        assert gs is None
    cases.append({"id": "AL-INVERSE-OUTSIDE", "source": "analytic", "ref": "facts-geometry.md 1.6 step 3",
                  "inputs": {"alignment": "AL-ELEMENT-ENDS",
                             "points": [{"E": fl(eb), "N": fl(nb), "where": "5 m before the start, 3 m left"},
                                        {"E": fl(ea), "N": fl(na), "where": "8 m beyond the end on the tangent"}]},
                  "expected": {"result": "error: no perpendicular foot on the axis (no extrapolation)"}})
    write(folder, name, "Road axis with straights, arcs and clothoids (left, right, egg-shaped): forward and inverse", cases)


# ----------------------------------------------------------------------------------------------------------------
# 4. Vertical profiles
# ----------------------------------------------------------------------------------------------------------------

PROFILE_A = [[1000.0, 100.0, None], [1200.0, 108.0, ["sym", 160.0]], [1500.0, 99.0, ["unsym", 80.0, 120.0]],
             [1800.0, 105.0, ["circ", 6000.0]], [2100.0, 96.0, None]]
PROFILE_B = [[0.0, 50.0, None], [300.0, 32.0, ["circ", 3000.0]], [600.0, 50.0, None]]
# a curve that fills its two grade lines exactly (it starts at the first PVI and ends at the next one), an angle
# point (a PVI with no curve) and a circular sag
PROFILE_C = [[0.0, 100.0, None], [150.0, 106.0, ["sym", 300.0]], [300.0, 103.0, None],
             [420.0, 101.2, ["circ", 5000.0]], [700.0, 106.8, None]]
PROFILE_ERRORS = [
    ("V-ERR-PASSES-PVI", [[0.0, 100.0, None], [100.0, 104.0, ["sym", 250.0]], [200.0, 100.0, None]],
     "error: the vertical curve passes a neighbouring PVI"),
    ("V-ERR-OVERLAP", [[0.0, 100.0, None], [100.0, 104.0, ["sym", 120.0]], [200.0, 100.0, ["sym", 120.0]],
                       [300.0, 104.0, None]], "error: vertical curves overlap"),
    ("V-ERR-CURVE-AT-END", [[0.0, 100.0, ["sym", 20.0]], [100.0, 104.0, None]],
     "error: the first and last PVI carry no curve"),
]


def gprofile(spec):
    return G.Profile([(s, z, None if c is None else tuple(c)) for s, z, c in spec])


def v_vertical(folder):
    name = "vertical.json"
    cases = []
    angle_points = {"PROFILE-C": (300.0,)}
    for pid, spec, stations in (
            ("PROFILE-A", PROFILE_A, [1000.0, 1100.0, 1120.0, 1150.0, 1200.0, 1213.4, 1250.0, 1280.0, 1350.0,
                                      1420.0, 1460.0, 1500.0, 1560.0, 1620.0, 1700.0, 1800.0, 1900.0, 2000.0,
                                      2100.0]),
            ("PROFILE-B", PROFILE_B, [0.0, 100.0, 150.0, 200.0, 250.0, 300.0, 350.0, 400.0, 450.0, 500.0, 600.0]),
            ("PROFILE-C", PROFILE_C, [0.0, 75.0, 150.0, 225.0, 299.9, 300.0, 300.1, 330.0, 360.0, 420.0, 480.0,
                                      507.0, 600.0, 700.0])):
        gp = gprofile(spec)
        pts = []
        for s in stations:
            z, g = H.profile_at(spec, s)
            gz, gg = gp.at(s)
            note_diff(name, "length", gz, z)
            if s in angle_points.get(pid, ()):
                # the grade is two-valued at an angle point: only the elevation is a vector there
                pts.append({"station": s, "z": fl(z), "note": "angle point: grade omitted (two-valued)"})
                continue
            note_diff(name, "grade", gg, g)
            pts.append({"station": s, "z": fl(z), "grade": fl(g)})
        curves = []
        for i in range(1, len(spec) - 1):
            s_v, z_v, c = spec[i]
            if c and c[0] == "circ":
                g1 = (H.dec(spec[i][1]) - H.dec(spec[i - 1][1])) / (H.dec(spec[i][0]) - H.dec(spec[i - 1][0]))
                g2 = (H.dec(spec[i + 1][1]) - H.dec(spec[i][1])) / (H.dec(spec[i + 1][0]) - H.dec(spec[i][0]))
                cg = H.circ_geometry(s_v, z_v, g1, g2, c[1])
                gg = G.circular_vc_geometry(s_v, z_v, fl(g1), fl(g2), c[1])
                for key in ("s_a", "z_a", "s_e", "z_e", "Lh", "T", "arc"):
                    note_diff(name, "length", gg[key], cg[key])
                # departure of the parabola with the same PVI and L = R |g2 - g1| at the PVI station
                L = H.dec(c[1]) * abs(g2 - g1)
                para = [list(spec[i - 1]), [s_v, z_v, ["sym", L]], list(spec[i + 1])]
                zc, _ = H.profile_at(spec, s_v)
                zp, _ = H.profile_at(para, s_v)
                curves.append({"pvi_station": s_v, "R": c[1], "g1": fl(g1), "g2": fl(g2), "T": fl(cg["T"]),
                               "s_a": fl(cg["s_a"]), "z_a": fl(cg["z_a"]), "s_e": fl(cg["s_e"]),
                               "z_e": fl(cg["z_e"]), "Lh": fl(cg["Lh"]), "arc": fl(cg["arc"]),
                               "parabola_same_K_length": fl(L),
                               "dz_circle_minus_parabola_at_pvi": fl(zc - zp)})
        case = {"id": "V-" + pid, "source": "analytic",
                "ref": "facts-geometry.md 2.2 (symmetric and unsymmetric parabolas; exact circle)",
                "inputs": {"pvis": spec, "pvi_format": "[station, elevation, curve]; curve = null | ['sym', L] | "
                                                       "['unsym', L1, L2] | ['circ', R]"},
                "expected": {"points": pts}}
        if curves:
            case["expected"]["circular_curves"] = curves
        cases.append(case)
    # published: the circular vertical curves of the dataset's alignment 1, printed to 1e-4 m
    for row in P.DATASET_PROFILE_1:
        if row[1] != "CIRCULARARC":
            continue
        _, _, s0, lh, z0, g1, g2, r = row
        R = abs(r)
        a1, a2 = H.atan(H.dec(g1)), H.atan(H.dec(g2))
        lh_c = H.dec(R) * abs(H.sin(a2) - H.sin(a1))
        cases.append({"id": IDS["dataset vertical segment"] % row[0], "source": "published",
                      "ref": "facts-geometry.md 2.3 and 7.2: the published dataset, alignment 1, vertical segment %d"
                             % row[0],
                      "inputs": {"start_station": s0, "start_z": z0, "g1": g1, "g2": g2, "R": R,
                                 "crest": r > 0},
                      "expected": {"Lh": lh, "Lh_exact_circle": fl(lh_c), "parabola_same_K_length": R * abs(g2 - g1)},
                      "tolerance": {"Lh": {"abs": 5e-5, "why": "printed to 1e-4 m"}}})
    # invalid profiles and stations outside the profile: an Error, never an extrapolation
    for cid, spec, result in PROFILE_ERRORS:
        try:
            gprofile(spec)
            raise AssertionError("%s was accepted" % cid)
        except ValueError:
            pass
        cases.append({"id": cid, "source": "analytic", "ref": "facts-geometry.md 2.1 (curve placement rules)",
                      "inputs": {"pvis": spec}, "expected": {"result": result}})
    gp = gprofile(PROFILE_C)
    for s in (-0.5, 700.5):
        try:
            gp.at(s)
            raise AssertionError("station %g was accepted" % s)
        except ValueError:
            pass
    cases.append({"id": "V-ERR-OUTSIDE", "source": "analytic", "ref": "facts-geometry.md 2.1 and ruling 4",
                  "inputs": {"pvis": "V-PROFILE-C", "stations": [-0.5, 700.5]},
                  "expected": {"result": "error: station outside the profile"}})
    write(folder, name, "Vertical profiles: symmetric and unsymmetric parabolas, exact circular arcs", cases)


# ----------------------------------------------------------------------------------------------------------------
# 5. Crossfall
# ----------------------------------------------------------------------------------------------------------------

XF_ROWS = [[1000.0, 0.025, -0.025, 0.0],      # one slope, rising to the left 2.5 %
           [1100.0, -0.025, -0.025, 0.0],     # normal crown on the axis
           [1200.0, -0.02, -0.03, 1.5],       # two slopes, crown 1.5 m left of the axis
           [1300.0, -0.02, -0.03, -2.0],      # crown 2 m right of the axis
           [1400.0, -0.0575, 0.0575, 0.0]]    # one slope, rising to the right 5.75 %


def v_crossfall(folder):
    name = "crossfall.json"
    gx = G.Crossfall(XF_ROWS)
    pts = []
    for s in (1000.0, 1050.0, 1100.0, 1150.0, 1200.0, 1250.0, 1300.0, 1350.0, 1400.0):
        ql, qr, c = H.crossfall_at(XF_ROWS, s)
        gql, gqr, gc = gx.at(s)
        note_diff(name, "grade", gql, ql)
        note_diff(name, "grade", gqr, qr)
        note_diff(name, "length", gc, c)
        for v in (-12.0, -4.25, -2.0, 0.0, 1.5, 3.0, 9.425):
            r = H.crossfall_rise(ql, qr, c, v)
            note_diff(name, "length", gx.rise(s, v), r)
            pts.append({"station": s, "offset": v, "qL": fl(ql), "qR": fl(qr), "crown": fl(c), "rise": fl(r)})
    cases = [{"id": "XF-TABLE", "source": "analytic", "ref": "facts-geometry.md 3.1",
              "inputs": {"rows": XF_ROWS, "row_format": "[station, qL, qR, crown offset (+ left)]"},
              "expected": {"points": pts}},
             {"id": "XF-OUTSIDE", "source": "analytic", "ref": "facts-geometry.md 3.1 (no extrapolation)",
              "inputs": {"rows": "XF-TABLE", "stations": [999.0, 1400.5]},
              "expected": {"result": "error: station outside the crossfall table"}}]
    write(folder, name, "Crossfall: one slope or two slopes about a crown, linear between stations", cases)


# ----------------------------------------------------------------------------------------------------------------
# 6. Section placement and level comparison (on the alignment ALIGN)
# ----------------------------------------------------------------------------------------------------------------

PLACE_PROFILE = [[1000.0, 200.0, None], [1500.0, 215.0, ["sym", 300.0]], [1970.0, 205.6, None]]
PLACE_XF = [[1000.0, 0.025, -0.025, 0.0], [1970.0, -0.0575, 0.0575, 0.0]]
SECTION = [[6.0, 0.0], [6.0, -0.25], [4.7, -0.25], [4.7, -1.5], [-4.7, -1.5], [-4.7, -0.25], [-6.0, -0.25],
           [-6.0, 0.0]]


def v_placement(folder):
    name = "section_placement.json"
    hal, gal = alignments(ALIGN)
    gprof = gprofile(PLACE_PROFILE)
    # stations of ALIGN: line 1000-1120, clothoid 1120-1200, arc R 300 left 1200-1350, clothoid 1350-1430,
    # line 1430-1490, clothoid 1490-1580, arc R 450 right 1580-1700, clothoid R 450 -> R 300 right 1700-1740,
    # arc R 300 right 1740-1800, clothoid 1800-1870, line 1870-1970
    crown_xf = [[1000.0, -0.025, -0.025, 0.0], [1970.0, -0.02, -0.03, 1.5]]
    cases = []
    for cid, offset_table, s, skew, mode, xf_rows, note in (
            ("PL-STRAIGHT-ORTHO", [[1000.0, 4.25]], 1060.0, 0.0, "shear", PLACE_XF,
             "straight, bridge axis 4.25 m left"),
            ("PL-ARC-ORTHO", [[1000.0, -4.25]], 1275.0, 0.0, "shear", PLACE_XF,
             "middle of the left arc R 300 (1200 to 1350), bridge axis 4.25 m right"),
            ("PL-CLOTHOID-ORTHO", [[1000.0, -4.25]], 1530.0, 0.0, "shear", PLACE_XF,
             "inside the clothoid from a straight into the right arc R 450 (1490 to 1580)"),
            ("PL-STRAIGHT-SKEW", [[1000.0, 4.25]], 1060.0, math.radians(20.0), "shear", PLACE_XF,
             "straight, skew +20 deg"),
            ("PL-ARC-SKEW", [[1000.0, -4.25]], 1350.0, math.radians(-15.0), "shear", PLACE_XF,
             "skew -15 deg at the end of the left arc (1350): the points fall on the arc and on the next clothoid"),
            ("PL-VARYING-OFFSET", [[1000.0, 2.0], [1300.0, 6.5]], 1200.0, 0.0, "shear", PLACE_XF,
             "offset 2.0 m to 6.5 m left between 1000 and 1300"),
            ("PL-CROWN-ORTHO", [[1000.0, 4.25]], 1060.0, 0.0, "shear", crown_xf,
             "two slopes about a crown that moves from the axis to 1.5 m left; the section crosses the crown"),
            ("PL-ARC-ROTATE", [[1000.0, -4.25]], 1275.0, 0.0, "rotate", PLACE_XF,
             "the rotation alternative, for comparison with PL-ARC-ORTHO"),
            ("PL-STRAIGHT-ROTATE", [[1000.0, 4.25]], 1060.0, 0.0, "rotate", PLACE_XF,
             "the rotation alternative, for comparison with PL-STRAIGHT-ORTHO")):
        law = G.OffsetLaw(offset_table)
        gxf = G.Crossfall(xf_rows)
        e_b, n_b, psi, d = H.section_frame(hal, offset_table, s, skew)
        ge, gn, gpsi, gd = G.section_frame(gal, law, s, skew)
        note_diff(name, "length", ge, e_b)
        note_diff(name, "length", gn, n_b)
        note_diff(name, "angle", gpsi, psi)
        _, _, _, _, _, psi_b = H.bridge_axis_point(hal, offset_table, s)
        gpsi_b = G.bridge_axis_point(gal, law, s)[5]
        note_diff(name, "angle", gpsi_b, psi_b)
        z_road, _ = H.profile_at(PLACE_PROFILE, s)
        z_ref = z_road + H.rise(xf_rows, s, d) - H.dec(0.06)
        pts = []
        for dX, dY in SECTION:
            g = G.place_point(gal, law, gprof, gxf, s, dX, dY, skew=skew, surfacing=0.06, mode=mode)
            sg = None
            if skew != 0.0:
                sg = gal.station_offset(g[0], g[1])[0]
            e, n, z = H.place_point(hal, offset_table, PLACE_PROFILE, xf_rows, s, dX, dY, skew=skew, surfacing=0.06,
                                    mode=mode, s_guess=sg)
            for a, b in zip(g, (e, n, z)):
                note_diff(name, "length", a, b)
            pts.append({"dX": dX, "dY": dY, "E": fl(e), "N": fl(n), "Z": fl(z)})
        cases.append({"id": cid, "source": "analytic", "ref": "facts-geometry.md 4", "note": note,
                      "inputs": {"alignment": "alignment.json AL-ELEMENT-ENDS", "profile": PLACE_PROFILE,
                                 "crossfall": xf_rows, "bridge_offset": offset_table, "station": s, "skew": skew,
                                 "surfacing": 0.06, "mode": mode, "section_points": SECTION},
                      "expected": {"E_B": fl(e_b), "N_B": fl(n_b), "psi": fl(psi), "d": fl(d),
                                   "psi_bridge": fl(psi_b), "z_ref": fl(z_ref), "points": pts}})
    # level comparison, plain quantities
    lc_cases = []
    for cid, args in (("LC-BEARING", (727.6247162, 0.235625, 0.06, 3.5, 0.0, 714.7, 1.7, 7.3)),
                      ("LC-FIXED", (789.0, 0.244375, 0.06, 1.5, 0.0, 776.183, 1.4, 9.5)),
                      ("LC-BEARING-0.4", (789.0, 0.244375, 0.06, 1.5, 0.4, 775.091, 1.5, 10.1))):
        r = H.level_comparison(*args)
        g = G.level_comparison(*args)
        for k in r:
            note_diff("level_comparison.json", "length", g[k], r[k])
        keys = ("z_road", "rise_to_bridge_axis", "surfacing", "depth", "bearing_height", "founding_level",
                "foundation_thickness", "h_designer")
        lc_cases.append({"id": cid, "source": "analytic", "ref": "facts-geometry.md 5",
                         "inputs": dict(zip(keys, args)), "expected": {k: fl(v) for k, v in r.items()}})
    write(folder, name, "Placing a section: bridge-axis point, local axes, shear (recommended) and rotation", cases)
    write(folder, "level_comparison.json", "Level comparison at a support (information, never pass/fail)", lc_cases)


# ----------------------------------------------------------------------------------------------------------------
# 7. Published clothoids
# ----------------------------------------------------------------------------------------------------------------

def v_published(folder):
    name = "published_clothoids.json"
    cases = []
    # 7.1: a clothoid out of a straight into an arc, printed northing first
    ex = P.CLOTHOID_EXAMPLE
    en = lambda k: [ex[k][1], ex[k][0]]  # noqa: E731  (the printed point as E, N)
    cases.append({
        "id": IDS["clothoid example"], "source": "published",
        "ref": "facts-geometry.md 7.1: a published clothoid example, a line, a spiral and an arc printed to 1e-6 m",
        "inputs": {"line_start_BP_EN": en("BP"), "spiral_start_KA_EN": en("KA"),
                   "start_heading_rule": "direction of the line BP -> KA1-1",
                   "spiral": {"length": 37.5, "radiusStart": "INF", "radiusEnd": 150.0, "rot": "ccw",
                              "spiType": "clothoid"}, "curve": {"radius": 150.0, "rot": "ccw"},
                   "printed_order": "northing easting (swapped to E, N here)"},
        "expected": {"spiral_end_KE_EN": en("KE"), "spiral_PI_EN": en("PI"), "curve_centre_EN": en("CEN")},
        "tolerance": {"length": {"abs": 5e-6, "why": "printed to 1e-6 m; the start direction comes from two printed "
                                                     "points 94.9 m apart (about 7.5e-9 rad), which moves the "
                                                     "centre, 150 m away, by about 1e-6 m"}},
        "result_of_this_implementation_mm": {k: round(v, 4) for k, v in P.check_clothoid_example([]).items()}})
    # 7.2: the dataset's alignment 1, each segment's end against the next segment's start
    for a, b in zip(P.DATASET_ALIGNMENT_1, P.DATASET_ALIGNMENT_1[1:]):
        e, n, phi = P.segment_end(a)
        cases.append({
            "id": IDS["dataset segment"] % a[0], "source": "published",
            "ref": "facts-geometry.md 7.2: the published dataset, alignment 1, segment %d end = segment %d start"
                   % (a[0], b[0]),
            "inputs": {"type": a[1], "start_E": a[2], "start_N": a[3], "start_heading": a[4],
                       "csv_radius_start": a[5], "csv_radius_end": a[6], "length": a[7],
                       "csv_radius_sign": "positive = right, 0 = infinite (curvature = -1/R)"},
            "expected": {"E": b[2], "N": b[3], "heading": b[4]},
            "tolerance": {"length": {"abs": 1e-3, "why": "N printed to 1 mm at both ends"},
                          "angle": {"abs": 2e-8, "why": "directions printed to 1e-9 rad but rounded inconsistently "
                                                        "(7e-9 rad)"}},
            "result_of_this_implementation": {"dE_mm": round((e - b[2]) * 1000, 4),
                                              "dN_mm": round((n - b[3]) * 1000, 4), "dheading": phi - b[4]}})
    # 7.3: a printed spiral table in US survey feet (loose); the result is computed from the D and Ls written below
    D, Ls, pub = P.SPIRAL_TABLE["D_deg"], P.SPIRAL_TABLE["Ls_ft"], P.SPIRAL_TABLE["printed"]
    R = 18000 / (math.pi * D)
    st = G.clothoid_standard(Ls, R)
    cases.append({
        "id": IDS["spiral table"], "source": "published",
        "ref": "facts-geometry.md 7.3: a published spiral table in US survey feet, a loose check",
        "inputs": {"units": "US survey feet", "D_deg": D, "Ls": Ls,
                   "R": "18000/(pi*D) = %.6f (US arc definition)" % R},
        "expected": {"tau_deg": pub["DE_deg"], "k": pub["t"], "chord": pub["chord CS"], "X": pub["x"], "Y": pub["y"],
                     "p": pub["Q"]},
        "tolerance": {"length": {"abs": 0.01, "why": "legacy tables; the printed X and Y are inconsistent with the "
                                                     "printed chord (sqrt(X^2+Y^2) = %.3f); loose check only"
                                                     % math.hypot(pub["x"], pub["y"])}},
        "result_of_this_implementation": {"tau_deg": math.degrees(st["tau"]), "k": st["k"], "chord": st["chord"],
                                          "X": st["X"], "Y": st["Y"], "p": st["p"]}})
    write(folder, name, "Published clothoid examples (each with its own printed-precision tolerance)", cases)


# ----------------------------------------------------------------------------------------------------------------
# 8. The two samples (test examples only), from the owner's workbooks
# ----------------------------------------------------------------------------------------------------------------

def v_samples(folder, wb1, wb2):
    """sample_bridge1.json and sample_bridge2.json, from the two workbooks samples.read_workbook read."""
    m1, m2 = SB.model_bridge1(wb1), SB.model_of_record(wb2)
    r1, r2 = SB.compute(wb1, m1), SB.compute(wb2, m2)
    # S1's skew is its typed theta minus the orthogonal direction, as samples.py computes it from the rows
    # (samples.typed_skews_deg): no number is typed here. Without such a deviation there is no skew for its section
    skews = SB.typed_skews_deg(r2)
    if "S1" not in skews:
        raise ValueError("Sample 2: axis 'S1' has no typed theta deviation over 0.01 deg, so its section has no skew")
    for wb, m, rows, fname, sec_axes in (
            (wb1, m1, r1, "sample_bridge1.json",
             [("SEC06, STATION 2+463.02, LENGTH 4.00m", 0.0), ("A1, STATION 2+429.02", 0.0)]),
            (wb2, m2, r2, "sample_bridge2.json", [("A1", 0.0), ("S1", skews["S1"])])):
        ra = m["road_axis"]
        spec = {"start_E": ra["start_e"], "start_N": ra["start_n"], "start_heading": ra["start_heading"],
                "start_station": ra["start_station"], "elements": ra["elements"]}
        hal, gal = alignments(spec)
        side = 1 if m["dx_side_of_workbook"] == "left" else -1
        cases = []
        for r in rows:
            s = r["station"]
            e_b, n_b, psi, d = H.section_frame(hal, m["bridge_offset"], s)
            theta = (psi if side == 1 else psi - H.PI) * 180 / H.PI % 360
            z_road, grade = H.profile_at(m["profile"], s)
            rz = H.rise(m["crossfall"], s, d)
            exp = {"E": fl(e_b), "N": fl(n_b), "psi": fl(psi), "theta_deg": fl(theta), "z_road": fl(z_road),
                   "grade": fl(grade), "rise_to_bridge_axis": fl(rz),
                   "z_structure": fl(z_road + rz - H.dec(m["surfacing"]))}
            for k, kind in (("E", "length"), ("N", "length"), ("z_road", "length"), ("z_structure", "length")):
                note_diff(fname, kind, r[k], exp[k])
            note_diff(fname, "angle_deg", r["theta_deg"], exp["theta_deg"])
            inp = {"axis": r["axis"], "type": r["type"], "station": s}
            if "h_current" in r:
                # the three cells as compute() read them from the axis row: the workbook's own values (an int is
                # written as an int)
                lc = H.level_comparison(z_road, rz, m["surfacing"], r["depth"], r["bearing_height"],
                                        r["founding_level"], r["foundation_thickness"], r["h_designer"])
                inp.update({"depth": r["depth"], "bearing_height": r["bearing_height"],
                            "founding_level": r["founding_level"], "foundation_thickness": r["foundation_thickness"],
                            "h_designer": r["h_designer"]})
                for k in ("z_pier_top", "z_foundation_top", "h_current", "diff_current_minus_designer",
                          "diff_designer_minus_current"):
                    exp[k] = fl(lc[k])
                    note_diff(fname, "length", r[k], exp[k])
            cases.append({"id": "%s-%s@%.2f" % (m["name"].upper(), r["axis"].split(",")[0], s),
                          "source": "sample-bridge",
                          "ref": "facts-geometry.md 8; model inputs in 'model' below; the workbook values are "
                                 "information, not the expected values",
                          "inputs": inp, "expected": exp,
                          "workbook": r["workbook"],
                          "residual_model_minus_workbook": r["residual"]})
        # section points of some axes (ruling 13 blocks a section whose typed side disagrees with a point's offset)
        for sec_axis, skew_deg in sec_axes:
            skew = math.radians(skew_deg)
            s, pts = SB.section_points(wb, m, sec_axis, skew=skew)
            blocked = [p["point"] for p in pts if p["side_disagrees"]]
            ax = next(a for a in wb["AXIS_DATA"] if a.get("Axis") == sec_axis)
            sec_case = {"id": "%s-SECTION-%s%s" % (m["name"].upper(), sec_axis.split(",")[0],
                                                   "-SKEW" if skew else ""),
                        "source": "sample-bridge",
                        "ref": "facts-geometry.md 4 and 8; ruling 13 (side and signed offset must agree)",
                        "note": ("section %s; skew %+g deg = the workbook's typed theta minus the orthogonal direction"
                                 % (ax["Section"], skew_deg)) if skew else "section %s, orthogonal" % ax["Section"],
                        "inputs": {"station": s, "skew": skew, "skew_deg": skew_deg,
                                   "points": [{"point": p["point"], "dX_left": p["dX_left"], "dY": p["dY"],
                                               "side_typed_in_workbook": p["side_typed"]} for p in pts],
                                   "side_rule": "workbook 'N' = its +dX side (%s); a point whose side disagrees with "
                                                "the sign of its dX blocks the section; dX = 0 agrees with either side"
                                                % m["dx_side_of_workbook"]}}
            if blocked:
                sec_case["expected"] = {"result": "error: side and signed offset disagree at point(s) %s; the "
                                                  "section and everything that depends on it are not computed"
                                                  % blocked}
            else:
                exp_pts = []
                for p in pts:
                    sg = gal.station_offset(p["E"], p["N"])[0] if skew else None
                    e, n, z = H.place_point(hal, m["bridge_offset"], m["profile"], m["crossfall"], s, p["dX_left"],
                                            p["dY"], skew=skew, surfacing=m["surfacing"], s_guess=sg)
                    for a, b in zip((p["E"], p["N"], p["Z"]), (e, n, z)):
                        note_diff(fname, "length", a, b)
                    q = {"point": p["point"], "E": fl(e), "N": fl(n), "Z": fl(z)}
                    if p["workbook"]:
                        q["workbook_EN_Z"] = list(p["workbook"])
                        q["residual_mm"] = [round((fl(e) - p["workbook"][0]) * 1000, 3),
                                            round((fl(n) - p["workbook"][1]) * 1000, 3),
                                            round((fl(z) - p["workbook"][2]) * 1000, 3)]
                    exp_pts.append(q)
                sec_case["expected"] = {"points": exp_pts}
            cases.append(sec_case)
        write(folder, fname, "Sample bridge (test example only): every support and coordinate axis", cases,
              extra={"model": m, "model_note": "road axis reconstructed from the typed bridge-axis points "
                                               "(facts-geometry.md 8); these numbers are the inputs of the test"})


def arguments(argv):
    parser = argparse.ArgumentParser(description="Write the StationX geometry test vectors.")
    parser.add_argument("--out", default=CV.VECTORS, help="folder to write the files into (default: %(default)s)")
    parser.add_argument("--samples", metavar="DIR",
                        help="the folder of the two sample workbooks (%s); without it the two sample files are "
                             "not written" % ", ".join(SB.WORKBOOKS))
    return parser.parse_args(argv)


def main(argv=None):
    args = arguments(argv)
    # the workbooks are read first, so that a missing one stops the run before any file is written
    books = [SB.read_workbook(os.path.join(args.samples, name)) for name in SB.WORKBOOKS] if args.samples else None
    os.makedirs(args.out, exist_ok=True)
    DIFFS.clear()
    for make in (v_fresnel, v_elements, v_alignment, v_vertical, v_crossfall, v_placement, v_published):
        make(args.out)
    if books:
        v_samples(args.out, *books)
    else:
        print("sample_bridge1.json and sample_bridge2.json not written: they need the workbooks, --samples DIR")
    print("\nLargest |double (sxgeom) - reference (hiprec)| per file and kind:")
    for (f, kind), d in sorted(DIFFS.items()):
        print("   %-28s %-12s %.1e" % (f, kind, d))
    return 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())
