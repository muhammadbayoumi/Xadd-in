"""Fills sheet 9's numbers from round 9's capture: its manifests, its logs, costs.py's values (the reruns in their cells and
the cold opens apart), the crop's measure, the bars' and the lines' contrast (the build's own rule), the fixes broken on
purpose in two runs, CI's counts and three more runs of the 1,007-row states. It fills the owner's draft's figures from the
same values, and writes the filled draft beside the sheet.

    python -I fill9.py <template.md> <out.md> <costs.json> <capture e> <capture f> <log e> <log f> <shots.json> <rect px>
                       <row px> <bars.json> <colours.json> <mutants.out> <mutants-b.out> <ci.txt> <sheets folder>
                       <draft.md> <filled draft.md> <rerun capture> ...

Each rerun capture's log is the folder's name with .log. Every {{NAME}} in the sheet must be filled, or nothing is
written. The rows that stand are read from every round's sheet by full_sheet.py, with this sheet applied last.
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


def lum(hex_colour):
    def lin(c):
        c = c / 255.0
        return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4
    r, g, b = (int(hex_colour[i:i + 2], 16) for i in (1, 3, 5))
    return 0.2126 * lin(r) + 0.7152 * lin(g) + 0.0722 * lin(b)


def ratio(a, b):
    hi, lo = max(lum(a), lum(b)), min(lum(a), lum(b))
    return (hi + 0.05) / (lo + 0.05)


def fmt(x):
    """Two decimals, or three, cut and not rounded, where two would carry the ratio over a line it misses: 4.4989 reads
    4.498, not 4.50."""
    two = '{:.2f}'.format(x)
    if any(x < line <= float(two) for line in (3.0, 4.5, 7.0)):
        return '{:.3f}'.format(int(x * 1000) / 1000.0)
    return two


PARTS = re.compile(r"the press's parts: the type's switch ([\d.]+) ms, the page (\S+) opened in ([\d.]+) ms, the cell selected in ([\d.]+) ms")
ALL = re.compile(r'the press on (\S+) took ([\d.]+) ms in all')
HELD = re.compile(r"held longest by ([\d.]+) ms after the scenario's settle check")


def parts_of(lines):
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
    return parts


def presses(e_lines, f_lines):
    """The press table's rows. Clay light's log holds every state; the other packs' log holds press and press-expanded,
    four presses a pack in that order, each at 1100 x 640 then 600 x 400 (round 7, review B optional 2)."""
    parts, others = parts_of(e_lines), parts_of(f_lines)
    assert len(others) % 4 == 0 and others, 'the other packs\' presses are not four a pack: %d' % len(others)
    packs = len(others) // 4
    press_f = [p for k in range(packs) for p in others[4 * k:4 * k + 2]]
    expanded_f = [p for k in range(packs) for p in others[4 * k + 2:4 * k + 4]]
    groups = [
        ('A press on the page already open (press), every pack', parts[0:2] + press_f,
         lambda p: p['page'] == 'pile-types' and p['rule'] is None),
        ('The same, with the pane expanded (press-expanded), every pack', parts[2:4] + expanded_f,
         lambda p: p['page'] == 'pile-types' and p['rule'] is None),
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
    assert counted == len(parts) + len(others), 'a press the table does not place: %d of %d' % (counted, len(parts) + len(others))
    rows = ['| State | Runs | The pile type\'s switch | The page\'s opening | The cell\'s selection | The press in all | The thread '
            'held 100 ms or more |', '|---|---|---|---|---|---|---|']
    rest = []
    for words, group, test in groups:
        assert len(group) in (2, 4, 2 + 2 * packs) and all(test(p) for p in group), words
        whole = [p['all'] for p in group if p['all'] is not None]
        held = [p['held'] for p in group if p['held'] is not None]
        rest += [p['all'] - p['switch'] - p['opened'] - p['cell'] for p in group if p['all'] is not None]
        rows.append('| {} | {} | {} ms | {} ms | {} ms | {} | {} |'.format(
            words, len(group), span([p['switch'] for p in group]), span([p['opened'] for p in group]),
            span([p['cell'] for p in group]), span(whole, ' ms') if whole else 'not timed in all',
            span(held, ' ms') if held else 'no'))
    cage = groups[2][1]
    share = '{:,.1f} of the press\'s {:,.1f} ms at 1100 × 640, and {:,.1f} of {:,.1f} ms at 600 × 400'.format(
        cage[0]['opened'], cage[0]['all'], cage[1]['opened'], cage[1]['all'])
    keys = [p['opened'] for p in groups[5][1]]
    return '\n'.join(rows), share, span(rest, ' ms'), keys, packs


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


def posted(e_lines, f_lines):
    """The posted actions of 100 ms or more, each the open's run or the edit's: an edit's run is followed by the state's
    "after the change" line; an open's by its settle's line or by the edit it comes before (round 7, B optional 1)."""
    counts = {}
    for name, lines in (('e', e_lines), ('f', f_lines)):
        opens = edits = 0
        for i, line in enumerate(lines):
            if re.search(r'a posted action took [\d.]+ ms', line):
                nxt = lines[i + 1] if i + 1 < len(lines) else ''
                if 'after the change:' in nxt:
                    edits += 1
                elif 'while it settled, the thread was held longest by' in nxt or 'the edit took' in nxt:
                    opens += 1
                else:
                    sys.exit('a posted action this count cannot place: %r, then %r' % (line, nxt))
        counts[name] = (opens, edits)
    (eo, ee), (fo, fe) = counts['e'], counts['f']
    return ('{} of the {} runs of 100 ms or more are the opens\' ({} of {} in Clay light\'s log, {} of {} in the other '
            'packs\')').format(eo + fo, eo + ee + fo + fe, eo, eo + ee, fo, fo + fe)


MEASURE = re.compile(r'(\d+) rows measured at (\d+) px in (\d+) ticks, the longest ([\d.]+) ms')


def reruns(folders):
    """Three more runs of the 1,007-row states: their captures, the open's longest tick and the longest of any tick."""
    shots, opens, ticks = 0, [], []
    for folder in folders:
        s = json.loads((pathlib.Path(folder) / 'capture.json').read_text(encoding='utf-8'))['scenarios']
        assert all(e['result'] == 'captured' and e['settled'] for e in s), folder + ': a shot not settled'
        assert all('issues-thousand' in e['id'] for e in s), folder + ': a state that is not a 1,007-row one'
        shots += len(s)
        found = MEASURE.findall(pathlib.Path(folder + '.log').read_text(encoding='utf-8'))
        assert found and found[0][0] == '1007' and found[1][0] == '1007', folder + ': the open is not the first measuring'
        opens += [float(found[0][3]), float(found[1][3])]
        ticks += [float(m[3]) for m in found]
    return shots, len(folders), span(opens), '{:,.1f}'.format(max(ticks))


def f_posted(f_lines):
    """The other packs' posted runs of 100 ms or more: each is a 307-row open's (their only timed state)."""
    opens = sum(1 for line in f_lines if "the list's last fill drew 307 rows" in line)
    runs = []
    for i, line in enumerate(f_lines):
        m = re.search(r'a posted action took ([\d.]+) ms', line)
        if m:
            nxt = f_lines[i + 2] if i + 2 < len(f_lines) else ''
            assert "the list's last fill drew 307 rows" in nxt, 'a posted run in the other packs that is not a 307-row open'
            runs.append(float(m[1]))
    assert runs and opens >= len(runs), (runs, opens)
    return span(runs), str(len(runs)), str(opens)


def long_tick(e_lines):
    """The open's measuring at 600 x 400 in Clay light's log: its ticks and its longest."""
    found = [MEASURE.search(line) for line in e_lines if 'posted measures: 1007 rows measured at 393 px' in line]
    assert found, 'no 1,007-row open at 600 x 400'
    m = found[0]
    return '{} ticks, the longest {:,.1f} ms'.format(m[3], float(m[4]))


# Each fix broken on purpose, in two runs (mutants.json and mutants-b.json): what the break does.
MUTANTS = {
    'show-page-leaves-the-sidebar': 'ShowPage leaves the sidebar open over the page.',
    'bars-while-never-read': 'The never-read list shows the skeleton again.',
    'skeleton-top-ignores-the-note': 'The skeleton stands 24 under a note, as with no banner.',
    'wait-banner-without-c-font': "The wait's banner takes no font, as before.",
    'note-banner-without-c-font': "The note's banner takes no font, as before.",
    'banners-flush': 'The two banners touch.',
    'empty-words-the-platform-s': "The empty list's words are the platform's, not the module's.",
    'check-again-words-the-platform-s': "Check again's words are the platform's, not the module's.",
    'rebarx-gives-no-words': 'RebarX gives the list no words of its own.',
    'count-in-bold-again': "The tab's count is drawn in Bold again.",
    'place-kept-at-index': 'The first row shown and the focused row stay at their index when their finding goes.',
    'place-none-above-kept-at-index': 'With no finding above it left, the focused row stays at its index.',
    'measure-from-the-top': 'The set measures from the first row shown, past the end.',
    'hovered-lines-one-level': 'A hovered row\'s lines take the hover foreground, one level with the title.',
    'chevron-graytext-in-contrast': 'A contrast theme gives the chevron GrayText again.',
    'last-rows-not-invalidated': 'A set that moves the last row asks for neither row to be painted again.',
    'paintrow-lines-muted': 'A row draws its lines in the muted colour.',
    'paintrow-lines-never-hovered': 'A hovered row draws its lines in their unhovered colour.',
}
# The one break no test can see today: the grid paints its whole area again on a set that adds or takes away rows, at the
# list's foot too (measured), so the two rows' own ask is a second one (round 9).
SURVIVES = {'last-rows-not-invalidated'}


def mutants(*paths):
    rows = ['| The fix broken | What the break does | The test that fails |', '|---|---|---|']
    seen, killed = [], 0
    for path in paths:
        for line in pathlib.Path(path).read_text(encoding='utf-8').splitlines():
            cells = [c.strip() for c in line.strip().strip('|').split('|')]
            if len(cells) == 5 and cells[3] in ('KILLED', 'SURVIVED', 'ERROR'):
                name, file, test, result, detail = cells
                assert result == 'KILLED' or (result == 'SURVIVED' and name in SURVIVES), name + ' ' + result
                prefix = test.split('FullyQualifiedName~')[1]
                if result == 'KILLED':
                    killed += 1
                    failed = re.search(r'Platform\.Tests\.Window\.(\w+\.\w+)|RebarX\.UI\.Tests\.(\w+\.\w+)', detail)
                    assert failed and (failed[1] or failed[2]).split('.', 1)[1].startswith(prefix.split('.')[-1][:40]), (name, detail)
                    shown = '`' + (failed[1] or failed[2]) + '`'
                else:
                    shown = 'none: it survives, as the grid paints its whole area again on such a set (measured)'
                rows.append('| `{}` (`{}`) | {} | {} |'.format(name, file.rsplit('/', 1)[1], MUTANTS[name], shown))
                seen.append(name)
    assert sorted(seen) == sorted(MUTANTS), sorted(set(MUTANTS) ^ set(seen))
    return '\n'.join(rows), killed, len(seen)


def ci(path):
    lines = pathlib.Path(path).read_text(encoding='utf-8').splitlines()
    head = re.match(r'run (\d+), job (\d+), head ([0-9a-f]{8})$', lines[0])
    assert head, lines[0]
    counts = {}
    for line in lines[1:]:
        m = re.match(r'Passed!\s+- Failed:\s+0, Passed:\s+(\d+), Skipped:\s+(\d+), Total:\s+(\d+), .* - (\S+)\.dll', line)
        assert m, 'a line that is not a pass: ' + line
        counts[m[4]] = (int(m[1]), int(m[2]), int(m[3]))
    p, r = counts['Platform.Tests'], counts['RebarX.UI.Tests']
    return ('CI\'s test suite passes on {} (run {}): every one of its {} test runs, Platform {:,} of {:,} ({} skipped) and '
            'RebarX.UI {:,} of {:,}').format(head[3], head[1], len(lines) - 1, p[0], p[2], p[1], r[0], r[2]), head[3]


def lines_table(path):
    """The Detail and the place, on the background and on a hovered row, in each look (colours.ps1, round 8)."""
    data = json.loads(pathlib.Path(path).read_text(encoding='utf-8'))
    names = {'ClayLight': 'Clay light', 'ClayDark': 'Clay dark', 'SupabaseLight': 'Mint light', 'SupabaseDark': 'Mint dark',
             'Contrast': 'The contrast stand-in'}
    rows = ['| Look | On the background | On a hovered row |', '|---|---|---|']
    pat = re.compile(r'^detail and place( hovered)?: LinesInk on (?:Background|Hover): (#[0-9a-f]{6}) on (#[0-9a-f]{6}), ([\d.]+):1$')
    for key, look in names.items():
        found = {}
        for line in data[key]:
            m = pat.match(line)
            if m:
                assert abs(ratio(m[2], m[3]) - float(m[4])) < 0.001, line
                found[bool(m[1])] = '{} on {}, {}:1'.format(m[2], m[3], fmt(float(m[4])))
        assert len(found) == 2, key
        rows.append('| {} | {} | {} |'.format(look, found[False], found[True]))
    return '\n'.join(rows), data


def fg3(data):
    """Clay light's --fg3 on the background and on the hover fill, and the contrast stand-in's hovered pair."""
    def pair(key, start):
        line = [x for x in data[key] if x.startswith(start)][0]
        return re.search(r'(#[0-9a-f]{6}) on (#[0-9a-f]{6}), ([\d.]+):1$', line).groups()
    fg, back, on_back = pair('ClayLight', 'detail and place: LinesInk on Background: ')
    _, hover, _ = pair('ClayLight', 'detail and place hovered: LinesInk on Hover: ')
    title, _, _ = pair('ClayLight', 'chevron: ChevronInk on Background: ')
    assert title == fg, 'the lines are not the chevron\'s InactiveForeground in Clay light'
    muted, hover2, on_hover = pair('ClayLight', 'detail and place hovered: LinesInk on Hover: ')
    assert hover2 == hover and muted != fg and abs(ratio(muted, hover) - float(on_hover)) < 0.001, 'the hovered lines are not a second level'
    _, _, contrast = pair('Contrast', 'detail and place hovered: LinesInk on Hover: ')
    return fmt(float(on_back)), fmt(ratio(fg, hover)), fmt(float(contrast)), fmt(float(on_hover)), muted


def main():
    (template, out, costs, cap_e, cap_f, log_e, log_f, shots, rect, row, bars, colours, mutants_out, mutants_b, ci_txt,
     folder, draft_in, draft_out) = sys.argv[1:19]
    rerun_folders = sys.argv[19:]
    assert len(rerun_folders) == 3, 'three reruns, not %d' % len(rerun_folders)
    text = pathlib.Path(template).read_text(encoding='utf-8')
    v = json.loads(pathlib.Path(costs).read_text(encoding='utf-8'))

    def settled(cap):
        s = json.loads((pathlib.Path(cap) / 'capture.json').read_text(encoding='utf-8'))['scenarios']
        assert all(e['result'] == 'captured' and e['settled'] for e in s), cap + ': a shot not settled'
        return len(s)
    e, f = settled(cap_e), settled(cap_f)
    images = len(json.loads(pathlib.Path(shots).read_text(encoding='utf-8')))
    e_lines = pathlib.Path(log_e).read_text(encoding='utf-8').splitlines()
    f_lines = pathlib.Path(log_f).read_text(encoding='utf-8').splitlines()
    logs = '\n'.join(e_lines + f_lines)
    edits = [(float(a), float(b)) for a, b in re.findall(r"the edit took ([\d.]+) ms in the store, and the edit service's reload ([\d.]+) ms", logs)]
    keys_held = re.findall(r'held longest by ([\d.]+) ms after message 0x0100', logs)
    press_table, share, rest, keys, packs = presses(e_lines, f_lines)
    pairs, long_, mid, few = rebinds(e_lines)
    if keys_held:
        enter = 'A key press held the thread {} in the keys walks.'.format(span([float(k) for k in keys_held], ' ms'))
    else:
        enter = ('No key press held the thread for 100 ms or more in the keys walks. Enter and Space on a row open Piles for '
                 'the first time, in {} (the press, above).').format(span(keys, ' ms'))
    b = json.loads(pathlib.Path(bars).read_text(encoding='utf-8'))
    bars_table = '\n'.join(['| Look | The bars on the background | At full colour | At the lightest point |', '|---|---|---|---|'] + [
        '| {look} | {bars} on {back} | {full:.2f}:1 | {lightest}, {at_lightest:.2f}:1 |'.format(**r) for r in b])
    lines_tab, colour_data = lines_table(colours)
    # Supabase's bars are the border colour, A's are muted (round 7, A should 2): both on Clay light's background.
    clay = [r for r in b if r['look'] == 'Clay light'][0]
    border = [x for x in colour_data['ClayLight'] if x.startswith('line under a row: Border on Background: ')][0]
    bm = re.search(r'(#[0-9a-f]{6}) on (#[0-9a-f]{6}), ([\d.]+):1$', border)
    assert bm[2] == clay['back'] and abs(ratio(bm[1], bm[2]) - float(bm[3])) < 0.001, border
    mutants_table, killed, broken = mutants(mutants_out, mutants_b)
    ci_words, ci_head = ci(ci_txt)
    k_shots, k_runs, k_open, k_tick = reruns(rerun_folders)
    build = 'd16105bb'
    assert ci_head == build, 'CI ran on %s, not the build %s' % (ci_head, build)
    # Q1 C's table, as the mock logs it: its width in the list's, at 1100 x 640, in the pane and widened (round 9).
    widths = re.findall(r"Q1 C's table is (\d+) px wide in a (\d+) px list", '\n'.join(e_lines))
    assert len(widths) >= 4, 'Q1 C\'s widths: %r' % widths
    fills = {
        'BUILD': build, 'MOCK': 'b9c8cadf',
        'Q1C_W': '{:,}'.format(int(widths[0][0])), 'Q1C_L': '{:,}'.format(int(widths[0][1])),
        'Q1C_WW': '{:,}'.format(int(widths[2][0])), 'Q1C_WL': '{:,}'.format(int(widths[2][1])),
        'COLD_FILL': v['COLD_FILL'], 'COLD_STAGE1': v['COLD_STAGE1'], 'COLD_FINISH': v['COLD_FINISH'], 'COLD_TICK': v['COLD_TICK'],
        'VALIDATOR_MAX': v['VALIDATOR_MAX'], 'TABLEPOST_MAX': v['TABLEPOST_MAX'], 'BROKEN': str(broken),
        'SHOTS': '{:,}'.format(e + f), 'SHOTS_E': str(e), 'SHOTS_F': str(f), 'IMAGES': str(images),
        'K_SHOTS': str(k_shots), 'K_RUNS': str(k_runs), 'K_OPEN': k_open, 'K_TICK': k_tick, 'E_LONG': long_tick(e_lines),
        'RECT': '{} of the row\'s {} px'.format(rect, row),
        'T_FILL': v['T_FILL'], 'T_TICKS': v['T_TICKS'], 'T_TICK': v['T_TICK'], 'W_TICKS': v['W_TICKS'], 'W_ROWS': v['W_ROWS'],
        'N_FILL': v['N_FILL'], 'COST_TABLE': v['table'], 'COST_SUMMARY': v['summary'],
        'VALIDATOR': v['VALIDATOR'], 'TABLEPOST': v['TABLEPOST'],
        'REBIND_PAIRS': pairs, 'REBIND_LONG': long_, 'REBIND_MID': mid, 'REBIND_FEW': few,
        'EDIT_RELOAD': span([a + b for a, b in edits]), 'RELOAD': span([b for _, b in edits]), 'ENTER': enter,
        'PRESS_TABLE': press_table, 'PRESS_SHARE': share, 'PRESS_REST': rest, 'PACKS': str(packs), 'BARS_TABLE': bars_table,
        'POSTED_OPENS': posted(e_lines, f_lines), 'LINES_TABLE': lines_tab,
        'SUPA_BORDER': '{:.2f}'.format(float(bm[3])), 'SUPA_MUTED': '{:.2f}'.format(clay['full']),
        'MUTANTS_TABLE': mutants_table, 'KILLED': str(killed), 'CI': ci_words,
    }
    fills['FG3_BG'], fills['FG3_HOVER'], fills['CONTRAST_HOVER'], fills['MUTED_HOVER'], fills['MUTED'] = fg3(colour_data)
    fills['F307'], fills['F307_N'], fills['F_OPENS'] = f_posted(f_lines)
    for name, value in fills.items():
        text = text.replace('{{' + name + '}}', value)
    # The owner's draft: its figures from the same values (round 9). D8_COST is read from the captures' rows by hand
    # and given in the draft's own words, so it is checked against the markers' counts below.
    draft = pathlib.Path(draft_in).read_text(encoding='utf-8')
    for name, value in (('Q1C_W', fills['Q1C_W']), ('Q1C_L', fills['Q1C_L']), ('Q1C_WW', fills['Q1C_WW']), ('Q1C_WL', fills['Q1C_WL']),
                        ('MUTED_ON_HOVER', fills['MUTED_HOVER']), ('TERTIARY_ON_HOVER', fills['FG3_HOVER']),
                        ('T_FILL', fills['T_FILL']), ('N_FILL', fills['N_FILL'])):
        draft = draft.replace('\u27e8' + name + '\u27e9', value)
    left_draft = re.findall('\u27e8([A-Z0-9_]+)\u27e9', draft)
    assert not left_draft, 'the draft is not filled: %r' % left_draft
    pathlib.Path(draft_out).write_text(draft, encoding='utf-8')
    text = text.replace('{{DRAFT}}', draft.strip())
    # The rows that stand: every round's sheet, with this one applied last.
    with tempfile.TemporaryDirectory() as tmp:
        sheet = pathlib.Path(tmp) / 'sheet-r9.md'
        sheet.write_text(text.replace('{{STANDING}}', ''), encoding='utf-8')
        order, current, origin, marked, notes = full_sheet.merged(pathlib.Path(folder), [str(sheet)])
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
    for name in ('SHOTS', 'SHOTS_E', 'SHOTS_F', 'IMAGES', 'K_SHOTS', 'K_OPEN', 'K_TICK', 'E_LONG', 'RECT', 'T_FILL', 'T_TICKS',
                 'T_TICK', 'W_TICKS', 'W_ROWS', 'N_FILL', 'VALIDATOR', 'TABLEPOST', 'REBIND_PAIRS', 'REBIND_LONG', 'REBIND_MID',
                 'REBIND_FEW', 'EDIT_RELOAD', 'RELOAD', 'PRESS_SHARE', 'PRESS_REST', 'POSTED_OPENS', 'SUPA_BORDER',
                 'SUPA_MUTED', 'KILLED', 'BROKEN', 'CI', 'FG3_BG', 'FG3_HOVER', 'CONTRAST_HOVER', 'MUTED_HOVER', 'MUTED', 'F307',
                 'F307_N', 'F_OPENS', 'Q1C_W', 'Q1C_L', 'Q1C_WW', 'Q1C_WL', 'COLD_FILL', 'COLD_STAGE1', 'COLD_FINISH',
                 'COLD_TICK', 'VALIDATOR_MAX', 'TABLEPOST_MAX'):
        print(name, '=', fills[name])
    print('ENTER =', enter)
    print('\n'.join(standing))
    for key in order:
        if key in notes:
            print(key, notes[key])


main()
