"""The two samples, as TEST EXAMPLES ONLY (owner's ruling 7): define each alignment, the secondary axis's offset,
the profile and the crossfall in the StationX model, compute every support and coordinate axis, and report
residuals against the values typed or calculated in the workbooks.

Nothing here imports a workbook into StationX or copies its layout (ruling 5). The workbooks are opened with
openpyxl for their saved values only (data_only=True); nothing is written to them. Table headers contain line
breaks; they are normalised by collapsing whitespace. openpyxl is imported only when a workbook is read, so the
other scripts run without it.

Reading (facts-geometry.md section 8.1):
  - Each workbook stores only the secondary axis's points (X, Y, theta) per axis; the alignment is reconstructed by
    a least squares fit that keeps the station spacing (a line for Sample 1, an arc for Sample 2).
  - The secondary axis lies on the workbook's +dX side and the deck is one plane rising from the alignment toward
    it: Structure Elevation = Alignment Elevation + offset * e - asphalt, and the Points sheets rise toward +dX.
  - The profile is the workbook's PROFILE_DATA segments (PVC, PVI, PVT), turned into a PVI list that reproduces them.

Run from the repository root:  python -I tools/stationx/samples.py --samples DIR [--json OUT]
DIR is the folder of the two workbooks (WORKBOOKS below), which never enter the repository.
"""
import argparse
import json
import math
import os
import sys
import warnings

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import sxgeom as G  # noqa: E402

# the owner's two workbooks, Sample 1 and Sample 2, by their file names
WORKBOOKS = ("bridge1.xlsx", "bridge2.xlsx")
X, Y = "Axis Center X Coordinate", "Axis Center Y Coordinate"
# the column of the designer's pier height, under the header the owner's workbooks give it
DESIGNER_HEIGHT = "Pier Height (IFC DWG)"


# ----------------------------------------------------------------------------------------------------------------
# Reading
# ----------------------------------------------------------------------------------------------------------------

def norm(h):
    return " ".join(str(h).split())


def read_workbook(path):
    """The tables of one workbook, as saved: nothing is written back."""
    if not os.path.isfile(path):
        raise FileNotFoundError("the sample workbook is missing: %s" % path)
    from openpyxl import load_workbook          # here, so that importing this module needs no openpyxl
    with warnings.catch_warnings():
        warnings.simplefilter("ignore")         # openpyxl warns about workbook features it does not read
        wb = load_workbook(path, data_only=True, read_only=False)

    def table(name):
        for ws in wb.worksheets:
            if name in ws.tables:
                rows = [[c.value for c in r] for r in ws[ws.tables[name].ref]]
                hdr = [norm(h) for h in rows[0]]
                return [dict(zip(hdr, r)) for r in rows[1:] if any(v not in (None, "") for v in r)]
        raise KeyError(name)

    data = {t: table(t) for t in ("PROFILE_DATA", "SECTION_DATA", "AXIS_DATA", "COORDINATE_DATA",
                                  "Level_Verification_Calculations", "SECTION_PROPERTY")}
    pts, cur = {}, None
    for row in wb["Points"].iter_rows(min_row=4, values_only=True):
        if row[1] not in (None, ""):
            cur = row[1]
            pts[cur] = {}
        elif cur is not None and row[2] is not None and row[3] is not None:
            pts[cur][row[2]] = (row[3], row[4], row[5])
    data["Points"] = pts
    wb.close()
    return data


def num(v):
    return isinstance(v, (int, float)) and not isinstance(v, bool)


def section_value(section, axis, column):
    """A number read from one SECTION_DATA row, the one named in 'Section' by the axis `axis`. An empty cell (None or
    '') reads as 0.0, as the workbook's own formulas read it. A row without the column, or a cell that holds anything
    but a number, is refused: read as 0.0 it would move a support's levels without a word."""
    if column not in section:
        raise ValueError("SECTION_DATA: section '%s' of axis '%s' has no column '%s'" % (section, axis, column))
    v = section[column]
    if v in (None, ""):
        return 0.0
    if not num(v):
        raise ValueError("SECTION_DATA: section '%s' of axis '%s' has no number in '%s': %r" % (section, axis, column, v))
    return float(v)


def coordinate_points(wb, least, exclude=()):
    """COORDINATE_DATA as (station, X, Y) points, in the order of the table, for a fit that needs `least` of them.

    A row with an 'Axis' needs a number in 'Station', X and Y: without one it used to be left out of the fit without a
    word, so the alignment was fitted to fewer points than the workbook holds. A row with no 'Axis' is read as before:
    nothing in it, or without a number in 'Station' and X, it is left out; with both, it is a point."""
    rows = []
    for c in wb["COORDINATE_DATA"]:
        for k in ("Station", X, Y):
            if c.get("Axis") and not num(c.get(k)):
                raise ValueError("COORDINATE_DATA: axis '%s' has no number in '%s': %r" % (c["Axis"], k, c.get(k)))
        if num(c.get(X)) and num(c.get("Station")) and c.get("Axis") not in exclude:
            rows.append(c)
    if len(rows) < least:
        raise ValueError("COORDINATE_DATA: only %d point%s with a number in 'Station', '%s' and '%s'; a fit needs %d"
                         % (len(rows), "" if len(rows) == 1 else "s", X, Y, least))
    return [(c["Station"], c[X], c[Y]) for c in rows]


def profile_from_segments(rows):
    """PVI list [station, elevation, curve] that reproduces the workbook's PROFILE_DATA segments exactly.

    A 'Straight' segment runs from its PVC to its PVT; a 'Vertical Curve' segment is one parabola from PVC to PVT
    through the PVI (the workbook evaluates a (s - PVC)^2 + G1 (s - PVC) + z_PVC with a = (G2 - G1) / (2 L)), which is
    the symmetric parabola only when the PVI is centred; anything else is refused. Every segment end becomes a PVI;
    where the grades on both sides of it differ and no curve is given, it is an angle point."""
    segs = [r for r in rows if r.get("Segment Type") in ("Straight", "Vertical Curve")]
    if not segs:
        raise ValueError("PROFILE_DATA: no row has 'Straight' or 'Vertical Curve' in 'Segment Type'")
    pvis = [[float(segs[0]["PVC [STATION]"]), float(segs[0]["PVC [ELEVATION]"]), None]]
    for i, r in enumerate(segs):
        s_a, s_e = float(r["PVC [STATION]"]), float(r["PVT [STATION]"])
        z_a = float(r["PVC [ELEVATION]"])
        if abs(s_a - pvis[-1][0]) > 1e-9:
            raise ValueError("profile segments are not contiguous at %.3f" % s_a)
        if abs(z_a - pvis[-1][1]) > 1e-9:      # a step between two segments would be dropped without a word
            raise ValueError("PROFILE_DATA: segment %d begins at %.3f with 'PVC [ELEVATION]' %.4f, where the segment "
                             "before it ends at 'PVT [ELEVATION]' %.4f" % (i + 1, s_a, z_a, pvis[-1][1]))
        if r["Segment Type"] == "Vertical Curve":
            s_v = float(r["PVI [STATION]"])
            if abs((s_v - s_a) - (s_e - s_v)) > 1e-9:
                raise ValueError("the workbook's one-parabola formula needs a centred PVI")
            pvis.append([s_v, float(r["PVI [ELEVATION]"]), ["sym", round(s_e - s_a, 9)]])
        pvis.append([s_e, float(r["PVT [ELEVATION]"]), None])
    return pvis


# ----------------------------------------------------------------------------------------------------------------
# Fits (the alignments are not in the workbooks; they are reconstructed from the secondary axis's typed points)
# ----------------------------------------------------------------------------------------------------------------

def solve(a, b):
    n = len(b)
    m = [list(map(float, a[i])) + [float(b[i])] for i in range(n)]
    for i in range(n):
        p = max(range(i, n), key=lambda k: abs(m[k][i]))
        m[i], m[p] = m[p], m[i]
        for k in range(i + 1, n):
            f = m[k][i] / m[i][i]
            for j in range(i, n + 1):
                m[k][j] -= f * m[i][j]
    x = [0.0] * n
    for i in range(n - 1, -1, -1):
        x[i] = (m[i][n] - sum(m[i][j] * x[j] for j in range(i + 1, n))) / m[i][i]
    return x


def fit_line(pts, s_ref):
    """Least squares straight line with the station spacing kept: P_i = P0 + (s_i - s_ref) u, |u| = 1."""
    sb = sum(p[0] for p in pts) / len(pts)
    eb = sum(p[1] for p in pts) / len(pts)
    nb = sum(p[2] for p in pts) / len(pts)
    ue = sum((p[0] - sb) * (p[1] - eb) for p in pts)
    un = sum((p[0] - sb) * (p[2] - nb) for p in pts)
    phi = math.atan2(un, ue)
    return eb - (sb - s_ref) * math.cos(phi), nb - (sb - s_ref) * math.sin(phi), phi


def fit_arc(pts, s_ref, d_out, R_fixed=None):
    """Least squares arc for points on a parallel at distance d_out OUTSIDE a left-turning arc of the alignment:
    B_i = C + (R + d_out)(cos lam_i, sin lam_i), lam_i = lam0 + (s_i - s_ref) / R.  Unknowns cx, cy, R, lam0
    (R omitted when fixed). Gauss-Newton, started from the algebraic circle through the points."""
    e0 = sum(p[1] for p in pts) / len(pts)
    n0 = sum(p[2] for p in pts) / len(pts)
    xs = [p[1] - e0 for p in pts]
    ys = [p[2] - n0 for p in pts]
    zz = [x * x + y * y for x, y in zip(xs, ys)]
    A = [[sum(x * x for x in xs), sum(x * y for x, y in zip(xs, ys)), sum(xs)],
         [sum(x * y for x, y in zip(xs, ys)), sum(y * y for y in ys), sum(ys)],
         [sum(xs), sum(ys), len(xs)]]
    b = [-sum(x * z for x, z in zip(xs, zz)), -sum(y * z for y, z in zip(ys, zz)), -sum(zz)]
    dd, ee, ff = solve(A, b)
    cx, cy = -dd / 2, -ee / 2
    rho = math.sqrt(cx * cx + cy * cy - ff)
    R = rho - d_out if R_fixed is None else R_fixed
    lam0 = math.atan2(ys[0] - cy, xs[0] - cx) - (pts[0][0] - s_ref) / R
    params = [cx, cy, R, lam0] if R_fixed is None else [cx, cy, lam0]
    for _ in range(50):
        J, r = [], []
        for s, e, n in pts:
            if R_fixed is None:
                cx, cy, R, lam0 = params
            else:
                cx, cy, lam0 = params
            lam = lam0 + (s - s_ref) / R
            rho = R + d_out
            c, sn = math.cos(lam), math.sin(lam)
            r += [cx + rho * c - (e - e0), cy + rho * sn - (n - n0)]
            dl_dR = -(s - s_ref) / (R * R)
            if R_fixed is None:
                J += [[1, 0, c - rho * sn * dl_dR, -rho * sn], [0, 1, sn + rho * c * dl_dR, rho * c]]
            else:
                J += [[1, 0, -rho * sn], [0, 1, rho * c]]
        k = len(params)
        JTJ = [[sum(J[i][a] * J[i][b] for i in range(len(J))) for b in range(k)] for a in range(k)]
        JTr = [sum(J[i][a] * r[i] for i in range(len(J))) for a in range(k)]
        step = solve(JTJ, JTr)
        params = [p - d for p, d in zip(params, step)]
        if max(abs(d) for d in step) < 1e-13:
            break
    if R_fixed is None:
        cx, cy, R, lam0 = params
    else:
        cx, cy, lam0 = params
    rms = math.sqrt(sum(v * v for v in r) / len(pts))
    return cx + e0, cy + n0, R, lam0, rms


# ----------------------------------------------------------------------------------------------------------------
# The two models. Their keys and texts go into sample_bridge1.json and sample_bridge2.json as they are.
# ----------------------------------------------------------------------------------------------------------------

def model_bridge1(wb):
    pts = coordinate_points(wb, 2)
    s_ref = 2429.02
    e0, n0, phi = fit_line(pts, s_ref)
    d = 9.425                       # secondary axis LEFT of the alignment: the workbook's +dX side (section 8.1)
    s_start, s_end = 2400.0, 2650.0
    # the alignment's start = the secondary axis's point at s_start moved 9.425 m to the right
    be, bn = e0 + (s_start - s_ref) * math.cos(phi), n0 + (s_start - s_ref) * math.sin(phi)
    start_e, start_n = be + d * math.sin(phi), bn - d * math.cos(phi)
    return {
        "name": "bridge1",
        "road_axis": {"start_e": round(start_e, 4), "start_n": round(start_n, 4), "start_heading": round(phi, 12),
                      "start_station": s_start, "elements": [["line", s_end - s_start, 0.0, 0.0]]},
        "bridge_offset": [[s_start, d]],
        "profile": profile_from_segments(wb["PROFILE_DATA"]),
        "crossfall": [[s_start, 0.025, -0.025, 0.0], [s_end, 0.025, -0.025, 0.0]],
        "surfacing": 0.06,
        "dx_side_of_workbook": "left",
        "fit": {"method": "least-squares line through %d typed bridge-axis points, station spacing kept" % len(pts),
                "s_ref": s_ref, "E_ref": e0, "N_ref": n0, "heading": phi},
    }


# Sample 2's model of record (section 8.3): R = 300 m with P3 left out of the fit. model_bridge2 gives it, and only
# it, the name 'bridge2'; main and make_vectors both build it with model_of_record.
MODEL_OF_RECORD = {"R_fixed": 300.0, "exclude": ("P3",)}


def model_bridge2(wb, R_fixed=None, exclude=(), profile="workbook"):
    pts = sorted(coordinate_points(wb, 3, exclude))
    s_ref = 1132.6
    d_out = 4.25
    cx, cy, R, lam0, rms = fit_arc(pts, s_ref, d_out, R_fixed)
    s_start, s_end = 1100.0, 1260.0
    lam_s = lam0 + (s_start - s_ref) / R
    start_e, start_n = cx + R * math.cos(lam_s), cy + R * math.sin(lam_s)
    phi_s = lam_s + 0.5 * math.pi            # moving counter-clockwise (left turn)
    if profile == "workbook":
        pvis = profile_from_segments(wb["PROFILE_DATA"])
    else:   # 'three_pvi': the curve's second grade carried to the last typed point (information only)
        pvis = [[970.982, 785.862, None], [1082.982, 791.462, ["sym", 224.0]], [1306.732, 784.75, None]]
    return {
        # the model of section 8.3 is R = 300 m with P3 left out of the fit; every other fit is a named variant
        "name": "bridge2" if (R_fixed == MODEL_OF_RECORD["R_fixed"] and tuple(exclude) == MODEL_OF_RECORD["exclude"]
                              and profile == "workbook") else
                "bridge2_variant_%s_%s%s" % ("R_free" if R_fixed is None else "R%g" % R_fixed,
                                             "without_" + "_".join(exclude) if exclude else "all_points",
                                             "" if profile == "workbook" else "_3pvi"),
        "road_axis": {"start_e": round(start_e, 4), "start_n": round(start_n, 4),
                      "start_heading": round(phi_s, 12), "start_station": s_start,
                      "elements": [["arc", s_end - s_start, round(1.0 / R, 15), round(1.0 / R, 15)]]},
        "bridge_offset": [[s_start, -d_out]],          # right of the alignment (outside of the left curve)
        "profile": pvis,
        "crossfall": [[s_start, -0.0575, 0.0575, 0.0], [s_end, -0.0575, 0.0575, 0.0]],
        "surfacing": 0.06,
        "dx_side_of_workbook": "right",
        "fit": {"method": "least-squares arc through %d typed bridge-axis points%s, bridge axis %.2f m outside, %s"
                          % (len(pts), (" (excluded: %s)" % ", ".join(exclude)) if exclude else "", d_out,
                             "R free" if R_fixed is None else "R fixed at %g m" % R_fixed),
                "s_ref": s_ref, "centre_e": cx, "centre_n": cy, "R_road": R, "lam0": lam0, "rms_m": rms},
    }


def model_of_record(wb):
    """Sample 2's model of record, the fit named 'bridge2': the one its vectors are written from."""
    return model_bridge2(wb, **MODEL_OF_RECORD)


def build(model):
    ra = model["road_axis"]
    els = [G.Element(k, L, a, b) for k, L, a, b in ra["elements"]]
    al = G.Alignment(ra["start_e"], ra["start_n"], ra["start_heading"], ra["start_station"], els)
    law = G.OffsetLaw(model["bridge_offset"])
    prof = G.Profile([(s, z, None if c is None else tuple(c)) for s, z, c in model["profile"]])
    xf = G.Crossfall(model["crossfall"])
    return al, law, prof, xf


def theta_of(model, psi):
    """The workbook's theta (degrees, counter-clockwise from +E toward its +dX side) from the direction psi of the
    model's +dX (left) axis."""
    return math.degrees(psi if model["dx_side_of_workbook"] == "left" else psi - math.pi) % 360.0


def wrap180(a):
    return ((a + 180.0) % 360.0) - 180.0


# ----------------------------------------------------------------------------------------------------------------
# Computation and residuals
# ----------------------------------------------------------------------------------------------------------------

def compute(wb, model):
    al, law, prof, xf = build(model)
    sec = {s["Section"]: s for s in wb["SECTION_DATA"]}
    lvc = {r["Axis"]: r for r in wb["Level_Verification_Calculations"] if r.get("Axis")}
    coords = {c["Axis"]: c for c in wb["COORDINATE_DATA"] if num(c.get(X))}
    out = []
    for ax in wb["AXIS_DATA"]:
        name = ax.get("Axis")
        if not name:
            continue
        if not num(ax.get("Station")):
            raise ValueError("AXIS_DATA: axis '%s' has no number in 'Station': %r" % (name, ax.get("Station")))
        kind = ax.get("Axis Type")
        if kind not in ("Bearing axis", "Fixed axis", "Coordinate axis"):
            raise ValueError("AXIS_DATA: axis '%s' has an unknown 'Axis Type': %r" % (name, kind))
        s = float(ax["Station"])
        e, n, psi, d = G.section_frame(al, law, s)
        theta = theta_of(model, psi)
        z_road, grade = prof.at(s)
        rise = xf.rise(s, d)
        row = {"axis": name, "type": kind, "section": ax.get("Section"), "station": s, "E": e, "N": n,
               "psi": psi, "theta_deg": theta, "z_road": z_road, "grade": grade, "rise_to_bridge_axis": rise}
        if kind in ("Bearing axis", "Fixed axis"):
            # only a support reads its section's depth and bearing height; a missing one would be 0.0 without a word
            section = ax.get("Section")
            if section not in sec:
                raise ValueError("AXIS_DATA: axis '%s' has in 'Section' a section that SECTION_DATA does not hold: %r"
                                 % (name, section))
            depth = section_value(sec[section], name, "Superstructure Depth")
            bearing = 0.0 if kind == "Fixed axis" else section_value(sec[section], name, "Bearing Height")
            # the three cells of the axis row go into the row as the workbook gives them, an int staying an int
            # (make_vectors writes them as they are); one that is no number is refused, not read as 0.0
            cells = {}
            for key, column in (("founding_level", "Foundation Level"), ("foundation_thickness", "Foundation Depth"),
                                ("h_designer", DESIGNER_HEIGHT)):
                if not num(ax.get(column)):
                    raise ValueError("AXIS_DATA: axis '%s' has no number in '%s': %r" % (name, column, ax.get(column)))
                cells[key] = ax[column]
            lc = G.level_comparison(z_road, rise, model["surfacing"], depth, bearing, float(cells["founding_level"]),
                                    float(cells["foundation_thickness"]), float(cells["h_designer"]))
            row.update(lc)
            row.update({"depth": depth, "bearing_height": bearing})
            row.update(cells)
        else:
            row["z_structure"] = z_road + rise - model["surfacing"]
        c = coords.get(name)
        L = lvc.get(name, {})
        typed = {}
        if c:
            typed.update({"E": c[X], "N": c[Y], "theta_deg": c["θ"]})
        for k_new, k_wb in (("z_road", "Alignment Elevation"), ("z_structure", "Structure Elevation"),
                            ("z_pier_top", "Pier Elevation"), ("z_foundation_top", "Top of Foundation Concrete"),
                            ("h_current", "Pier Height (Calculated)"), ("diff_designer_minus_current",
                                                                       "Height Difference (m)")):
            if k_new in row and num(L.get(k_wb)):
                typed[k_new] = L[k_wb]
        row["workbook"] = typed
        row["residual"] = {k: row[k] - v for k, v in typed.items()}
        if "theta_deg" in row["residual"]:
            row["residual"]["theta_deg"] = wrap180(row["residual"]["theta_deg"])
        if "E" in row["residual"]:
            phi = psi - 0.5 * math.pi            # the alignment's heading at s (orthogonal sections)
            de, dn = row["residual"]["E"], row["residual"]["N"]
            row["residual_along_axis"] = de * math.cos(phi) + dn * math.sin(phi)
            row["residual_across_axis_left"] = -de * math.sin(phi) + dn * math.cos(phi)
        out.append(row)
    return out


def typed_skews_deg(rows):
    """{axis: skew in degrees} for the rows of compute() whose typed theta differs from the model's orthogonal
    direction by more than 0.01 degrees: the deviation entered as an explicit skew, in degrees to 5 decimals as the
    report prints them. main reports them; make_vectors gives S1's to its section."""
    return {r["axis"]: round(-r["residual"]["theta_deg"], 5) for r in rows if abs(r["residual"]["theta_deg"]) > 0.01}


def side_disagrees(dx, typed):
    """Whether the side typed for a section point disagrees with the sign of its offset `dx` as the workbook gives
    it (ruling 13: 'N' is the workbook's +dX side); a point with dx = 0 agrees with either side. Any other text is
    refused: read as a side it is not, it would block or pass a section without a word."""
    if typed not in ("N", "S"):
        raise ValueError("the side typed for a section point is %r, not 'N' or 'S'" % (typed,))
    return (dx > 0 and typed == "S") or (dx < 0 and typed == "N")


def section_points(wb, model, axis_name, mode="shear", skew=0.0):
    """Section points of one axis in the new model against the workbook's Points sheet."""
    al, law, prof, xf = build(model)
    ax = next(a for a in wb["AXIS_DATA"] if a["Axis"] == axis_name)
    s = float(ax["Station"])
    props = [p for p in wb["SECTION_PROPERTY"] if p.get("Section") == ax["Section"]]
    side_sign = 1.0 if model["dx_side_of_workbook"] == "left" else -1.0
    book = wb["Points"].get(axis_name, {})
    rows = []
    for p in props:
        dxw, dyw, ns = float(p["ΔX"]), float(p["ΔY"]), p["North-South"]
        dX = side_sign * dxw                   # workbook +dX side -> math frame (+ left)
        # ruling 13: the typed side must agree with the sign of the offset ('N' is the workbook's +dX side);
        # a point with dX = 0 agrees with either side
        disagree = side_disagrees(dxw, ns)
        e, n, z = G.place_point(al, law, prof, xf, s, dX, dyw, skew=skew, surfacing=model["surfacing"], mode=mode)
        b = book.get(p["Point"])
        rows.append({"point": p["Point"], "dX_left": dX, "dY": dyw, "side_typed": ns, "side_disagrees": disagree,
                     "E": e, "N": n, "Z": z,
                     "workbook": b, "dE": None if not b else e - b[0], "dN": None if not b else n - b[1],
                     "dZ": None if not b else z - b[2]})
    return s, rows


def worst_points(pts):
    ok = [p for p in pts if p["dE"] is not None]
    if not ok:
        return None, None
    return (max(math.hypot(p["dE"], p["dN"]) for p in ok), max(abs(p["dZ"]) for p in ok))


# ----------------------------------------------------------------------------------------------------------------
# Report (Markdown tables, pasted into facts-geometry.md section 8)
# ----------------------------------------------------------------------------------------------------------------

def mm(v):
    return "%+.2f" % (v * 1000.0)


def short(axis):
    return axis.split(",")[0]


def report_model(model):
    ra = model["road_axis"]
    print("- fit: %s" % model["fit"]["method"])
    if "R_road" in model["fit"]:
        print("- fitted radius %.4f m (rms of the fit %.1f mm)" % (model["fit"]["R_road"], model["fit"]["rms_m"] * 1000))
    print("- alignment: start E %.4f, N %.4f, heading %.12f rad (azimuth %.6f deg) at station %.3f; elements %s"
          % (ra["start_e"], ra["start_n"], ra["start_heading"], (90.0 - math.degrees(ra["start_heading"])) % 360.0,
             ra["start_station"], ra["elements"]))
    print("- secondary axis offset %s; profile PVIs %s; crossfall rows %s; surfacing %.2f m"
          % (model["bridge_offset"], model["profile"], model["crossfall"], model["surfacing"]))


def report_plan(rows):
    print("| Axis | Type | Station | E | N | θ (deg) | dE (mm) | dN (mm) | along (mm) | across (mm) | dθ (deg) |")
    print("|---|---|---|---|---|---|---|---|---|---|---|")
    for r in rows:
        q = r["residual"]
        print("| %s | %s | %.3f | %.4f | %.4f | %.6f | %s | %s | %s | %s | %+.5f |"
              % (short(r["axis"]), r["type"].replace(" axis", ""), r["station"], r["E"], r["N"], r["theta_deg"],
                 mm(q["E"]), mm(q["N"]), mm(r["residual_along_axis"]), mm(r["residual_across_axis_left"]),
                 q["theta_deg"]))


def report_levels(rows):
    print("| Axis | Station | z alignment | grade | z structure | z pier top | z top of foundation | h current | "
          "h designer | Δh = current − designer | largest residual (mm) |")
    print("|---|---|---|---|---|---|---|---|---|---|---|")
    for r in rows:
        if "h_current" not in r:
            continue
        worst = max(abs(v) for k, v in r["residual"].items() if k not in ("E", "N", "theta_deg"))
        print("| %s | %.3f | %.6f | %+.6f | %.6f | %.6f | %.3f | %.6f | %.3f | %+.6f | %.4f |"
              % (short(r["axis"]), r["station"], r["z_road"], r["grade"], r["z_structure"], r["z_pier_top"],
                 r["z_foundation_top"], r["h_current"], r["h_designer"], r["diff_current_minus_designer"],
                 worst * 1000))


def summary_coordinate_axes(rows):
    ca = [r for r in rows if r["type"] == "Coordinate axis"]
    wp = max(math.hypot(r["residual"]["E"], r["residual"]["N"]) for r in ca)
    wt = max(abs(r["residual"]["theta_deg"]) for r in ca)
    wz = max(max(abs(r["residual"]["z_road"]), abs(r["residual"]["z_structure"])) for r in ca)
    return len(ca), wp, wt, wz


def main(argv=None):
    parser = argparse.ArgumentParser(description="The two samples against their workbooks (facts-geometry.md 8).")
    parser.add_argument("--samples", metavar="DIR", required=True,
                        help="the folder of the two workbooks: %s" % ", ".join(WORKBOOKS))
    parser.add_argument("--json", metavar="OUT", help="also write the models and every row to this JSON file")
    args = parser.parse_args(argv)
    wb1, wb2 = (read_workbook(os.path.join(args.samples, name)) for name in WORKBOOKS)
    m1 = model_bridge1(wb1)
    m2all = model_bridge2(wb2)
    m2free = model_bridge2(wb2, exclude=("P3",))
    m2 = model_of_record(wb2)
    m2_3 = model_bridge2(wb2, profile="three_pvi", **MODEL_OF_RECORD)
    r1 = compute(wb1, m1)
    r2all = compute(wb2, m2all)
    r2free = compute(wb2, m2free)
    r2 = compute(wb2, m2)
    r2_3 = compute(wb2, m2_3)

    print("## SAMPLE 1 (straight alignment, secondary axis 9.425 m left)")
    report_model(m1)
    report_plan([r for r in r1 if r["type"] != "Coordinate axis"])
    n, wp, wt, wz = summary_coordinate_axes(r1)
    print("- %d coordinate axes: worst plan residual %.2f mm, worst |dθ| %.5f deg, worst elevation residual %.4f mm"
          % (n, wp * 1000, wt, wz * 1000))
    report_levels(r1)

    print("\n## SAMPLE 2 (arc R = 300 m left, P3 left out of the fit, secondary axis 4.25 m right/outside)")
    report_model(m2)
    report_plan(r2)
    report_levels(r2)
    print("\n### information: other fits of Sample 2 (worst plan residual over the points used / P3)")
    for label, m, rr in (("R free, all 11 points", m2all, r2all), ("R free, P3 left out", m2free, r2free),
                         ("R = 300, P3 left out (the model)", m2, r2)):
        used = [r for r in rr if r["axis"] != "P3"]
        p3 = next(r for r in rr if r["axis"] == "P3")
        print("- %s: R = %.4f m, rms %.1f mm, worst plan residual without P3 %.1f mm, P3 along %+.1f mm across %+.1f mm"
              % (label, m["fit"]["R_road"], m["fit"]["rms_m"] * 1000,
                 max(math.hypot(r["residual"]["E"], r["residual"]["N"]) for r in used) * 1000,
                 p3["residual_along_axis"] * 1000, p3["residual_across_axis_left"] * 1000))
    w3 = max(abs(r["residual"]["z_road"]) for r in r2_3)
    print("- profile read as three PVIs (the curve's -3 %% carried to the last typed point, 784.75 at 1306.732): "
          "z alignment differs from the workbook by up to %.3f mm (the workbook's straight after the curve has %.10f)"
          % (w3 * 1000, (784.75 - 788.102) / (1306.732 - 1194.982)))

    # skew demonstration: the typed theta deviations entered as explicit skews
    print("\n### information: the typed θ deviations of Sample 2 entered as explicit skews")
    skews_deg = typed_skews_deg(r2)
    for k, v in skews_deg.items():
        print("- %s: skew %+.5f deg" % (k, v))
    skews = {k: math.radians(v) for k, v in skews_deg.items()}       # radians, as the sections are placed with them

    sections = {}
    print("\n### section points (shear), against the workbooks' Points sheets")
    print("| Sample | Axis | Station | Section | Points | Side disagrees (ruling 13) | worst plan (mm) | worst Z (mm) | "
          "with the skew: plan (mm) | with the skew: Z (mm) | rotation instead of shear: plan (mm) | rotation: Z (mm) |")
    print("|---|---|---|---|---|---|---|---|---|---|---|---|")
    for bridge, wb, m in (("1", wb1, m1), ("2", wb2, m2)):
        for axis, pts_book in wb["Points"].items():
            ax = next(a for a in wb["AXIS_DATA"] if a["Axis"] == axis)
            s, pts = section_points(wb, m, axis)
            bad = [p["point"] for p in pts if p["side_disagrees"]]
            wpl, wzz = worst_points([p for p in pts if not p["side_disagrees"]])
            sk = skews.get(axis, 0.0) if bridge == "2" else 0.0
            if sk:
                _, pts_s = section_points(wb, m, axis, skew=sk)
                wpl_s, wzz_s = worst_points(pts_s)
                skew_cols = "%.1f | %.2f" % (wpl_s * 1000, wzz_s * 1000)
            else:
                pts_s = None
                skew_cols = "- | -"
            _, rot = section_points(wb, m, axis, mode="rotate")
            dmax = max(math.hypot(a["E"] - b["E"], a["N"] - b["N"]) for a, b in zip(pts, rot))
            zmax = max(abs(a["Z"] - b["Z"]) for a, b in zip(pts, rot))
            print("| %s | %s | %.3f | %s | %d | %s | %.1f | %.2f | %s | %.1f | %.1f |"
                  % (bridge, short(axis), s, ax["Section"], len(pts), ", ".join(map(str, bad)) or "none", wpl * 1000,
                     wzz * 1000, skew_cols, dmax * 1000, zmax * 1000))
            sections["bridge%s %s" % (bridge, short(axis))] = {"station": s, "section": ax["Section"], "points": pts,
                                                                "skew": sk, "points_with_skew": pts_s, "rotate": rot}
    if args.json:
        with open(args.json, "w", encoding="utf-8", newline="\n") as fh:
            json.dump({"bridge1": {"model": m1, "rows": r1}, "bridge2": {"model": m2, "rows": r2},
                       "bridge2_free_R": {"model": m2free, "rows": r2free},
                       "bridge2_free_R_all_points": {"model": m2all, "rows": r2all},
                       "bridge2_skews_rad": skews, "sections": sections}, fh, indent=1, ensure_ascii=False)
    return 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())
