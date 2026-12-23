"""Fills sheet 7's numbers from round 7's capture: its manifests, its logs, costs.py's values, the crop's measure and the
bars' contrast. Round 6's slips are gone: no value carries its own " ms" where the sheet follows it with "ms", and the
crop's words don't repeat "of the row" (round 6, A optional 5 and B optional 8).

    python -I fill7.py <template.md> <out.md> <costs.json> <capture e> <capture f> <log e> <log f> <shots.json> <rect px>
                       <row px> <bars.json> <sheet sha words> <sheets folder>

Every {{NAME}} in the sheet must be filled, or nothing is written. The rows that stand are read from every round's sheet
by full_sheet.py, with this sheet applied last.
"""
import json
import pathlib
import re
import sys
import tempfile

sys.dont_write_bytecode = True   # no __pycache__ beside the scripts
sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
import full_sheet  # noqa: E402  (the merge of the rounds' sheets)


def span(values, unit=''):
    lo, hi = min(values), max(values)
    return ('{:,.1f}'.format(lo) if lo == hi else '{:,.1f} to {:,.1f}'.format(lo, hi)) + unit


PARTS = re.compile(r"the press's parts: the type's switch ([\d.]+) ms, the page (\S+) opened in ([\d.]+) ms, the cell selected in ([\d.]+) ms")
ALL = re.compile(r'the press on (\S+) took ([\d.]+) ms in all')
HELD = re.compile(r"held longest by ([\d.]+) ms after the scenario's settle check")


def presses(lines):
    """The press table's rows, from Clay light's log, each state named by where it stands in the gallery's order."""
    parts = []
    for i, line in enumerate(lines):
        m = PARTS.search(line)
        if m:
            nxt = lines[i + 1] if i + 1 < len(lines) else ''
            after = lines[i + 2] if i + 2 < len(lines) else ''
            a = ALL.search(nxt)
            held = HELD.search(after) if a else None
            parts.append(dict(switch=float(m[1]), page=m[2], opened=float(m[3]), cell=float(m[4]),
                              rule=a[1] if a else None, all=float(a[2]) if a else None, held=float(held[1]) if held else None,
                              key='Enter' if 'after Enter' in nxt else 'Space' if 'after Space' in nxt else None))
    groups = [
        ('A press on the page already open (press)', parts[0:2], lambda p: p['page'] == 'pile-types' and p['rule'] is None),
        ('The same, with the pane expanded (press-expanded)', parts[2:4], lambda p: p['page'] == 'pile-types' and p['rule'] is None),
        ("V-04 after P3's type is deleted: Cage's first opening, three tables (note-hidden-real)",
         [p for p in parts if p['page'] == 'cage'][0:2], lambda p: p['rule'] == 'V-04'),
        ("V-04 with every type deleted: Cage's first opening, the Pile types table alone (cage-note)",
         [p for p in parts if p['page'] == 'cage'][2:4], lambda p: p['rule'] == 'V-04'),
        ("A row that names no key: Piles' first opening (press-keyless)", [p for p in parts if p['rule'] == 'table.missing-key'],
         lambda p: p['page'] == 'piles'),
        ("Enter or Space on a row: Piles' first opening (keys-enter, keys-space)", [p for p in parts if p['key']],
         lambda p: p['page'] == 'piles'),
    ]
    counted = sum(len(g[1]) for g in groups)
    assert counted == len(parts), 'a press the table does not place: %d of %d' % (counted, len(parts))
    rows = ['| State | The pile type\'s switch | The page\'s opening | The cell\'s selection | The press in all | The thread held '
            '100 ms or more |', '|---|---|---|---|---|---|']
    rest = []
    for words, group, test in groups:
        assert len(group) in (2, 4) and all(test(p) for p in group), words
        whole = [p['all'] for p in group if p['all'] is not None]
        held = [p['held'] for p in group if p['held'] is not None]
        rest += [p['all'] - p['switch'] - p['opened'] - p['cell'] for p in group if p['all'] is not None]
        rows.append('| {} | {} ms | {} ms | {} ms | {} | {} |'.format(
            words, span([p['switch'] for p in group]), span([p['opened'] for p in group]), span([p['cell'] for p in group]),
            span(whole, ' ms') if whole else 'not timed in all', span(held, ' ms') if held else 'no'))
    cage = groups[2][1]
    share = '{:,.1f} of the press\'s {:,.1f} ms at 1100 × 640, and {:,.1f} of {:,.1f} ms at 600 × 400'.format(
        cage[0]['opened'], cage[0]['all'], cage[1]['opened'], cage[1]['all'])
    keys = [p['opened'] for p in groups[5][1]]
    return '\n'.join(rows), share, span(rest, ' ms'), keys


def rebinds(lines):
    """Each Rebind with the hold it made, and by the findings it marked: the run before the edit (costs.py's states)."""
    before = {305: 307, 1005: 1007, 10: 1007, 1007: 10}   # many-edit, thousand-edit, thousand-cut, thousand-grow
    by, pairs, last = {307: [], 1007: [], 10: []}, [], None
    for i, line in enumerate(lines):
        m = re.search(r'TableEdits\.Rebind took ([\d.]+) ms', line)
        if m:
            last = float(m[1])
            for later in lines[i + 1:i + 6]:
                a = re.search(r'after the change: .*; rows: (\d+)$', later)
                if a:
                    if int(a[1]) in before:
                        by[before[int(a[1])]].append(last)
                    break
        h = re.search(r'held longest by ([\d.]+) ms after message 0xC21E to TableView', line)
        if h:
            assert last is not None and abs(float(h[1]) - last) < 1.0, 'a TableView hold with no rebind of its length: ' + line
            pairs.append('{:,.1f} against {:,.1f} ms'.format(last, float(h[1])))
    assert len(by[1007]) == 4 and len(by[307]) == 2 and len(by[10]) == 2, by
    return '; '.join(pairs), span(by[1007]), span(by[307]), span(by[10])


def main():
    (template, out, costs, cap_e, cap_f, log_e, log_f, shots, rect, row, bars, sha, folder) = sys.argv[1:14]
    text = pathlib.Path(template).read_text(encoding='utf-8')
    v = json.loads(pathlib.Path(costs).read_text(encoding='utf-8'))

    def settled(cap):
        s = json.loads((pathlib.Path(cap) / 'capture.json').read_text(encoding='utf-8'))['scenarios']
        assert all(e['result'] == 'captured' and e['settled'] for e in s), cap + ': a shot not settled'
        return len(s)
    e, f = settled(cap_e), settled(cap_f)
    images = len(json.loads(pathlib.Path(shots).read_text(encoding='utf-8')))
    e_lines = pathlib.Path(log_e).read_text(encoding='utf-8').splitlines()
    logs = '\n'.join(e_lines) + '\n' + pathlib.Path(log_f).read_text(encoding='utf-8')
    edits = [(float(a), float(b)) for a, b in re.findall(r"the edit took ([\d.]+) ms in the store, and the edit service's reload ([\d.]+) ms", logs)]
    keys_held = re.findall(r'held longest by ([\d.]+) ms after message 0x0100', logs)
    press_table, share, rest, keys = presses(e_lines)
    pairs, long_, mid, few = rebinds(e_lines)
    if keys_held:
        enter = 'A key press held the thread {} in the keys walks.'.format(span([float(k) for k in keys_held], ' ms'))
    else:
        enter = ('No key press held the thread for 100 ms or more in the keys walks. Enter and Space on a row open Piles for '
                 'the first time, in {} (the press, above).').format(span(keys, ' ms'))
    b = json.loads(pathlib.Path(bars).read_text(encoding='utf-8'))
    bars_table = '\n'.join(['| Look | The bars on the background | At full colour | At the lightest point |', '|---|---|---|---|'] + [
        '| {look} | {bars} on {back} | {full:.2f}:1 | {lightest}, {at_lightest:.2f}:1 |'.format(**r) for r in b])
    fills = {
        'BUILD': '81cbc734', 'MOCK': '6c9da473', 'SHEETSHA': sha,
        'SHOTS': '{:,}'.format(e + f), 'SHOTS_E': str(e), 'SHOTS_F': str(f), 'IMAGES': str(images),
        'RECT': '{} of the row\'s {} px'.format(rect, row),
        'T_FILL': v['T_FILL'], 'T_TICKS': v['T_TICKS'], 'T_TICK': v['T_TICK'], 'W_TICKS': v['W_TICKS'], 'W_ROWS': v['W_ROWS'],
        'N_FILL': v['N_FILL'], 'COST_TABLE': v['table'], 'COST_SUMMARY': v['summary'],
        'VALIDATOR': v['VALIDATOR'], 'TABLEPOST': v['TABLEPOST'],
        'REBIND_PAIRS': pairs, 'REBIND_LONG': long_, 'REBIND_MID': mid, 'REBIND_FEW': few,
        'EDIT_RELOAD': span([a + b for a, b in edits]), 'RELOAD': span([b for _, b in edits]), 'ENTER': enter,
        'PRESS_TABLE': press_table, 'PRESS_SHARE': share, 'PRESS_REST': rest, 'BARS_TABLE': bars_table,
    }
    for name, value in fills.items():
        text = text.replace('{{' + name + '}}', value)
    # The rows that stand: every round's sheet, with this one applied last.
    with tempfile.TemporaryDirectory() as tmp:
        draft = pathlib.Path(tmp) / 'sheet-r7.md'
        draft.write_text(text.replace('{{STANDING}}', ''), encoding='utf-8')
        order, current, origin, marked, notes = full_sheet.merged(pathlib.Path(folder), [str(draft)])
    rounds = {}
    for key in order:
        if origin[key] != 'this round':
            rounds.setdefault(origin[key], []).append(key)
    standing = ['These rows stand as before:'] + ['- **As in {}** ({}): {}.'.format(
        label.split(', ')[0], label.split(', ')[1], ', '.join(keys[:-1]) + ' and ' + keys[-1] if len(keys) > 1 else keys[0])
        for label, keys in sorted(rounds.items(), key=lambda kv: int(kv[0].split()[1].rstrip(',')))]
    text = text.replace('{{STANDING}}', '\n'.join(standing))
    left = re.findall(r'\{\{[A-Z0-9_]+\}\}', text)
    assert not left, 'not filled: %r' % left
    assert ' ms ms' not in text and 'of the row of the row' not in text, 'a doubled unit or phrase'
    pathlib.Path(out).write_text(text, encoding='utf-8')
    for name in ('SHOTS', 'SHOTS_E', 'SHOTS_F', 'IMAGES', 'RECT', 'T_FILL', 'T_TICKS', 'T_TICK', 'W_TICKS', 'W_ROWS', 'N_FILL',
                 'VALIDATOR', 'TABLEPOST', 'REBIND_PAIRS', 'REBIND_LONG', 'REBIND_MID', 'REBIND_FEW', 'EDIT_RELOAD', 'RELOAD',
                 'PRESS_SHARE', 'PRESS_REST'):
        print(name, '=', fills[name])
    print('ENTER =', enter)
    print('\n'.join(standing))
    for key in order:
        if key in notes:
            print(key, notes[key])


main()
