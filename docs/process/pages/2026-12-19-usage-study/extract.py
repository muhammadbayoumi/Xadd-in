"""Pass 1: read every transcript under ~/.claude/projects touched since 2026-12-10 and write
compact facts to extract.json. Never prints transcript text. Usage counted once per message id.
"""
import json, os, sys, glob, time, re
from multiprocessing import Pool

ROOT = os.path.expanduser("~/.claude/projects")
CUT = time.mktime((2026, 12, 10, 0, 0, 0, 0, 0, 0))
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "extract.json")
CMD_KINDS = [("catchup", re.compile(r"update-branch|merge origin/main|rebase origin/main|pull origin main|merge main\b")),
             ("rerun", re.compile(r"gh run rerun|gh workflow run")),
             ("ciwait", re.compile(r"gh pr checks .*--watch|gh run watch")),
             ("sleep", re.compile(r"(^|[;&| ])sleep \d|Start-Sleep"))]
PRODUCE_BASH = ("git commit", "gh pr create", "run_builder", "git push")


SKIP = ("<system-reminder>", "<task-notification", "<local-command", "<command-", "Caveat:")


RM = re.compile(r"<system-reminder>.*?</system-reminder>|<task-notification>.*?</task-notification>", re.S)


def text_of(c):
    if isinstance(c, str):
        c = [{"type": "text", "text": c}]
    if isinstance(c, list):
        t = " ".join(RM.sub("", x.get("text", "")) for x in c if isinstance(x, dict) and x.get("type") == "text")
        return "" if t.lstrip().startswith(SKIP) else t
    return ""


def result_size(c):
    """chars of text and number of images in a tool_result content."""
    if isinstance(c, str):
        return len(c), 0
    ch = im = 0
    if isinstance(c, list):
        for x in c:
            if not isinstance(x, dict):
                continue
            if x.get("type") == "text":
                ch += len(x.get("text", ""))
            elif x.get("type") == "image":
                im += 1
    return ch, im


def one(path):
    rel = os.path.relpath(path, ROOT).replace("\\", "/")
    parts = rel.split("/")
    proj = parts[0]
    is_sub = "subagents" in parts
    session = parts[1] if is_sub else parts[1][:-6]
    meta = {}
    if is_sub:
        mp = path[:-6] + ".meta.json"
        if os.path.exists(mp):
            try:
                meta = json.load(open(mp, encoding="utf-8"))
            except Exception:
                meta = {}
    msgs = {}
    tool_names = {}
    tool_res = []        # (ts, toolname, chars, images)
    compacts = []        # (ts, trigger, pre)
    first_user = None
    derived = None
    cmds = []
    produce_ts = None
    tool_calls = {}
    for line in open(path, encoding="utf-8", errors="replace"):
        try:
            o = json.loads(line)
        except ValueError:
            continue
        t = o.get("type")
        ts = o.get("timestamp")
        if t == "derived-from":
            for d in (o.get("sessions") or []):
                if isinstance(d, dict):
                    derived = (d.get("via"), d.get("id"))
            continue
        if t == "system" and o.get("subtype") == "compact_boundary":
            cm = o.get("compactMetadata") or {}
            compacts.append((ts, cm.get("trigger"), cm.get("preTokens")))
            continue
        m = o.get("message")
        if not isinstance(m, dict):
            continue
        if t == "user":
            c = m.get("content")
            if first_user is None and not o.get("isMeta") and not o.get("isCompactSummary"):
                tx = text_of(c)
                if tx.strip():
                    first_user = tx[:3000]
            if isinstance(c, list):
                for x in c:
                    if isinstance(x, dict) and x.get("type") == "tool_result":
                        ch, im = result_size(x.get("content"))
                        tool_res.append((ts, tool_names.get(x.get("tool_use_id"), "?"), ch, im))
        elif t == "assistant":
            c = m.get("content")
            if isinstance(c, list):
                for x in c:
                    if isinstance(x, dict) and x.get("type") == "tool_use":
                        nm = x.get("name", "?")
                        tool_names[x.get("id")] = nm
                        tool_calls[nm] = tool_calls.get(nm, 0) + 1
                        inp0 = x.get("input") or {}
                        cmd0 = str(inp0.get("command", "")) if isinstance(inp0, dict) else ""
                        for kn, rx in CMD_KINDS:
                            if cmd0 and rx.search(cmd0):
                                cmds.append((ts, kn))
                        if produce_ts is None:
                            inp = x.get("input") or {}
                            cmd = str(inp.get("command", "")) if isinstance(inp, dict) else ""
                            if nm in ("Edit", "Write", "NotebookEdit", "Agent", "Task") or any(k in cmd for k in PRODUCE_BASH):
                                produce_ts = ts
            u = m.get("usage")
            if not u or not m.get("id"):
                continue
            cc = u.get("cache_creation") or {}
            rec = [ts, m.get("model"), u.get("input_tokens", 0) or 0,
                   cc.get("ephemeral_1h_input_tokens", 0) or 0,
                   cc.get("ephemeral_5m_input_tokens", 0) or 0,
                   u.get("cache_read_input_tokens", 0) or 0,
                   u.get("output_tokens", 0) or 0]
            if not cc and u.get("cache_creation_input_tokens"):
                rec[4] = u["cache_creation_input_tokens"]
            old = msgs.get(m["id"])
            if old is None or rec[6] >= old[6]:
                if old is not None:
                    rec[0] = old[0]
                msgs[m["id"]] = rec
    return {"path": rel, "proj": proj, "session": session, "sub": is_sub,
            "desc": meta.get("description", ""), "agent_type": meta.get("subagentType") or meta.get("agentType"),
            "req_model": meta.get("model"), "first_user": first_user, "produce_ts": produce_ts,
            "msgs": sorted(msgs.values(), key=lambda r: r[0] or ""), "tool_res": tool_res,
            "compacts": compacts, "derived": derived, "cmds": cmds, "tool_calls": tool_calls}


def files():
    for root, d, f in os.walk(ROOT):
        for x in f:
            if x.endswith(".jsonl"):
                p = os.path.join(root, x)
                if os.stat(p).st_mtime >= CUT:
                    yield p


if __name__ == "__main__":
    fl = list(files())
    with Pool(8) as pool:
        res = pool.map(one, fl, chunksize=4)
    json.dump(res, open(OUT, "w", encoding="utf-8"))
    print(len(res), "files;", sum(len(r["msgs"]) for r in res), "messages ->", OUT)
