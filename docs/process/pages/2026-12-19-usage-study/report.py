"""Pass 3: the extra measures (needs analyze.py's results.json). Writes measures.json and prints."""
from common import *
from collections import defaultdict, Counter
import statistics as st

F = load()
R = json.load(open(os.path.join(HERE, "results.json"), encoding="utf-8"))
S = R["sessions"]
G = R["gates"]
by_path = {f["proj"] + "/" + f["session"]: f for f in F if not f["sub"]}
M = {}
PN = [p[0] for p in PERIODS]
med = lambda xs: st.median(xs) if xs else None

# --- floor (first call) and warm-up reading for launched sessions
warm = defaultdict(list)
warm_tools = defaultdict(Counter)
for s in S:
    if not (s["spawned"] and s["produced"] and s["period"]):
        continue
    f = by_path[s["key"]]
    floor = ctx(f["msgs"][0])
    pts = ts(f["produce_ts"])
    for (t, name, ch, im) in f["tool_res"]:
        if t and ts(t) < pts:
            warm_tools[s["period"]][name] += ch / 4 + im * 1600
    warm[s["period"]].append((floor, s["warm_ctx"] or floor, s["warm_ite"], s["warm_calls"]))
M["warm"] = {p: {"n": len(v), "floor_med": med([x[0] for x in v]), "warm_ctx_med": med([x[1] for x in v]),
                 "read_before_work_med": med([x[1] - x[0] for x in v]), "warm_ite_med": med([x[2] for x in v]),
                 "warm_calls_med": med([x[3] for x in v]),
                 "tools": dict(warm_tools[p].most_common(6))} for p, v in warm.items()}

# --- gates
M["gates"] = {}
for p in PN:
    g = [x for x in G if x["period"] == p]
    if not g:
        continue
    M["gates"][p] = {"rounds": len(g), "ite_med": med([x["ite"] for x in g]), "ite_sum": sum(x["ite"] for x in g),
                     "n_mean": sum(x["n"] for x in g) / len(g), "n_dist": dict(Counter(min(x["n"], 6) for x in g)),
                     "agent_med": med([x["per_agent"] for x in g]), "peak_med": med([x["peak_ctx_med"] for x in g]),
                     "calls_med": med([x["calls_med"] for x in g]),
                     "big_rounds": sum(1 for x in g if x["n"] >= 4),
                     "ite_big_med": med([x["ite"] for x in g if x["n"] >= 4])}

# --- context bands per period (main sessions), cold restarts
band = defaultdict(lambda: defaultdict(float))
for f in F:
    if f["sub"]:
        continue
    prev = None
    for r in f["msgs"]:
        t = ts(r[0])
        p = period_of(t) if t else None
        if not p:
            prev = t
            continue
        c = ctx(r); e = ite(r)
        b = "<100k" if c < 100e3 else "100-200k" if c < 200e3 else "200-300k" if c < 300e3 else ">300k"
        band[p][b] += e
        band[p]["all"] += e
        band[p]["calls_" + b] += 1
        # cold: most of the context written fresh after a gap > 1h (cache gone)
        if prev and (t - prev).total_seconds() > 3600 and (r[3] + r[4]) > 0.6 * c and c > 50e3:
            band[p]["cold"] += e
            band[p]["cold_n"] += 1
        prev = t
M["bands"] = {p: dict(v) for p, v in band.items()}

# --- compactions per period and their size
cmp_ = defaultdict(list)
for f in F:
    for c in f["compacts"]:
        t = ts(c[0])
        p = period_of(t) if t else None
        if p:
            cmp_[p].append(c[2] or 0)
M["compacts"] = {p: {"n": len(v), "pre_med": med(v), "auto": None} for p, v in cmp_.items()}

# --- command kinds (CI chase) per period, per merged PR
ck = defaultdict(Counter)
for f in F:
    for (t, k) in f.get("cmds", []):
        p = period_of(ts(t)) if t else None
        if p:
            ck[p][k] += 1
M["cmds"] = {p: dict(v) for p, v in ck.items()}
for p in M["cmds"]:
    prs = R["periods"][p]["prs"]
    M["cmds"][p]["per_pr"] = {k: v / prs for k, v in ck[p].items()}

# --- tool output in context (main sessions) by tool, per period
tt = defaultdict(Counter)
fresh = defaultdict(float)
for s in S:
    if s["period"]:
        for k, v in s["tool_tok"].items():
            tt[s["period"]][k] += v
        fresh[s["period"]] += s["fresh_in"]
M["tools"] = {p: {"share_of_fresh": sum(v.values()) / fresh[p], "top": {k: round(x / fresh[p], 4) for k, x in v.most_common(8)},
                  "images": sum(s["images"] for s in S if s["period"] == p)} for p, v in tt.items()}

# --- tracks: launched sessions per track per period
tr = defaultdict(lambda: defaultdict(list))
for s in S:
    if s["period"] and s["fam"] != "lab":
        tr[s["track"]][s["period"]].append(s)
M["tracks"] = {}
for k, v in tr.items():
    M["tracks"][k] = {p: {"sessions": len(x), "launched": sum(1 for s in x if s["spawned"]),
                          "peak_med": med([s["peak_ctx"] for s in x]),
                          "ite": sum(s["ite_main"] + s["ite_subs"] for s in x)} for p, x in v.items()}

# --- the week to 2026-12-18 23:00Z: drivers
A, B = ts("2026-12-11T23:00:00Z"), ts("2026-12-18T23:00:00Z")
wk = defaultdict(float)
per_sess = defaultdict(float)
per_track = defaultdict(float)
def trk(f):
    t = track_of(f["first_user"])
    if t == "other":
        p = f["proj"].lower()
        for n, rx in [("canvas", "drawing|canvas"), ("stationx", "stationx"), ("window", "window|claude-like"), ("rebarx", "rebar|pile"), ("shell", "shell|platform")]:
            if re.search(rx, p):
                return n
        if p.endswith("desktop-claude"):
            return "skills/coordinator (Desktop\\Claude)"
    return t


key_track = {k: trk(f) for k, f in by_path.items()}
info = {}
for k, f in by_path.items():
    if f["msgs"]:
        info[k] = {"start": f["msgs"][0][0][:10], "peak": max(ctx(r) for r in f["msgs"]), "compacts": len(f["compacts"]), "calls": len(f["msgs"])}
d18 = defaultdict(float)
for f in F:
    key = f["proj"] + "/" + f["session"]
    rv = f["sub"] and REVIEW_RX.search(f["desc"] or "")
    for r in f["msgs"]:
        t = ts(r[0])
        if not t or not (A <= t < B):
            continue
        e = ite(r)
        wk["all"] += e
        wk["day_" + day_label(day_of(t))] += e
        wk["read"] += r[5] * .1; wk["cw"] += r[3] * 2 + r[4] * 1.25; wk["out"] += r[6] * 5
        if f["sub"]:
            wk["sub"] += e
            wk["rev" if rv else "sub_other"] += e
        else:
            c = ctx(r)
            wk["main"] += e
            wk["main_over200k"] += e if c > 200e3 else 0
            wk["main_over300k"] += e if c > 300e3 else 0
        per_sess[key] += e
        if day_label(day_of(t)) == "12-18":
            d18[key] += e
        per_track[key_track.get(key, "older/unknown")] += e
        if "opus" not in (r[1] or ""):
            wk["nonopus"] += e
M["week"] = dict(wk)
M["week_tracks"] = dict(sorted(per_track.items(), key=lambda x: -x[1]))
top = sorted(per_sess.items(), key=lambda x: -x[1])[:12]
M["week_top_sessions"] = [dict(key=k[-50:], ite=v, track=key_track.get(k), **info.get(k, {})) for k, v in top]
M["d18_top"] = [dict(key=k[-50:], ite=v, track=key_track.get(k), **info.get(k, {})) for k, v in sorted(d18.items(), key=lambda x: -x[1])[:10]]
M["d18_total"] = sum(d18.values())
M["week_older_sessions"] = sum(v for k, v in per_sess.items() if info.get(k, {}).get("start", "9") < "2026-12-12")

json.dump(M, open(os.path.join(HERE, "measures.json"), "w", encoding="utf-8"), indent=1, default=str)
print(json.dumps(M, indent=1, default=lambda x: round(x) if isinstance(x, float) else str(x))[:20000])
