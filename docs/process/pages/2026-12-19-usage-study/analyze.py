"""Pass 2: every number the page shows, into results.json."""
from common import *
from collections import defaultdict
import statistics as st

F = load()
START = ts("2026-12-11T21:00:00Z")
WEEK = (ts("2026-12-11T23:00:00Z"), ts("2026-12-18T23:00:00Z"))


def fam(proj):
    p = proj.lower()
    if LAB.lower() and LAB.lower() in p:
        return "lab"
    if "xadd-in" in p:
        return "xaddin"
    if "oxygen" in p:
        return "oxygen"
    return "skills/other"


# ---------- sessions (top-level) and their subagents ----------
sess = {}
for f in F:
    key = f["proj"] + "/" + f["session"]
    s = sess.setdefault(key, {"proj": f["proj"], "fam": fam(f["proj"]), "main": None, "subs": []})
    if f["sub"]:
        s["subs"].append(f)
    else:
        s["main"] = f

R = {"periods": {}, "days": {}, "gates": [], "sessions": [], "week": {}}

# ---------- days (owner day 21:00Z) ----------
days = defaultdict(lambda: defaultdict(float))
for key, s in sess.items():
    for f in ([s["main"]] if s["main"] else []) + s["subs"]:
        rev = f["sub"] and bool(REVIEW_RX.search(f["desc"] or ""))
        for r in f["msgs"]:
            t = ts(r[0])
            if not t or t < START:
                continue
            x = days[day_label(day_of(t))]
            e = ite(r)
            x["ite"] += e; x["ite_" + s["fam"]] += e
            x["read"] += r[5] * .1; x["cw"] += r[3] * 2 + r[4] * 1.25; x["out"] += r[6] * 5
            x["calls"] += 1
            if f["sub"]:
                x["sub"] += e
                if rev:
                    x["rev"] += e
            else:
                x["mctx"] += ctx(r); x["mcalls"] += 1
                if ctx(r) > 200e3:
                    x["ite_over200k"] += e
                if ctx(r) > 300e3:
                    x["ite_over300k"] += e
        for c in f["compacts"]:
            t = ts(c[0])
            if t and t >= START:
                days[day_label(day_of(t))]["compacts"] += 1
merged = [json.loads(l) for l in open(os.path.join(HERE, "merged.jsonl"))]
for m in merged:
    t = ts(m["at"])
    if t >= START:
        days[day_label(day_of(t))]["prs_" + ("lab" if m["repo"] == LAB else "built")] += 1
for k, x in days.items():
    x["mctx_avg"] = x["mctx"] / max(1, x["mcalls"])
R["days"] = {k: dict(v) for k, v in sorted(days.items())}

# ---------- gate rounds: clusters of review subagents per parent session ----------
for key, s in sess.items():
    revs = [f for f in s["subs"] if REVIEW_RX.search(f["desc"] or "") and f["msgs"]]
    revs.sort(key=lambda f: f["msgs"][0][0])
    cl = []
    for f in revs:
        t0 = ts(f["msgs"][0][0])
        if cl and (t0 - cl[-1]["t0"]).total_seconds() < 20 * 60:
            cl[-1]["agents"].append(f)
        else:
            cl.append({"t0": t0, "agents": [f]})
    for c in cl:
        if c["t0"] < START:
            continue
        a = c["agents"]
        e = sum(ite(r) for f in a for r in f["msgs"])
        peak = [max(ctx(r) for r in f["msgs"]) for f in a]
        models = sorted({(r[1] or "?").replace("claude-", "") for f in a for r in f["msgs"]})
        R["gates"].append({"t": c["t0"].isoformat(), "period": period_of(c["t0"]), "session": key, "fam": s["fam"],
                           "n": len(a), "ite": e, "per_agent": e / len(a), "peak_ctx_med": st.median(peak),
                           "calls_med": st.median(len(f["msgs"]) for f in a), "models": models,
                           "out": sum(r[6] for f in a for r in f["msgs"]),
                           "descs": [f["desc"][:60] for f in a]})

# ---------- sessions ----------
HANDOVER_RX = re.compile(r"hand-?over|handed over|hand over|successor|takes over|continue from|Background \(from the session", re.I)
for key, s in sess.items():
    m = s["main"]
    if not m or not m["msgs"]:
        continue
    t0 = ts(m["msgs"][0][0])
    if t0 < START:
        continue
    allm = m["msgs"] + [r for f in s["subs"] for r in f["msgs"]]
    fu = m["first_user"] or ""
    pts = ts(m["produce_ts"]) if m["produce_ts"] else None
    pre = [r for r in m["msgs"] if pts and ts(r[0]) and ts(r[0]) < pts]
    tr = defaultdict(float)
    imgs = 0
    for (t, name, ch, im) in m["tool_res"]:
        tr[name] += ch / 4 + im * 1600
        imgs += im
    cw_main = sum(r[3] + r[4] for r in m["msgs"]) + sum(r[2] for r in m["msgs"])
    R["sessions"].append({
        "key": key, "fam": s["fam"], "track": track_of(fu), "start": t0.isoformat(), "period": period_of(t0),
        "end": m["msgs"][-1][0], "calls": len(m["msgs"]), "peak_ctx": max(ctx(r) for r in m["msgs"]),
        "last_ctx": ctx(m["msgs"][-1]), "ite_main": sum(ite(r) for r in m["msgs"]),
        "ite_subs": sum(ite(r) for f in s["subs"] for r in f["msgs"]), "n_subs": len(s["subs"]),
        "compacts": len(m["compacts"]), "handover_start": bool(HANDOVER_RX.search(fu[:1500])),
        "spawned": bool(m.get("derived") and m["derived"][0] == "launch"), "parent": (m.get("derived") or [None, None])[1],
        "warm_ite": sum(ite(r) for r in pre), "warm_ctx": ctx(pre[-1]) if pre else None, "warm_calls": len(pre),
        "produced": bool(pts), "tool_tok": dict(tr), "tool_tok_total": sum(tr.values()), "images": imgs,
        "fresh_in": cw_main, "tool_calls": m["tool_calls"],
    })

# ---------- periods ----------
for name, a, b in PERIODS:
    A, B = ts(a), ts(b)
    hours = (min(B, ts("2026-12-19T09:00:00Z")) - A).total_seconds() / 3600
    tot = defaultdict(float)
    for key, s in sess.items():
        for f in ([s["main"]] if s["main"] else []) + s["subs"]:
            for r in f["msgs"]:
                t = ts(r[0])
                if t and A <= t < B:
                    tot["ite"] += ite(r)
                    tot["ite_" + s["fam"]] += ite(r)
                    tot["read"] += r[5] * .1
                    if f["sub"] and REVIEW_RX.search(f["desc"] or ""):
                        tot["rev"] += ite(r)
                    if not f["sub"]:
                        tot["mctx"] += ctx(r); tot["mcalls"] += 1
    prs = sum(1 for m in merged if m["repo"] != LAB and A <= ts(m["at"]) < B)
    g = [x for x in R["gates"] if x["period"] == name]
    ss = [x for x in R["sessions"] if x["period"] == name]
    built = tot["ite"] - tot["ite_lab"]
    R["periods"][name] = {
        "hours": hours, "ite": tot["ite"], "ite_per_h": tot["ite"] / hours, "ite_built": built,
        "prs": prs, "ite_per_pr": built / prs if prs else None, "read_share": tot["read"] / tot["ite"],
        "rev_share": tot["rev"] / tot["ite"], "main_ctx_avg": tot["mctx"] / max(1, tot["mcalls"]),
        "gates": len(g), "gate_ite_med": st.median([x["ite"] for x in g]) if g else None,
        "gate_n_med": st.median([x["n"] for x in g]) if g else None,
        "gate_agent_ite_med": st.median([x["per_agent"] for x in g]) if g else None,
        "gate_peak_med": st.median([x["peak_ctx_med"] for x in g]) if g else None,
        "sessions": len(ss), "sess_ite_med": st.median([x["ite_main"] + x["ite_subs"] for x in ss]) if ss else None,
        "sess_peak_med": st.median([x["peak_ctx"] for x in ss]) if ss else None,
        "warm_ite_med": st.median([x["warm_ite"] for x in ss if x["spawned"] and x["produced"]] or [0]),
        "warm_ctx_med": st.median([x["warm_ctx"] for x in ss if x["spawned"] and x["produced"] and x["warm_ctx"]] or [0]),
        "spawned": sum(1 for x in ss if x["spawned"]),
        "tool_share": sum(x["tool_tok_total"] for x in ss) / max(1, sum(x["fresh_in"] for x in ss)),
    }

json.dump(R, open(os.path.join(HERE, "results.json"), "w", encoding="utf-8"), indent=1, default=str)

for k, v in R["periods"].items():
    print(k)
    for kk, vv in v.items():
        print(f"   {kk:20} {vv:,.3f}" if isinstance(vv, float) else f"   {kk:20} {vv}")
