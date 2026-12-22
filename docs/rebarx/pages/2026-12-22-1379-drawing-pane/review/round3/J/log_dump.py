import json, sys
path = sys.argv[1]
for i, l in enumerate(open(path, encoding='utf-8')):
    d = json.loads(l)
    secs = d.get('sections') or []
    print(f"#{i+1} {d.get('state')} {d.get('formClient')} heading={d.get('heading')!r}")
    for k in ('currentBeforeChoice','currentAfter','pane','export','canvasesMadeAfterOpen','body','bodyScrolls','scrollY','focused','elevationPx','cageShown'):
        if k in d: print(f"    {k}: {d[k]}")
    for k in d:
        if k not in ('state','formClient','heading','currentBeforeChoice','currentAfter','pane','export','canvasesMadeAfterOpen','dpi','body','bodyScrolls','scrollY','focused','elevationPx','cageShown','sections','sweep'):
            print(f"    {k}: {d[k]}")
    for s in secs:
        print(f"    sec {s.get('name')} cell={s.get('cellPx')} cap={s.get('caption')!r} lines={s.get('captionLines')}" + (f" dots={s.get('dots')} dotDip={s.get('dotDiameterDip')} gap={s.get('leastGapDip')}" if 'dots' in s else ''))
