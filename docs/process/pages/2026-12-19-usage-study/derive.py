"""Pass 4: the page's numbers, from results.json, measures.json and merged.jsonl, into data.json.
data.json holds aggregates only: no session id, path or transcript text."""
from common import *
import statistics as st

R = json.load(open(os.path.join(HERE, "results.json"), encoding="utf-8"))
M = json.load(open(os.path.join(HERE, "measures.json"), encoding="utf-8"))
merged = [json.loads(l) for l in open(os.path.join(HERE, "merged.jsonl"))]
PN = [p[0] for p in PERIODS]
P = R["periods"]
D = {"periods": [], "change_points": [{"at": a, "what": w} for a, w in CHANGES]}

for name, a, b in PERIODS:
    p = P[name]
    g = M["gates"].get(name, {})
    big = [x for x in R["gates"] if x["period"] == name and x["n"] >= 4]
    bands = M["bands"][name]
    wm = M["warm"].get(name, {})
    lines = [m["add"] + m["del"] for m in merged if m["repo"] != LAB and ts(a) <= ts(m["at"]) < ts(b)]
    launched = sum(1 for s in R["sessions"] if s["period"] == name and s["spawned"])
    comp = M["compacts"].get(name, {"n": 0, "pre_med": None})
    cm = M["cmds"].get(name, {})
    D["periods"].append({
        "name": name, "from": a, "to": b, "hours": round(p["hours"], 1),
        "ite_m": round(p["ite"] / 1e6, 1), "ite_per_h_m": round(p["ite_per_h"] / 1e6, 2),
        "prs": p["prs"], "ite_per_pr_m": round(p["ite_per_pr"] / 1e6, 2),
        "pr_lines_med": round(st.median(lines)) if lines else None,
        "read_pct": round(100 * p["read_share"], 1), "rev_pct": round(100 * p["rev_share"], 1),
        "main_ctx_k": round(p["main_ctx_avg"] / 1e3),
        "reviewer_m": round(st.median([x["per_agent"] for x in big]) / 1e6, 2) if big else None,
        "reviewer_all_m": round(g["agent_med"] / 1e6, 2) if g else None,
        "reviewer_peak_k": round(g["peak_med"] / 1e3) if g else None,
        "big_rounds": len(big), "big_round_mean_m": round(sum(x["ite"] for x in big) / len(big) / 1e6, 2) if big else None,
        "agent_p90_m": round(sorted(y for x in R["gates"] if x["period"] == name for y in [x["per_agent"]])[int(0.9 * (len([1 for x in R["gates"] if x["period"] == name]) - 1))] / 1e6, 2) if g else None,
        "agent_max_m": round(max(x["per_agent"] for x in R["gates"] if x["period"] == name) / 1e6, 2) if g else None,
        "rounds": g.get("rounds", 0), "gates_per_pr": round(g.get("rounds", 0) / p["prs"], 2),
        "six_rounds": g.get("n_dist", {}).get("6", 0),
        "compacts": comp["n"], "compacts_per_h": round(comp["n"] / p["hours"], 2),
        "compact_pre_k": round(comp["pre_med"] / 1e3) if comp["pre_med"] else None,
        "launched": launched, "launched_per_h": round(launched / p["hours"], 2),
        "sess_peak_k": round(p["sess_peak_med"] / 1e3),
        "floor_k": round(wm["floor_med"] / 1e3) if wm else None,
        "warm_read_k": round(wm["read_before_work_med"] / 1e3) if wm else None,
        "warm_m": round(wm["warm_ite_med"] / 1e6, 2) if wm else None,
        "tool_pct": round(100 * M["tools"][name]["share_of_fresh"], 1),
        "bash_pct": round(100 * M["tools"][name]["top"].get("Bash", 0), 1),
        "images": M["tools"][name]["images"],
        "catchup_per_pr": round(cm.get("catchup", 0) / p["prs"], 2),
        "ciwait_per_pr": round(cm.get("ciwait", 0) / p["prs"], 2),
        "sleep": cm.get("sleep", 0),
        "over300_pct": round(100 * bands[">300k"] / bands["all"], 1),
        "over200_pct": round(100 * (bands[">300k"] + bands["200-300k"]) / bands["all"], 1),
        "call_k": {b: round(bands[b] / bands["calls_" + b] / 1e3, 1) for b in ["<100k", "100-200k", "200-300k", ">300k"]},
        "calls": {b: int(bands["calls_" + b]) for b in ["<100k", "100-200k", "200-300k", ">300k"]},
        "main_m": round(bands["all"] / 1e6, 1),
        "cold_pct": round(100 * bands["cold"] / bands["all"], 1),
    })

w = M["week"]
D["week"] = {"ite_m": round(w["all"] / 1e6), "days": {k[4:]: round(v / 1e6) for k, v in sorted(w.items()) if k.startswith("day_")},
             "read_pct": round(100 * w["read"] / w["all"], 1), "rev_pct": round(100 * w["rev"] / w["all"], 1),
             "over200_pct": round(100 * w["main_over200k"] / w["all"], 1), "over300_pct": round(100 * w["main_over300k"] / w["all"], 1),
             "older_m": round(M["week_older_sessions"] / 1e6), "older_pct": round(100 * M["week_older_sessions"] / w["all"], 1),
             "tracks_m": {k: round(v / 1e6) for k, v in M["week_tracks"].items() if v > 20e6},
             "d18_top_peak_k": round(st.median([s["peak"] for s in M["d18_top"]]) / 1e3),
             "d18_top_n": len(M["d18_top"]), "d18_top_m": round(sum(s["ite"] for s in M["d18_top"]) / 1e6)}
days = w
first3 = sum(v for k, v in w.items() if k in ("day_12-12", "day_12-13", "day_12-14"))
D["week"]["first3_m"] = round(first3 / 1e6)
D["week"]["first3_pct"] = round(100 * first3 / w["all"], 1)
mid = [w["day_12-15"], w["day_12-16"], w["day_12-17"]]
D["week"]["mid_avg_m"] = round(sum(mid) / 3 / 1e6)
D["week"]["mid_week_pct"] = round(100 * 7 * sum(mid) / 3 / w["all"])

# --- the savings the options are priced at (P4 = the week now running under today's rules)
p4 = [x for x in D["periods"] if x["name"].startswith("P4")][0]
p3 = [x for x in D["periods"] if x["name"].startswith("P3")][0]
ck, cn = p4["call_k"], p4["calls"]
p4_total = P[PN[4]]["ite"] / 1e6
# A1: stop at 300k: calls past 300k cost what a 200-300k call costs
a1 = cn[">300k"] * (ck[">300k"] - ck["200-300k"]) / 1e3
# A2: line at 200k: calls past 200k cost what a 100-200k call costs, less one extra warm-up per session that passed 200k
over200_sessions = sum(1 for s in R["sessions"] if s["period"] == PN[4] and s["peak_ctx"] > 200e3)
a2_gross = (cn[">300k"] * (ck[">300k"] - ck["100-200k"]) + cn["200-300k"] * (ck["200-300k"] - ck["100-200k"])) / 1e3
a2 = a2_gross - over200_sessions * p4["warm_m"]
# B: half the Bash output out of context: Bash share of fresh input x (cache writes + reads) share of spend
cw_read = (P[PN[4]]["read_share"]) + 0.22
b = 0.5 * (p4["bash_pct"] / 100) * cw_read * p4_total
# C: two Opus reviewers on small PRs: -46% of a gate (#145) on the rounds of PRs under 300 lines (share of PRs)
small = sum(1 for m in merged if m["repo"] != LAB and ts(PERIODS[4][1]) <= ts(m["at"]) and m["add"] + m["del"] < 300)
small_share = small / p4["prs"]
c = 0.46 * (p4["rev_pct"] / 100) * p4_total * small_share
# D: idle wake-ups (cold restarts) avoided
d = p4["cold_pct"] / 100 * p4["main_m"]
breakeven300 = p4["warm_m"] * 1e3 / (ck[">300k"] - ck["200-300k"])
breakeven_low = p4["warm_m"] * 1e3 / (ck[">300k"] - ck["100-200k"])
D["save"] = {"p4_total_m": round(p4_total, 1),
             "a1_m": round(a1, 1), "a1_pct": round(100 * a1 / p4_total, 1),
             "a2_m": round(a2, 1), "a2_pct": round(100 * a2 / p4_total, 1), "a2_extra_sessions": over200_sessions,
             "b_m": round(b, 1), "b_pct": round(100 * b / p4_total, 1),
             "c_m": round(c, 1), "c_pct": round(100 * c / p4_total, 1), "small_prs": small, "small_pct": round(100 * small_share),
             "d_m": round(d, 1), "d_pct": round(100 * d / p4_total, 1),
             "breakeven_calls": round(breakeven_low), "breakeven300_calls": round(breakeven300)}
json.dump(D, open(os.path.join(HERE, "data.json"), "w", encoding="utf-8"), indent=1)
print(json.dumps(D["save"], indent=1)); print(json.dumps(D["week"], indent=1))
for x in D["periods"]:
    print({k: v for k, v in x.items() if k not in ("from", "to")})
