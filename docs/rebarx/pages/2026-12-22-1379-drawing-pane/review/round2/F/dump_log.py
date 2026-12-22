"""Dump the #1379 gallery log, one block per state and size (review round 2, reviewer F)."""
import json
import sys

path = sys.argv[1]
with open(path, encoding="utf-8") as f:
    for n, line in enumerate(f, 1):
        line = line.strip()
        if not line:
            continue
        d = json.loads(line, strict=False)
        keys = [k for k in d.keys() if k not in ("sweep", "sections")]
        print(f"#{n} {d.get('state')} {d.get('formClient')} dpi={d.get('dpi')}")
        for k in keys:
            if k in ("state", "formClient", "dpi"):
                continue
            print(f"    {k}: {d[k]!r}")
        for s in d.get("sections", []) or []:
            print(f"    section: {s}")
        sw = d.get("sweep")
        if sw:
            print(f"    sweep.unmeasured: {sw.get('unmeasured')!r}; pairs={len(sw.get('pairs', []))}")
