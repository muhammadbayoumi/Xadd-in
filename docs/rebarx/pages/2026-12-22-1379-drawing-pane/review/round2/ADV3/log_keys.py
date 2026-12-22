import json, sys
path = sys.argv[1]
with open(path, encoding='utf-8') as f:
    lines = [json.loads(l, strict=False) for l in f if l.strip()]
print(len(lines))
print(sorted(lines[0].keys()))
for k, v in lines[0].items():
    s = json.dumps(v)
    print(k, ':', s[:300])
