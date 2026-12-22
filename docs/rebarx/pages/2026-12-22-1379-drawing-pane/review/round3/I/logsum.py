import json, sys

path = sys.argv[1]
for line in open(path, encoding="utf-8"):
    line = line.strip()
    if not line:
        continue
    d = json.loads(line)
    keys = [k for k in d.keys() if k not in ("sweep", "sections")]
    out = {k: d[k] for k in keys}
    secs = d.get("sections")
    if secs is not None:
        out["sections"] = [
            {k: s.get(k) for k in ("name", "cellPx", "caption", "captionLines", "words", "failed") if k in s}
            for s in secs
        ]
    print(json.dumps(out, ensure_ascii=False))
    print()
