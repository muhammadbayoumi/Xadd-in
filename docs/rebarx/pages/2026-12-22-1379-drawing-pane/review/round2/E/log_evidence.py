# E-M1 and the floor: read the gallery's log (one JSON line per state and size) and print what the findings cite.
import json, collections
LOG = '../../../tmp-final4/mbix-1379-o1a.jsonl'
lines = [json.loads(l, strict=False) for l in open(LOG, encoding='utf-8')]
by = collections.defaultdict(list)
for d in lines: by[d['state']].append(d)
print('== the open: pane state, the row before any choice, canvases made after the open (first size)')
for s in ['clay-light-o1a-types-p1', 'clay-light-o1a-types-star-keep', 'clay-light-o1a-types-star-blank']:
    d = by[s][0]
    print(s, '| before', d['currentBeforeChoice'], '| pane:', d['pane'])
print('== keep vs blank, the same flow: canvasesMadeAfterOpen (1100x640, 600x400)')
for flow in ['piles-notype', 'piles-type-renamed', 'cleared', 'types-star']:
    k = [d['canvasesMadeAfterOpen'] for d in by['clay-light-o1a-' + flow + '-keep']]
    b = [d['canvasesMadeAfterOpen'] for d in by['clay-light-o1a-' + flow + '-blank']]
    print(flow, 'keep', k, 'blank', b)
print('== the elevation box in every O1 A line: (width, height) px -> count')
c = collections.Counter(tuple(d['elevationPx']) for d in lines if d.get('elevationPx') and 'today' not in d['state'])
print(dict(c), 'floor 404 DIP at 144 DPI =', 404 * 144 // 96, 'px')
print('== today vs O1 A canvas width at each size (px)')
for s in ['clay-light-today', 'clay-light-o1a-types-p1']:
    print(s, [(d['body'], d['elevationPx']) for d in by[s]])
print('== Section A in view before any scroll, types-p1 1100x640 (px): body 760 - (pad 24 + elevation 606 + gap 24) =', 760 - (24 + 606 + 24), 'of 360')
