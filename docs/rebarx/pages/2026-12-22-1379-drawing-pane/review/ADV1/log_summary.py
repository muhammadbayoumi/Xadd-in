import json, sys
path = sys.argv[1]
for i, line in enumerate(open(path, encoding='utf-8')):
    line = line.strip()
    if not line: continue
    d = json.loads(line, strict=False)
    secs = d.get('sections') or []
    cells = sorted(set(tuple(s.get('cellPx', [])) for s in secs))
    dots = [(s.get('dots'), s.get('dotDiameterDip'), s.get('leastGapDip')) for s in secs if 'dots' in s]
    print(i+1, d.get('state'), 'client', d.get('formClient'), 'dpi', d.get('dpi'), 'body', d.get('body'), 'scrolls', d.get('bodyScrolls'),
          'elev', d.get('elevationPx'), 'cage', d.get('cageShown'), 'cells', cells, 'heading', d.get('heading'))
    if dots: print('    dots', dots)
    other = {k: v for k, v in d.items() if k not in ('state','formClient','dpi','body','bodyScrolls','elevationPx','cageShown','sections','sweep','heading','currentBeforeChoice','currentAfter')}
    if other: print('    other', json.dumps(other, ensure_ascii=False)[:400])
    caps = sorted(set((s.get('caption'), s.get('captionLines')) for s in secs))
    if caps: print('    caps', caps)
