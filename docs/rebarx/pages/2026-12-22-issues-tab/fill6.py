"""Fills sheet 6's numbers from round 6's capture: its manifests, its logs, costs.py's values and the crop's measure.

    python -I fill6.py <sheet.md> <out.md> <costs.json> <capture e> <capture f> <log e> <log f> <shots.json> <rect px> <row px> <sheet sha words>

Every {{NAME}} in the sheet must be filled, or nothing is written.
"""
import json
import pathlib
import re
import sys


def span(values, unit=' ms'):
    lo, hi = min(values), max(values)
    return ('{:,.1f}'.format(lo) if lo == hi else '{:,.1f} to {:,.1f}'.format(lo, hi)) + unit


def main():
    sheet, out, costs, cap_e, cap_f, log_e, log_f, shots, rect, row, sha = sys.argv[1:12]
    text = pathlib.Path(sheet).read_text(encoding='utf-8')
    v = json.loads(pathlib.Path(costs).read_text(encoding='utf-8'))

    def settled(folder):
        s = json.loads((pathlib.Path(folder) / 'capture.json').read_text(encoding='utf-8'))['scenarios']
        assert all(e['result'] == 'captured' and e['settled'] for e in s), folder + ': a shot not settled'
        return len(s)
    e, f = settled(cap_e), settled(cap_f)
    images = len(json.loads(pathlib.Path(shots).read_text(encoding='utf-8')))
    logs = pathlib.Path(log_e).read_text(encoding='utf-8') + pathlib.Path(log_f).read_text(encoding='utf-8')
    validator = [float(x) for x in re.findall(r'a posted action took ([\d.]+) ms: mbi\.platform\.validation\.Validator', logs)]
    others = re.findall(r'a posted action took [\d.]+ ms: (?!mbi\.platform\.validation\.Validator)(\S+)', logs)
    assert not others, 'a posted action the sheet does not name: %r' % others[:3]
    held = re.findall(r'held longest by ([\d.]+) ms after ([^;\n]+)', logs)
    table = [float(ms) for ms, what in held if what.startswith('message 0xC21E to TableView')]
    reload = [float(x) for x in re.findall(r"the edit service's reload ([\d.]+) ms", logs)]
    keys = [(float(ms), what) for ms, what in held if what.startswith('message 0x0100')]
    if keys:
        enter = ('A key press on the list held the thread {} in {} of the keys walks\' runs: Enter on a row, which goes to its '
                 'place, so the page switches to Piles and its cell is selected (keys-enter). The list\'s own part of it is the '
                 'press; this round doesn\'t time the page\'s switch apart.').format(span([k[0] for k in keys]), len(keys))
    else:
        enter = 'No key press held the thread for 100 ms or more in the keys walks.'
    fills = {
        'BUILD': 'c57bc4af', 'MOCK': 'fbfa68c8', 'SHEETSHA': sha,
        'SHOTS': '{:,}'.format(e + f), 'SHOTS_E': str(e), 'SHOTS_F': str(f), 'IMAGES': str(images),
        'RECT': '{} of the row\'s {} px'.format(rect, row),
        'T_FILL': v['T_FILL'] + ' ms', 'T_TICKS': v['T_TICKS'], 'T_TICK': v['T_TICK'], 'W_TICKS': v['W_TICKS'],
        'N_FILL': v['N_FILL'] + ' ms',
        'COST_TABLE': v['table'], 'COST_SUMMARY': v['summary'],
        'VALIDATOR': span(validator, ''), 'TABLEPOST': span(table, '') if table else 'none',
        'RELOAD': span(reload, ''), 'ENTER': enter,
    }
    for name, value in fills.items():
        text = text.replace('{{' + name + '}}', value)
    left = re.findall(r'\{\{[A-Z0-9_]+\}\}', text)
    assert not left, 'not filled: %r' % left
    pathlib.Path(out).write_text(text, encoding='utf-8')
    for name in ('SHOTS', 'SHOTS_E', 'SHOTS_F', 'IMAGES', 'RECT', 'T_FILL', 'T_TICKS', 'T_TICK', 'W_TICKS', 'N_FILL', 'VALIDATOR',
                 'TABLEPOST', 'RELOAD'):
        print(name, '=', fills[name])
    print('ENTER =', enter)


main()
