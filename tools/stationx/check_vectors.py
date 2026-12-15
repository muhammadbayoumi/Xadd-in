"""Re-read every vector file and recompute it from its inputs with sxgeom.py, as the C# test harness does.

Run from the repository root:  python -I tools/stationx/check_vectors.py [--vectors DIR]
DIR defaults to tests/StationX.Core.Tests/vectors, the files the C# tests read. Exit code 0 when every file has its
schema and its rule, every rule its file, every case compares something and every comparison passes; 1 otherwise.
"""
import argparse
import collections
import glob
import json
import math
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import sxgeom as G  # noqa: E402

VECTORS = os.path.normpath(os.path.join(HERE, os.pardir, os.pardir, "tests", "StationX.Core.Tests", "vectors"))
SCHEMA = "stationx-geometry-vectors/1"

KIND = {}
for k in ("E", "N", "Z", "X", "Y", "station", "offset", "p", "k", "T_long", "T_short", "A", "Lh", "T", "arc",
          "s_a", "z_a", "s_e", "z_e", "z", "rise", "crown", "d", "E_B", "N_B", "z_road", "z_structure", "z_pier_top",
          "z_foundation_top", "h_current", "h_designer", "diff_current_minus_designer", "diff_designer_minus_current",
          "rise_to_bridge_axis", "z_ref", "chord"):
    KIND[k] = "length"
for k in ("heading", "psi", "tau", "psi_bridge"):
    KIND[k] = "angle"
for k in ("grade", "qL", "qR"):
    KIND[k] = "grade"
KIND.update({"curvature": "curvature", "theta_deg": "angle_deg", "C": "coefficient", "S": "coefficient"})

# One file's outcome: its cases, the comparisons made, and every failure as text.
Result = collections.namedtuple("Result", "cases comparisons failures")


class Checker:
    def __init__(self):
        self.n = 0
        self.fail = []

    def cmp(self, where, key, actual, expected, tol):
        """A case's tolerance may name a field ("Lh") or a kind ("length"); the field's own wins."""
        kind = KIND.get(key, "length")
        t = tol.get(key) or tol.get(kind) or tol.get("length")
        if "abs" in t:
            ok = abs(actual - expected) <= t["abs"]
        else:
            ok = abs(actual - expected) <= t["rel"] * max(abs(expected), t["floor"])
        self.n += 1
        if not ok:
            self.fail.append("%s %s: actual %.12g expected %.12g (%s)" % (where, key, actual, expected, kind))

    def expect_error(self, where, fn, result=None):
        """result, the case's "error: ..." text, names the one refusal whose message it begins (VectorRunner.cs)."""
        self.n += 1
        try:
            r = fn()
        except ValueError as ex:
            if result is None or ("error: %s" % ex).startswith(result):
                return
            r = ex
        if r is None or (isinstance(r, tuple) and r[0] is None):
            return
        self.fail.append("%s: expected %s, got %r" % (where, result or "an error", r))


def tol_of(doc, case):
    t = dict(doc["tolerances"])
    for k, v in case.get("tolerance", {}).items():
        t[k] = v
    return t


def alignment_from(spec):
    if spec is None:
        raise ValueError("the alignment of alignment.json is missing")
    return G.Alignment(spec["start_E"], spec["start_N"], spec["start_heading"], spec["start_station"],
                       [G.Element(k, L, a, b) for k, L, a, b in spec["elements"]])


def profile_from(spec):
    return G.Profile([(s, z, None if c is None else tuple(c)) for s, z, c in spec])


# ----------------------------------------------------------------------------------------------------------------
# One rule per file. Each rule recomputes one case from its inputs; axis is the alignment of alignment.json.
# ----------------------------------------------------------------------------------------------------------------

def fresnel(ck, case, tol, doc, axis):
    cid, inp, exp = case["id"], case["inputs"], case["expected"]
    c, s = G.fresnel_cs(inp["z"])
    ck.cmp(cid, "C", c, exp["C"], tol)
    ck.cmp(cid, "S", s, exp["S"], tol)


def horizontal_elements(ck, case, tol, doc, axis):
    cid, inp, exp = case["id"], case["inputs"], case["expected"]
    al = G.Alignment(inp["start_E"], inp["start_N"], inp["start_heading"], 0.0,
                     [G.Element(inp["kind"], inp["length"], inp["curvature_start"], inp["curvature_end"])])
    for p in exp["points"]:
        e, n, phi, k = al.point(p["t"])
        for key, val in (("E", e), ("N", n), ("heading", phi), ("curvature", k)):
            ck.cmp("%s t=%g" % (cid, p["t"]), key, val, p[key], tol)
    if "standard_quantities" in exp:
        k1, k2 = inp["curvature_start"], inp["curvature_end"]
        R = abs(1.0 / (k2 if k1 == 0.0 else k1))
        st = G.clothoid_standard(inp["length"], R)
        for key in ("A", "tau", "X", "Y", "p", "k", "T_long", "T_short"):
            ck.cmp(cid, key, st[key], exp["standard_quantities"][key], tol)


def alignment(ck, case, tol, doc, axis):
    cid, inp, exp = case["id"], case["inputs"], case["expected"]
    al = alignment_from(axis)
    if cid == "AL-ELEMENT-ENDS":
        ends, want = al.element_starts(), exp["element_starts_and_end"]
        if len(ends) != len(want):
            ck.fail.append("%s: %d element ends, expected %d" % (cid, len(ends), len(want)))
            return
        for st, e in zip(ends, want):
            for key, val in (("station", st[0]), ("E", st[1]), ("N", st[2]), ("heading", st[3])):
                ck.cmp(cid, key, val, e[key], tol)
    elif cid == "AL-FORWARD":
        for p in exp["points"]:
            e, n, phi, k = al.point(p["station"], p["offset"])
            for key, val in (("E", e), ("N", n), ("heading", phi), ("curvature", k)):
                ck.cmp("%s s=%g v=%g" % (cid, p["station"], p["offset"]), key, val, p[key], tol)
    elif cid == "AL-INVERSE":
        for p in exp["points"]:
            s, v, _ = al.station_offset(p["E"], p["N"])
            if s is None:
                ck.fail.append("%s: no foot for %r" % (cid, p))
                continue
            ck.cmp(cid, "station", s, p["station"], tol)
            ck.cmp(cid, "offset", v, p["offset"], tol)
    elif cid == "AL-INVERSE-OUTSIDE":
        for p in inp["points"]:
            ck.expect_error(cid, lambda p=p: al.station_offset(p["E"], p["N"]))
    else:
        raise ValueError("no rule for this case")


def vertical(ck, case, tol, doc, axis):
    cid, inp, exp = case["id"], case["inputs"], case["expected"]
    if cid == "V-ERR-OUTSIDE":
        ref = next(c for c in doc["cases"] if c["id"] == inp["pvis"])
        pr = profile_from(ref["inputs"]["pvis"])
        for s in inp["stations"]:
            ck.expect_error(cid, lambda s=s: pr.at(s))
    elif cid.startswith("V-ERR-"):
        ck.expect_error(cid, lambda: profile_from(inp["pvis"]), exp["result"])
    elif case["source"] == "analytic":
        pr = profile_from(inp["pvis"])
        for p in exp["points"]:
            z, g = pr.at(p["station"])
            ck.cmp("%s s=%g" % (cid, p["station"]), "z", z, p["z"], tol)
            if "grade" in p:
                ck.cmp("%s s=%g" % (cid, p["station"]), "grade", g, p["grade"], tol)
        for c in exp.get("circular_curves", []):
            i = [q[0] for q in inp["pvis"]].index(c["pvi_station"])     # the circle as the profile gives it
            gg = G.circular_vc_geometry(pr.p[i][0], pr.p[i][1], pr.g[i - 1], pr.g[i], pr.p[i][2][1])
            for key in ("T", "s_a", "z_a", "s_e", "z_e", "Lh", "arc"):
                ck.cmp(cid, key, gg[key], c[key], tol)
    else:
        # a published circular curve: its horizontal length from R and the two grades
        a1, a2 = math.atan(inp["g1"]), math.atan(inp["g2"])
        lh = inp["R"] * abs(math.sin(a2) - math.sin(a1))
        ck.cmp(cid, "Lh", lh, exp["Lh"], tol)


def crossfall(ck, case, tol, doc, axis):
    cid, inp, exp = case["id"], case["inputs"], case["expected"]
    rows = inp["rows"]
    if isinstance(rows, str):       # a case may name another case's rows by its id
        rows = next(c for c in doc["cases"] if c["id"] == rows)["inputs"]["rows"]
    xf = G.Crossfall(rows)
    if cid == "XF-TABLE":
        for p in exp["points"]:
            ql, qr, c = xf.at(p["station"])
            w = "%s s=%g v=%g" % (cid, p["station"], p["offset"])
            ck.cmp(w, "qL", ql, p["qL"], tol)
            ck.cmp(w, "qR", qr, p["qR"], tol)
            ck.cmp(w, "crown", c, p["crown"], tol)
            ck.cmp(w, "rise", xf.rise(p["station"], p["offset"]), p["rise"], tol)
    else:
        for s in inp["stations"]:
            ck.expect_error(cid, lambda s=s: xf.at(s))


def section_placement(ck, case, tol, doc, axis):
    cid, inp, exp = case["id"], case["inputs"], case["expected"]
    al = alignment_from(axis)
    law = G.OffsetLaw(inp["bridge_offset"])
    pr = profile_from(inp["profile"])
    xf = G.Crossfall(inp["crossfall"])
    e_b, n_b, psi, d = G.section_frame(al, law, inp["station"], inp["skew"])
    for key, val in (("E_B", e_b), ("N_B", n_b), ("psi", psi), ("d", d)):
        ck.cmp(cid, key, val, exp[key], tol)
    _, _, _, _, _, psi_b = G.bridge_axis_point(al, law, inp["station"])
    ck.cmp(cid, "psi_bridge", psi_b, exp["psi_bridge"], tol)
    z_ref = pr.at(inp["station"])[0] + xf.rise(inp["station"], d) - inp["surfacing"]
    ck.cmp(cid, "z_ref", z_ref, exp["z_ref"], tol)
    for p in exp["points"]:
        e, n, z = G.place_point(al, law, pr, xf, inp["station"], p["dX"], p["dY"], skew=inp["skew"],
                                surfacing=inp["surfacing"], mode=inp["mode"])
        for key, val in (("E", e), ("N", n), ("Z", z)):
            ck.cmp("%s dX=%g dY=%g" % (cid, p["dX"], p["dY"]), key, val, p[key], tol)


def level_comparison(ck, case, tol, doc, axis):
    cid, inp, exp = case["id"], case["inputs"], case["expected"]
    r = G.level_comparison(inp["z_road"], inp["rise_to_bridge_axis"], inp["surfacing"], inp["depth"],
                           inp["bearing_height"], inp["founding_level"], inp["foundation_thickness"], inp["h_designer"])
    for key, val in exp.items():
        ck.cmp(cid, key, r[key], val, tol)


def published_clothoids(ck, case, tol, doc, axis):
    """Each published example by what its inputs hold (facts-geometry.md 7.1, 7.2 and 7.3)."""
    cid, inp, exp = case["id"], case["inputs"], case["expected"]
    if "line_start_BP_EN" in inp:
        # 7.1: a clothoid out of a straight into an arc; the start direction is the straight's, from two points
        spiral, curve = inp["spiral"], inp["curve"]
        if (spiral["radiusStart"], spiral["rot"], spiral["spiType"], curve["rot"]) != ("INF", "ccw", "clothoid", "ccw"):
            raise ValueError("the case no longer describes a left clothoid out of a straight")
        length, radius, rc = spiral["length"], spiral["radiusEnd"], curve["radius"]
        bp, ka = inp["line_start_BP_EN"], inp["spiral_start_KA_EN"]
        phi0 = math.atan2(ka[1] - bp[1], ka[0] - bp[0])
        al = G.Alignment(ka[0], ka[1], phi0, 0.0, [G.clothoid(length, math.inf, radius)])
        e, n, phi1, _ = al.point(length)
        st = G.clothoid_standard(length, radius)
        pi = (ka[0] + st["T_long"] * math.cos(phi0), ka[1] + st["T_long"] * math.sin(phi0))
        cen = (e - rc * math.sin(phi1), n + rc * math.cos(phi1))
        for key, val, ref in (("E", e, exp["spiral_end_KE_EN"][0]), ("N", n, exp["spiral_end_KE_EN"][1]),
                              ("E", pi[0], exp["spiral_PI_EN"][0]), ("N", pi[1], exp["spiral_PI_EN"][1]),
                              ("E", cen[0], exp["curve_centre_EN"][0]), ("N", cen[1], exp["curve_centre_EN"][1])):
            ck.cmp(cid, key, val, ref, tol)
    elif "csv_radius_start" in inp:
        # 7.2: one segment computed from its published start, against the next segment's published start;
        # the dataset's radius is positive to the right and 0 means infinite
        k1 = 0.0 if inp["csv_radius_start"] == 0 else -1.0 / inp["csv_radius_start"]
        k2 = 0.0 if inp["csv_radius_end"] == 0 else -1.0 / inp["csv_radius_end"]
        kind = {"LINE": "line", "CIRCULARARC": "arc", "CLOTHOID": "clothoid"}[inp["type"]]
        al = G.Alignment(inp["start_E"], inp["start_N"], inp["start_heading"], 0.0,
                         [G.Element(kind, inp["length"], k1, k2)])
        e, n, phi, _ = al.point(inp["length"])
        for key, val in (("E", e), ("N", n), ("heading", phi)):
            ck.cmp(cid, key, val, exp[key], tol)
    elif "D_deg" in inp:
        # 7.3: the standard quantities in US survey feet, with the exact arc definition R = 18000 / (pi D)
        st = G.clothoid_standard(inp["Ls"], 18000 / (math.pi * inp["D_deg"]))
        for key in ("k", "chord", "X", "Y", "p"):
            ck.cmp(cid, key, st[key], exp[key], tol)
    else:
        raise ValueError("no rule for this case")


def sample_bridge(ck, case, tol, doc, axis):
    cid, inp, exp = case["id"], case["inputs"], case["expected"]
    m = doc["model"]
    ra = m["road_axis"]
    al = G.Alignment(ra["start_e"], ra["start_n"], ra["start_heading"], ra["start_station"],
                     [G.Element(k, L, a, b) for k, L, a, b in ra["elements"]])
    law = G.OffsetLaw(m["bridge_offset"])
    pr = profile_from(m["profile"])
    xf = G.Crossfall(m["crossfall"])
    if "points" in inp:
        pts = inp["points"]
        for p in pts:
            # a side the rule does not know is a failure of its own: the rule does not read it as the other side, 'S'
            if p["side_typed_in_workbook"] not in ("N", "S"):
                ck.fail.append("%s: point %s has %r typed as its side in the workbook, neither 'N' nor 'S'"
                               % (cid, p["point"], p["side_typed_in_workbook"]))
        bad = [p["point"] for p in pts if p["side_typed_in_workbook"] in ("N", "S")
               and (p["dX_left"] != 0 and ((p["dX_left"] > 0) != (
                   (p["side_typed_in_workbook"] == "N") == (m["dx_side_of_workbook"] == "left"))))]
        if "result" in exp:
            ck.n += 1
            want = [int(t) for t in re.search(r"\[([0-9, ]+)\]", exp["result"]).group(1).split(",")]
            if bad != want:
                ck.fail.append("%s: expected a section blocked at %s, the side rule found %s" % (cid, want, bad))
        else:
            if bad:
                ck.fail.append("%s: unexpected side disagreement %s" % (cid, bad))
            for p, q in zip(pts, exp["points"]):
                e, n, z = G.place_point(al, law, pr, xf, inp["station"], p["dX_left"], p["dY"],
                                        skew=inp.get("skew", 0.0), surfacing=m["surfacing"])
                for key, val in (("E", e), ("N", n), ("Z", z)):
                    ck.cmp("%s pt %s" % (cid, p["point"]), key, val, q[key], tol)
        return
    s = inp["station"]
    e, n, psi, d = G.section_frame(al, law, s)
    theta = math.degrees(psi if m["dx_side_of_workbook"] == "left" else psi - math.pi) % 360.0
    z_road, grade = pr.at(s)
    rz = xf.rise(s, d)
    got = {"E": e, "N": n, "psi": psi, "theta_deg": theta, "z_road": z_road, "grade": grade,
           "rise_to_bridge_axis": rz, "z_structure": z_road + rz - m["surfacing"]}
    if "depth" in inp:
        got.update(G.level_comparison(z_road, rz, m["surfacing"], inp["depth"], inp["bearing_height"],
                                      inp["founding_level"], inp["foundation_thickness"], inp["h_designer"]))
    for key, val in exp.items():
        ck.cmp(cid, key, got[key], val, tol)


RULES = {
    "alignment.json": alignment,
    "crossfall.json": crossfall,
    "fresnel.json": fresnel,
    "horizontal_elements.json": horizontal_elements,
    "level_comparison.json": level_comparison,
    "published_clothoids.json": published_clothoids,
    "sample_bridge1.json": sample_bridge,
    "sample_bridge2.json": sample_bridge,
    "section_placement.json": section_placement,
    "vertical.json": vertical,
}


def check(folder):
    """{file name: Result} for every vector file in folder and every file a rule expects there."""
    docs, results = {}, {}
    for path in sorted(glob.glob(os.path.join(folder, "*.json"))):
        name = os.path.basename(path)
        try:
            with open(path, encoding="utf-8") as fh:
                docs[name] = json.load(fh)
        except ValueError as ex:
            results[name] = Result(0, 0, ["the file is not valid JSON: %s" % ex])
    axis = docs["alignment.json"]["cases"][0]["inputs"]["alignment"] if "alignment.json" in docs else None
    for name in sorted(set(docs) | set(RULES)):
        if name in results:
            continue
        if name not in docs:
            results[name] = Result(0, 0, ["the file is missing"])
            continue
        doc = docs[name]
        if doc.get("schema") != SCHEMA:     # the C# harness reads no other (VectorTheories.cs)
            results[name] = Result(len(doc.get("cases", [])), 0, ["the schema is %r, not %r" % (doc.get("schema"),
                                                                                                SCHEMA)])
            continue
        rule = RULES.get(name)
        if rule is None:
            results[name] = Result(len(doc.get("cases", [])), 0, ["no rule checks this file"])
            continue
        ck = Checker()
        for case in doc["cases"]:
            n, f = ck.n, len(ck.fail)
            try:
                rule(ck, case, tol_of(doc, case), doc, axis)
            except Exception as ex:     # a case its rule cannot read is a failure of that case, not the end of the check
                ck.fail.append("%s: cannot be checked: %s: %s" % (case.get("id"), type(ex).__name__, ex))
            if (ck.n, len(ck.fail)) == (n, f):
                ck.fail.append("%s: compared nothing" % case.get("id"))
        results[name] = Result(len(doc["cases"]), ck.n, ck.fail)
    return results


def report(results):
    """Print one line per file, the first 40 failures and the total; True when nothing failed."""
    failures = []
    for name, r in sorted(results.items()):
        print("%-28s %3d cases %5d comparisons, %d failures" % (name, r.cases, r.comparisons, len(r.failures)))
        failures += r.failures
    for f in failures[:40]:
        print("   FAIL", f)
    print("TOTAL %d cases, %d comparisons, %d failures" % (sum(r.cases for r in results.values()),
                                                         sum(r.comparisons for r in results.values()), len(failures)))
    return not failures


def main(argv=None):
    parser = argparse.ArgumentParser(description="Recompute every StationX vector file with sxgeom.py.")
    parser.add_argument("--vectors", default=VECTORS, help="folder of the vector files (default: %(default)s)")
    args = parser.parse_args(argv)
    return 0 if report(check(args.vectors)) else 1


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())
