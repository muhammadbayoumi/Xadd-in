import re, sys
lines = open(sys.argv[1], encoding='cp1252', errors='replace').read().splitlines()
rows = []; st = cur = hd = pane = None
for l in lines:
    m = re.match(r'#(\d+) (\S+) ', l)
    if m:
        if st: rows.append((st, cur, hd, pane))
        st = m.group(2); cur = hd = pane = None
    m = re.match(r"\s+currentAfter: '(.*)'", l)
    if m: cur = m.group(1)
    m = re.match(r"\s+heading: '(.*)'", l)
    if m: hd = m.group(1)
    m = re.match(r"\s+pane: '(followed=\S*) (shown=\S*) (blank=\S*)", l)
    if m: pane = ' '.join(m.groups())
if st: rows.append((st, cur, hd, pane))
seen = set()
for r in rows:
    if r[0] in seen: continue
    seen.add(r[0]); print(r)
