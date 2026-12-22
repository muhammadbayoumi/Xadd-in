import json, sys
path = sys.argv[1]
with open(path, encoding='utf-8') as f:
    for n, line in enumerate(f, 1):
        d = json.loads(line)
        secs = d.get('sections') or []
        print(n, d['state'], d['formClient'], '| head=', d.get('heading'), '| made=', d.get('canvasesMadeAfterOpen'),
              '| scroll=', d.get('scrollY'), '| focus=', d.get('focused'), '| export=', d.get('export'))
        print('    pane=', d.get('pane'))
        extra = {k: v for k, v in d.items() if k not in ('state','formClient','heading','canvasesMadeAfterOpen','scrollY','focused','export','pane','sections','sweep','currentBeforeChoice','dpi','body','bodyScrolls','elevationPx','cageShown')}
        if extra: print('    extra=', extra)
        print('    cur=', d.get('currentBeforeChoice'), '->', d.get('currentAfter'), 'elev=', d.get('elevationPx'), 'cage=', d.get('cageShown'), 'nsec=', len(secs))
