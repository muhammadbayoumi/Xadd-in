import json, sys
path = sys.argv[1]
with open(path, encoding='utf-8') as f:
    lines = [json.loads(l, strict=False) for l in f if l.strip()]
for d in lines:
    st = d['state']
    size = '1100' if d['formClient'][0] == 1650 else '600'
    secs = d.get('sections') or []
    print(f"{st:45s} {size:4s} before={d.get('currentBeforeChoice')!s:6s} after={d.get('currentAfter')!s:8s} head={d.get('heading')!r:40s} made={d.get('canvasesMadeAfterOpen')} body={d.get('body')} elev={d.get('elevationPx')} cage={d.get('cageShown')} nsec={len(secs)}")
    print('     pane:', d.get('pane'))
