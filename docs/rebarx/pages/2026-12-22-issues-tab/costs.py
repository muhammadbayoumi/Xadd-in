"""The sheet's cost table, from every capture log of the round (round 5, review B should 1: no log left out).

Round 7 (round 6, review B optional 1): the fill's column says where the fill ran; the waits keep every measuring of a
run; a measuring that took over the open's unfinished one says so; the tab's own part of the run is a column; and the
summary names the tables' long tasks, from the same logs.

Each pack logs its nine timed states in the gallery's order, each at 1100 x 640 then 600 x 400: 18 lines a pack. A line:
  <form>: the list's last fill drew N rows in F ms (it <way>); stage 1 took S ms; the whole Finish W ms (..., TableView.OnFindingsChanged M,
  ...); posted measures: <measuring>[; <measuring> ...] | none
and a measuring:
  R rows measured at P px in T ticks, the longest L ms (the last one gave every row its height), A ms in all, over C ms on the clock,
  the longest wait between two ticks G ms

Round 9 (round 8, review B should 2): a rerun's log, the seven 1,007-row states alone (14 lines), is read into their cells,
and its first open, the capture's first and so cold (stage 1 runs only there), is given apart in a row of its own. A fill
runs inside the validator's run only when the list's handler took at least as long as the fill: a cold open's handler
takes about a millisecond while its fill, at the show, takes fifteen.

Usage: python -I costs.py <out.md> <log> [<log> ...]   (prints the table and the summary, writes them to out.md)
"""
import re
import sys

LINE = re.compile(r"the list's last fill drew (\d+) rows in ([\d.]+) ms \(it (.*?)\); stage 1 took ([\d.]+) ms; the whole Finish ([\d.]+) ms "
                  r"\((.*?)\); posted measures: (.*)$")
MEASURE = re.compile(r"(\d+) rows measured at (\d+) px in (\d+) ticks, the longest ([\d.]+) ms \(the last one gave every row its height\), "
                     r"([\d.]+) ms in all, over ([\d.]+) ms on the clock, the longest wait between two ticks ([\d.]+) ms")

# The gallery's order (RebarXScenarios.cs on mock/1438-issues), and what each state's line must show.
STATES = [
    ('many', 'The open, 307 rows', lambda r: r['rows'] == 307 and r['way'] == 'made the rows again'),
    ('thousand', 'The open, 1,007 rows', lambda r: r['rows'] == 1007 and r['way'] == 'made the rows again'),
    ('many-edit', 'An edit of 2 rows, at 307', lambda r: r['rows'] == 305),
    ('thousand-edit', 'An edit of 2 rows, at 1,007, as the open still measures', lambda r: r['rows'] == 1005),
    ('thousand-cut', 'A set that takes 1,000 rows away', lambda r: r['rows'] < 50 and r['way'].startswith('made the rows again')),
    ('thousand-grow', 'A set that brings 1,000 rows back', lambda r: r['rows'] == 1007 and r['way'].startswith('made the rows again')),
    ('thousand-dpi', 'A DPI change at 1,007 rows', lambda r: r['rows'] == 1007 and r['way'].startswith('made the rows again')),
    ('thousand-wide', 'The pane widened at 1,007 rows', lambda r: r['rows'] == 1007 and r['measures'] and r['measures'][-1]['px'] > 600),
    ('thousand-native', "Q5 B's open, 1,007 rows (the grid sizes each row)", lambda r: r['rows'] == 1007 and r['way'].startswith('filled every cell')),
]
# A rerun's states, in the gallery's order, and the row its first open, cold, is given in.
THOUSANDS = [s for s in STATES if s[0].startswith('thousand')]
COLD = ('cold', "The open, 1,007 rows, as a capture's first: cold (each rerun's first state)",
        lambda r: r['rows'] == 1007 and r['way'] == 'made the rows again')


def parse(path):
    runs = []
    for line in open(path, encoding='utf-8'):
        m = LINE.search(line)
        if not m:
            continue
        parts = dict(p.rsplit(' ', 1) for p in m.group(6).split(', '))
        tail = m.group(7).strip()
        measures = [dict(rows=int(x[0]), px=int(x[1]), ticks=int(x[2]), longest=float(x[3]), all=float(x[4]), clock=float(x[5]),
                         wait=float(x[6])) for x in MEASURE.findall(tail)]
        assert tail == 'none' or len(measures) == tail.count(' rows measured at '), 'a measuring the pattern does not read: ' + tail
        fill, handler = float(m.group(2)), float(parts['FindingsList.OnChanged'])
        runs.append(dict(rows=int(m.group(1)), fill=fill, way=m.group(3), stage1=float(m.group(4)), finish=float(m.group(5)),
                         marks=float(parts['TableView.OnFindingsChanged']), tab=float(parts['RebarXIssuesTab.OnChanged']),
                         inside=handler > 0.0 and handler + 0.1 >= fill, measures=measures))
    return runs


def held(paths):
    """The tables' long tasks in the same logs: the validator's posted runs, and the calls queued on a TableView."""
    text = ''.join(open(p, encoding='utf-8').read() for p in paths)
    validator = [float(x) for x in re.findall(r'a posted action took ([\d.]+) ms: mbi\.platform\.validation\.Validator', text)]
    others = re.findall(r'a posted action took [\d.]+ ms: (?!mbi\.platform\.validation\.Validator)(\S+)', text)
    assert not others, 'a posted action the summary does not name: %r' % others[:3]
    table = [float(x) for x in re.findall(r'held longest by ([\d.]+) ms after message 0xC21E to TableView', text)]
    return validator, table


def span(values):
    lo, hi = min(values), max(values)
    return '{:,.1f}'.format(lo) if lo == hi else '{:,.1f} to {:,.1f}'.format(lo, hi)


def main():
    out, logs = sys.argv[1], sys.argv[2:]
    by_state = {name: [] for name, _, _ in STATES + [COLD]}
    packs = 0
    many_only = 0
    reruns = []
    for log in logs:
        runs = parse(log)
        assert runs and len(runs) % 2 == 0, '%s: %d timed lines' % (log, len(runs))
        if all(STATES[0][2](r) for r in runs):
            # A capture of the other packs times only the 307-row open, two sizes a pack.
            many_only += len(runs) // 2
            by_state['many'].extend(runs)
            continue
        if len(runs) == 2 * len(THOUSANDS):
            # A rerun of the 1,007-row states. Its first open is the capture's first, so it is cold: stage 1 runs there.
            reruns.append(log)
            assert runs[0]['stage1'] > 1.0, '%s: its first open is not cold (stage 1 %.1f ms)' % (log, runs[0]['stage1'])
            for i, (name, _, test) in enumerate(THOUSANDS):
                for j, run in enumerate(runs[2 * i:2 * i + 2]):
                    target, check = (COLD[0], COLD[2]) if i == 0 and j == 0 else (name, test)
                    assert check(run), '%s: %s does not read as %s (%d rows, %r)' % (log, target, target, run['rows'], run['way'])
                    by_state[target].append(run)
            continue
        assert len(runs) % 18 == 0, '%s: %d timed lines, not 18 a pack' % (log, len(runs))
        for start in range(0, len(runs), 18):
            packs += 1
            for i, (name, _, test) in enumerate(STATES):
                for run in runs[start + 2 * i:start + 2 * i + 2]:
                    assert test(run), '%s, pack %d: %s does not read as %s (%d rows, %r)' % (log, packs, name, name, run['rows'], run['way'])
                    by_state[name].append(run)
    rows = ['| When | Rows | The list\'s fill, and where it ran | How the set came in | The measuring on the timer: ticks, the longest '
            'tick, all of it, on the clock | The longest wait between two ticks | The tab\'s part of the run: its handler, and with the '
            'list\'s fill | The whole posted run (`Validator.Finish`) | Of which: the table\'s marks (#1575) |',
            '|---|---|---|---|---|---|---|---|---|']
    longest_fill = longest_tick = 0.0
    where_fill = where_tick = ''
    def expected(name):
        if name == COLD[0]:
            return len(reruns)
        n = 2 * packs + (2 * many_only if name == 'many' else 0)
        if name.startswith('thousand'):
            n += 2 * len(reruns) - (len(reruns) if name == 'thousand' else 0)
        return n
    for name, words, _ in STATES + [COLD]:
        runs = by_state[name]
        assert len(runs) == expected(name), '%s: %d runs, not %d' % (name, len(runs), expected(name))
        ways = sorted(set(r['way'] for r in runs))
        native = name == 'thousand-native'
        # The measuring after the set: a set that touched only its rows measured them in its own task, so the last
        # measuring listed is the open's, and is left out here.
        after = [r['measures'][-1] for r in runs if r['measures'] and not r['way'].startswith('touched only')]
        ticks_all = [m for r in runs for m in r['measures']]
        if native:
            measuring = 'none: the grid sizes each row in the fill'
        elif not after:
            measuring = 'none: the set measured its 2 rows in its own task'
        else:
            measuring = '{} ticks, the longest {} ms, {} ms in all, over {} ms'.format(
                span([m['ticks'] for m in after]).replace('.0', ''), span([m['longest'] for m in after]),
                span([m['all'] for m in after]), span([m['clock'] for m in after]))
            # A set or a width that came while the open still measured takes over its rows: its count then passes the list's.
            over = [m['rows'] for r in runs for m in r['measures'][-1:] if m['rows'] > r['rows']]
            if over:
                measuring += ' (the open\'s measuring unfinished: {} rows measured)'.format(span(over).replace('.0', ''))
        # Every measuring of a run keeps its wait: the set's own, and any before it in the same run, such as the open's
        # when the set came (round 6, review B optional 1, item 3).
        earlier = [m for r in runs if not native for m in (r['measures'] if r['way'].startswith('touched only') else r['measures'][:-1])]
        wait = span([m['wait'] for m in after]) + ' ms' if after and not native else 'none'
        if earlier:
            wait += '; the measuring before it in the same run: ' + span([m['wait'] for m in earlier]) + ' ms'
        # The DPI step is the list's own call (the gallery makes it), so its fill is its own task; an open's fill came at the
        # show, as the list was hidden when the validator's run came (round 6, review B optional 1, item 2).
        where = sorted(set('in the DPI step\'s own task' if name == 'thousand-dpi' else 'inside the validator\'s run' if r['inside']
                           else 'at the show: the list was hidden when the run came' for r in runs))
        tab = '{} ms; {} ms'.format(span([r['tab'] for r in runs]),
                                    span([r['tab'] + (r['fill'] if r['inside'] else 0.0) for r in runs]))
        rows.append('| {} | {} | {} ms, {} | {} | {} | {} | {} | {} ms | {} ms |'.format(
            words, span([r['rows'] for r in runs]).replace('.0', ''), span([r['fill'] for r in runs]), ' or '.join(where),
            '; '.join(ways), measuring, wait, tab, span([r['finish'] for r in runs]), span([r['marks'] for r in runs])))
        if not native and name != COLD[0]:
            f = max(r['fill'] for r in runs)
            if f > longest_fill:
                longest_fill, where_fill = f, words
            if ticks_all:
                t = max(m['longest'] for m in ticks_all)
                if t > longest_tick:
                    longest_tick, where_tick = t, words
    native_fill = max(r['fill'] for r in by_state['thousand-native'])
    marks = max(r['marks'] for name in by_state for r in by_state[name])
    validator, table = held(logs)
    def lower(words):
        return words if words[:3] == 'Q5 ' else words[0].lower() + words[1:]
    assert packs == 1, 'the summary names Clay light as the one pack timed in every state'
    tables = []
    if table:
        tables.append('a call queued on a `TableView` after an edit, up to {:,.1f} ms'.format(max(table)))
    tables.append('the validator\'s posted run, up to {:,.1f} ms, in which the table\'s marks take up to {:,.1f} ms (#1575)'.format(
        max(validator), marks))
    cold = by_state[COLD[0]]
    cold_ticks = [m['longest'] for r in cold for m in r['measures']]
    summary = ('Across all {} timed runs (Clay light in all nine states, its seven 1,007-row states in {} more captures, and the '
               '307-row open in the other {} packs, two sizes each, from {}):\n- The longest tasks are the tables\': {}.\n- The '
               'list\'s longest task of its own is a tick of its measuring, {:,.1f} ms ({}).\n- Its longest fill is {:,.1f} ms ({}). '
               'A set\'s fill runs inside the validator\'s run.\n- Q5 B\'s fill reaches {:,.1f} ms.\n- Apart: each more capture\'s '
               'first open, cold, as the product\'s first open is. Its fill takes {} ms at the show, stage 1 {} ms, its longest tick '
               '{} ms, and the whole posted run {} ms.').format(
                   sum(len(v) for v in by_state.values()), len(reruns), many_only,
                   ', '.join(l.replace('\\', '/').split('/')[-1] for l in logs), ', and '.join(tables), longest_tick,
                   lower(where_tick), longest_fill, lower(where_fill), native_fill,
                   span([r['fill'] for r in cold]), span([r['stage1'] for r in cold]),
                   span(cold_ticks) if cold_ticks else 'none', span([r['finish'] for r in cold]))
    text = '\n'.join(rows) + '\n\n' + summary + '\n'
    open(out, 'w', encoding='utf-8').write(text)
    # The values the sheet's questions quote, each from the same runs as the table.
    import json

    def after(name):
        return [r['measures'][-1] for r in by_state[name] if r['measures']]
    values = {
        'table': '\n'.join(rows), 'summary': summary,
        'T_FILL': span([r['fill'] for r in by_state['thousand']]),
        'T_TICKS': span([m['ticks'] for m in after('thousand')]).replace('.0', ''),
        'T_TICK': '{:,.1f}'.format(max(m['longest'] for m in after('thousand'))),
        'W_TICKS': span([m['ticks'] for m in after('thousand-wide')]).replace('.0', ''),
        'W_ROWS': span([m['rows'] for m in after('thousand-wide')]).replace('.0', ''),
        'N_FILL': span([r['fill'] for r in by_state['thousand-native']]),
        'VALIDATOR': span(validator), 'TABLEPOST': span(table) if table else 'none',
        'RERUNS': len(reruns), 'COLD_FILL': span([r['fill'] for r in cold]), 'COLD_STAGE1': span([r['stage1'] for r in cold]),
        'COLD_FINISH': span([r['finish'] for r in cold]), 'COLD_TICK': span(cold_ticks) if cold_ticks else 'none',
        'VALIDATOR_MAX': '{:,.1f}'.format(max(validator)), 'TABLEPOST_MAX': '{:,.1f}'.format(max(table)) if table else 'none',
    }
    open(out.rsplit('.', 1)[0] + '.json', 'w', encoding='utf-8').write(json.dumps(values, indent=1, ensure_ascii=False))
    print(text)


main()
