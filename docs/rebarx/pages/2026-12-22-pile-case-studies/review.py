"""Check each case study's pile types against the clauses read for #1513, from the harness's facts.json.

usage: python review.py <facts.json> <review.json>

Every check names its source and clause, and whether the source makes it a requirement (RQ), a
recommendation (RC) or a permission (PE); EN 1536 marks its own clauses so in its Annex. A value that is
this study's own reading says so in "note". The clauses are paraphrased, never quoted: the repository is
public and the standards are copyrighted.
"""
import json
import math
import re
import sys

EN, ACI, GEC, AASHTO = "EN 1536:2010+A1:2015", "ACI 318M-25", "FHWA GEC 10 (FHWA-NHI-18-024)", "AASHTO LRFD 10th ed. (2024)"
FT = 304.8


def area(d):
    return math.pi * d * d / 4.0


def check(cid, source, clause, nature, rule, limit, value, ok, note=None):
    verdict = "not modelled" if ok is None else ("meets" if ok else "fails")
    out = {"id": cid, "source": source, "clause": clause, "nature": nature, "requirement": rule,
           "limit": limit, "value": value, "verdict": verdict}
    if note:
        out["note"] = note
    return out


def lap_share(t):
    """The largest share of a level's bar lines that lap there (GEC 10 6.5 asks at most half)."""
    spans = []
    for line in t.get("lines") or []:
        bars = sorted(line, key=lambda b: b["from"])
        for a, b in zip(bars, bars[1:]):
            if b["from"] < a["to"]:
                spans.append((b["from"], a["to"]))
    if not spans:
        return None
    worst = 0.0
    for lo, hi in spans:
        mid = (lo + hi) / 2.0
        present = sum(1 for line in t["lines"] if any(b["from"] <= mid <= b["to"] for b in line))
        lapped = sum(1 for s in spans if s[0] <= mid <= s[1])
        if present:
            worst = max(worst, lapped / present)
    return worst


# The RebarX rule that answers a check, where one does.
FLAGGED_BY = {"S-EN-min": "S-01"}


def flagged(case, t, cid):
    rule = FLAGGED_BY.get(cid)
    if rule is None:
        return None
    return any(i["rule"] == rule and (i.get("data") or {}).get("type") == t["mark"] for i in case["issues"])


def checks_of(case, t):
    p = case["preferences"]
    D, cover, cage = t["diameter"], t["cover"], t["cage"]
    Ac = area(D)
    longs, spirals = t["long_zones"], t["spiral_zones"]
    out = []
    if not longs or not spirals:
        return out
    smax = max(z["bar"] for z in longs)
    least = min(longs, key=lambda z: z["count"] * area(z["bar"]))
    As = least["count"] * area(least["bar"])
    ratio = As / Ac
    # Longitudinal steel.
    if Ac <= 0.5e6:
        need, how = 0.005 * Ac, "0.5 % of Ac (Ac up to 0.5 m2)"
    elif Ac <= 1.0e6:
        need, how = 2500.0, "2500 mm2 (Ac 0.5 to 1.0 m2)"
    else:
        need, how = 0.0025 * Ac, "0.25 % of Ac (Ac over 1.0 m2)"
    out.append(check("L-EN", EN, "7.5.2.2, Table 3", "RQ", "least longitudinal steel, unless the design says otherwise",
                     how, "%.0f mm2 (%.2f %%)" % (As, 100 * ratio), As >= need - 1e-6))
    out.append(check("L-ACI", ACI, "13.4.4.1.1(b)", "RQ", "longitudinal steel at least 0.0025 Ag (SDC A/B; strength exception)",
                     "0.25 %", "%.2f %%" % (100 * ratio), ratio >= 0.0025 - 1e-9))
    out.append(check("L-GEC", GEC, "6.3", "RC", "a practical lower bound of 0.5 % of the gross area, full depth",
                     "0.5 %", "%.2f %%" % (100 * ratio), ratio >= 0.005 - 1e-9))
    n = min(z["count"] for z in longs)
    small = min(z["bar"] for z in longs)
    out.append(check("B-EN", EN, "7.5.2.3", "RQ", "at least four bars of 12 mm", "4 bars, 12 mm",
                     "%d bars, %d mm" % (n, small), n >= 4 and small >= 12))
    out.append(check("B-ACI", ACI, "13.4.4.1.1(a), 10.7.3.1(c)", "RQ", "at least six bars enclosed by a spiral",
                     "6 bars", "%d bars" % n, n >= 6))
    # Spacing of the longitudinal bars, from the core's zone results.
    sp_out = max(z["bar"] for z in spirals)
    for z in longs:
        dc = D - 2 * cover - 2 * sp_out - z["bar"]
        cc = math.pi * dc / z["count"]
        core = [r for r in t["zones"] if r["table"] == "LongitudinalZones" and r["from"] == z["from"] and r["to"] == z["to"]]
        clear = core[0]["clear"] if core and core[0]["clear"] is not None else cc - z["bar"]
        span = "%g-%g m" % (z["from"] / 1000.0, z["to"] / 1000.0)
        out.append(check("S-EN-max", EN, "7.5.2.5", "RC", "bar spacing at most 400 mm (" + span + ")", "400 mm c/c",
                         "%.0f mm c/c" % cc, cc <= 400 + 1e-6))
        out.append(check("S-EN-min", EN, "7.5.2.6", "RQ", "clear distance between bars at least 100 mm (" + span + ")",
                         "100 mm", "%.0f mm" % clear, clear >= 100 - 1e-6))
        out.append(check("S-AASHTO", AASHTO, "5.12.9.5.2 (cited by GEC 10 6.3)", "RQ",
                         "clear distance at least the larger of 5 x aggregate and 127 mm (" + span + ")",
                         "127 mm", "%.0f mm" % clear, clear >= 127 - 1e-6,
                         "aggregate size is not in the model; 127 mm governs up to 25 mm aggregate"))
    # Transverse steel: the spiral.
    for z in spirals:
        clear = z["pitch"] - z["bar"]
        span = "%g-%g m" % (z["from"] / 1000.0, z["to"] / 1000.0)
        out.append(check("T-EN-size", EN, "7.5.3.1, Table 4", "RC", "spiral at least 6 mm and a quarter of the largest bar (" + span + ")",
                         "%g mm" % max(6, smax / 4.0), "%d mm" % z["bar"], z["bar"] >= max(6, smax / 4.0) - 1e-9))
        out.append(check("T-ACI-size", ACI, "13.4.4.1.1(e), 25.7.3.2", "RQ", "spiral bar at least 10 mm (" + span + ")",
                         "10 mm", "%d mm" % z["bar"], z["bar"] >= 10))
        out.append(check("T-EN-clear", EN, "7.5.3.2", "RQ", "clear gap between spiral turns at least the bars' clear distance of 7.5.2 (" + span + ")",
                         "100 mm", "%d mm" % clear, clear >= 100))
        out.append(check("T-AASHTO", AASHTO, "5.12.9.5.2; GEC 10 6.4", "RQ", "clear gap between transverse bars at least 127 mm (" + span + ")",
                         "127 mm", "%d mm" % clear, clear >= 127,
                         "GEC 10 6.4 adds that a pitch under 5 in. gives concrete-flow problems"))
    ends = p.get("spiral_end_turns")
    out.append(check("T-ACI-ends", ACI, "25.7.3.4", "RQ", "a spiral is anchored by 1.5 extra turns at each end",
                     "1.5 turns", ends, ends == "OneAndAHalf"))
    lap_sp = p.get("lap_spiral")
    lap_sp = 48 if lap_sp is None else lap_sp
    out.append(check("T-ACI-lap", ACI, "25.7.3.6, Table 25.7.3.6", "RQ", "spiral lap at least the larger of 300 mm and 48 db (uncoated deformed bar)",
                     "48 db", "%g db" % lap_sp, lap_sp >= 48))
    # Cover.
    en_cover = 50 if D <= 600 else 60
    out.append(check("C-EN", EN, "7.7.2", "RQ", "execution cover, unless otherwise agreed", "%d mm" % en_cover, "%g mm" % cover, cover >= en_cover))
    out.append(check("C-ACI", ACI, "Table 20.5.1.3.4", "RQ", "cover of a deep foundation cast against the ground", "75 mm", "%g mm" % cover, cover >= 75))
    g_cover = 75 if D <= 3 * FT else (100 if D < 5 * FT else 150)
    out.append(check("C-GEC", GEC, "6.9 (citing AASHTO)", "RQ", "cover by diameter: 3 in. to 3 ft, 4 in. to 5 ft, 6 in. above",
                     "%d mm" % g_cover, "%g mm" % cover, cover >= g_cover,
                     "3, 4 and 6 in. taken as 75, 100 and 150 mm (the study's metric reading)"))
    # Length and continuity.
    need_len = max(3000.0, 3 * D)
    out.append(check("R-ACI", ACI, "13.4.4.1.1(c)", "RQ", "longitudinal bars from the top for at least 3 m or 3 D",
                     "%.0f mm" % need_len, "%g mm" % cage, cage >= need_len))
    gaps = [lv["gap_below_cage"] for lv in (t.get("levels") or []) if lv.get("gap_below_cage") is not None]
    if gaps:
        row = [r for r in case["inputs"]["types"] if r["mark"] == t["mark"]]
        bottom = row[0].get("bottom_cover") if row else None
        if bottom is None:
            bottom = case["preferences"].get("bottom_cover")
        bottom = 75 if bottom is None else bottom
        g = max(gaps)
        out.append(check("R-GEC", GEC, "6.3", "RC", "longitudinal steel over the full depth",
                         "cage to the toe", "%g mm of shaft below the cage" % g, g <= max(bottom, 75) + 1e-6))
    # Spacers, bracing, laps at one level.
    sp = t.get("spacers") or {}
    lv = sp.get("levels") or []
    gap = max((b - a for a, b in zip(lv, lv[1:])), default=0)
    out.append(check("P-EN-spacers", EN, "8.3.5.1", "RQ", "at least 3 spacers per level, levels at most 3.0 m apart",
                     "3 per level, 3000 mm", "%s per level, %g mm" % (sp.get("per_level"), gap),
                     (sp.get("per_level") or 0) >= 3 and gap <= 3000 + 1e-6,
                     "the model's count; sheet 2 does not print the spacers yet (#1132)"))
    out.append(check("P-GEC-bracing", GEC, "6.10", "RC", "internal bracing for a cage of length to diameter 8 or more",
                     "L/D < 8, or bracing", "L/D %.1f; stiffening rings only" % (cage / D), True if cage / D < 8 else None,
                     "not modelled: RebarX draws stiffening rings (EN 1536 7.5.3.4), not internal bracing"))
    share = lap_share(t)
    if share is not None:
        out.append(check("P-GEC-laps", GEC, "6.5", "RC", "at most half of the splices at one level",
                         "50 %", "%.0f %%" % (100 * share), share <= 0.5 + 1e-9))
    return out


def main():
    facts = json.load(open(sys.argv[1], encoding="utf-8"))
    review = {"sources": [EN, ACI, GEC, AASHTO], "cases": []}
    for case in facts["cases"]:
        types = []
        for t in case["types"]:
            e = t.get("export") or {}
            sheet = e.get("sheet") if isinstance(e.get("sheet"), dict) else None
            found = re.search(r"and (\d+) sections", e.get("refused") or "")
            cuts = (sum(1 for v in sheet["viewports"] if v["id"].startswith("section-")) if sheet
                    else int(found.group(1)) if found else None)
            types.append({"mark": t["mark"], "diameter": t["diameter"], "cage": t["cage"], "cuts": cuts,
                          "exported": e.get("file"), "refused": e.get("refused"),
                          "details_left_out": e.get("details_left_out"),
                          "checks": [dict(k, flagged=flagged(case, t, k["id"]), rule=FLAGGED_BY.get(k["id"]))
                                     for k in checks_of(case, t)]})
        review["cases"].append({"id": case["id"], "title": case["title"], "purpose": case["purpose"],
                                "issues": case["issues"], "types": types})
    with open(sys.argv[2], "w", encoding="utf-8") as fh:
        json.dump(review, fh, indent=1, ensure_ascii=False)
    fails = {}
    for c in review["cases"]:
        for t in c["types"]:
            for k in t["checks"]:
                if k["verdict"] == "fails":
                    fails.setdefault(k["id"], []).append("%s/%s" % (c["id"], t["mark"]))
    for k in sorted(fails):
        print("%-14s %2d  %s" % (k, len(fails[k]), " ".join(fails[k])))


if __name__ == "__main__":
    main()
