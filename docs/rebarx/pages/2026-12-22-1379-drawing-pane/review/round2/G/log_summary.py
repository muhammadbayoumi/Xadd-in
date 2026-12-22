import json, sys
path = sys.argv[1]
with open(path, encoding='utf-8') as f:
    lines = [l for l in f.read().split('\n') if l.strip()]
print("lines:", len(lines))
for l in lines:
    d = json.loads(l, strict=False)
    st = d.get('state')
    fc = d.get('formClient')
    secs = d.get('sections') or []
    s0 = secs[0] if secs else {}
    print(f"{st:45s} client={fc} before={d.get('currentBeforeChoice')!r} after={d.get('currentAfter')!r} heading={d.get('heading')!r}")
    print(f"    body={d.get('body')} scrolls={d.get('bodyScrolls')} elev={d.get('elevationPx')} cage={d.get('cageShown')} made={d.get('canvasesMadeAfterOpen')} nsec={len(secs)}")
    for s in secs:
        print(f"      sec {s.get('name')!r} cell={s.get('cellPx')} dots={s.get('dots')} dia={s.get('dotDiameterDip')} gap={s.get('leastGapDip')} lines={s.get('captionLines')} cap={s.get('caption')!r}")
    print(f"    pane={d.get('pane')!r}")
