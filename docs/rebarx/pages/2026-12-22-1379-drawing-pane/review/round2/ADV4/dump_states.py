"""ADV4: dump chosen states of the O1 A log, whole, one JSON record per line, pretty.

Usage: python -I dump_states.py <log.jsonl> <substring> [<substring> ...]
Prints every record (1-based line number) whose state contains any substring.
"""
import json
import sys

path = sys.argv[1]
wants = sys.argv[2:]
with open(path, encoding="utf-8") as f:
    for n, line in enumerate(f.read().splitlines(), 1):
        d = json.loads(line, strict=False)
        if any(w in d["state"] for w in wants):
            print("#%d" % n, json.dumps(d, ensure_ascii=False, indent=1))
