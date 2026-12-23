"""Vectors diff for #1626: main's pile_schedule.json against this branch's, case by case."""
import json, subprocess, sys
base, label_base, out = sys.argv[1], sys.argv[2], sys.argv[3]
old = json.loads(subprocess.run(['git', 'show', base + ':tests/RebarX.Core.Tests/vectors/pile_schedule.json'],
                                capture_output=True, check=True).stdout.decode('utf-8'))
new = json.load(open('tests/RebarX.Core.Tests/vectors/pile_schedule.json', encoding='utf-8'))
head = subprocess.run(['git', 'rev-parse', '--short=8', 'HEAD'], capture_output=True).stdout.decode().strip()
def leaves(x, p=''):
    if isinstance(x, dict):
        for k, v in x.items(): yield from leaves(v, p + '/' + k)
    elif isinstance(x, list):
        for i, v in enumerate(x): yield from leaves(v, p + '/' + str(i))
    else: yield p, x
def norm(inp):
    """main's CutLengthRounding read as the box: TwentyFiveMm (the default) ticked, OneMm not."""
    inp = json.loads(json.dumps(inp)); p = inp.get('preferences', {})
    if 'cutLengthRounding' in p: p['roundAsCode'] = p.pop('cutLengthRounding') != 'OneMm'
    else: p.setdefault('roundAsCode', True)
    return inp
oc = {c['id']: c for c in old['cases']}; nc = {c['id']: c for c in new['cases']}
lines = ['Vectors diff: main %s (%s, %d cases) against #1626 %s (%s, %d cases)' % (label_base, old['schema'], len(old['cases']), head, new['schema'], len(new['cases'])),
         'Inputs are compared with main\'s CutLengthRounding read as the box: TwentyFiveMm ticked, OneMm not ticked.', '']
added = [i for i in nc if i not in oc]; gone = [i for i in oc if i not in nc]
lines.append('Cases added (%d): %s' % (len(added), ', '.join(added) or 'none'))
lines.append('Cases gone (%d): %s' % (len(gone), ', '.join(gone) or 'none'))
changed_in = [i for i in oc if i in nc and norm(oc[i]['input']) != norm(nc[i]['input'])]
lines.append('Inputs changed beyond the rounding key (%d): %s' % (len(changed_in), ', '.join(changed_in) or 'none'))
same, diff = [], []
for i in oc:
    if i not in nc: continue
    (same if oc[i]['expect'] == nc[i]['expect'] else diff).append(i)
lines.append('Expectations unchanged: %d cases' % len(same))
lines.append('Expectations changed: %d cases' % len(diff)); lines.append('')
for i in diff:
    a, b = dict(leaves(oc[i]['expect'])), dict(leaves(nc[i]['expect']))
    keys = [k for k in sorted(set(a) | set(b)) if a.get(k) != b.get(k)]
    tick = nc[i]['input']['preferences'].get('roundAsCode')
    lines.append('== %s (box %s): %d leaves' % (i, 'ticked' if tick else 'not ticked', len(keys)))
    for k in keys:
        lines.append('   %s: %s -> %s' % (k, json.dumps(a.get(k)), json.dumps(b.get(k))))
open(out, 'w', encoding='utf-8', newline='\n').write('\n'.join(lines) + '\n')
print('\n'.join(lines[:8]))
