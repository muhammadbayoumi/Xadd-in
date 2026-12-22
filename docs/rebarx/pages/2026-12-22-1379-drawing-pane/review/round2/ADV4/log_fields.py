"""ADV4: one line per log record: state, size, current row before and after, D2's heading, the pane's follow state,
canvases made after the open, and each section's caption.

Usage: python -I log_fields.py <log.jsonl>
"""
import json
import sys

with open(sys.argv[1], encoding="utf-8") as f:
    for n, line in enumerate(f.read().splitlines(), 1):
        d = json.loads(line, strict=False)
        caps = " | ".join(s.get("caption", "").replace("\n", " / ") for s in d.get("sections") or [])
        print("#%d %s %s before=%s after=%s heading=%r made=%s\n    pane: %s\n    captions: %s"
              % (n, d["state"], d["formClient"], d.get("currentBeforeChoice"), d.get("currentAfter"), d.get("heading"),
                 d.get("canvasesMadeAfterOpen"), d.get("pane"), caps))
