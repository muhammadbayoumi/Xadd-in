"""Fills sheet 5's timing placeholders from the gallery's log (MBI_MOCK_LOG), and checks each state's lines are there.

Each timed state logs one line per size: 1100 x 640 first, then 600 x 400. A line reads:
  the list's last fill drew N rows in F ms; ...; the whole Finish W ms (..., TableView.OnFindingsChanged M, ...);
  posted measures: R rows measured at P px in S posted slices, the longest L ms, A ms in all; then the rows took their
  heights in H ms[; another measuring at a new width]
or "posted measures: none".

Usage: python -I fill.py <log> <sheet-part> [<sheet-part> ...]   (rewrites each part in place, prints the table)
"""
import re
import sys

FILL = re.compile(r"the list's last fill drew (\d+) rows in ([\d.]+) ms; stage 1 took [\d.]+ ms; the whole Finish ([\d.]+) ms "
                  r"\((.*?)\); posted measures: (.*)$")
MEASURE = re.compile(r"(\d+) rows measured at (\d+) px in (\d+) posted slices, the longest ([\d.]+) ms, ([\d.]+) ms in all; "
                     r"then the rows took their heights in ([\d.]+) ms")


def parse(path):
    runs = []
    for line in open(path, encoding='utf-8'):
        m = FILL.search(line)
        if not m:
            continue
        parts = dict(p.rsplit(' ', 1) for p in m.group(4).split(', '))
        measures = [dict(rows=int(x[0]), px=int(x[1]), slices=int(x[2]), longest=float(x[3]), all=float(x[4]), heights=float(x[5]))
                    for x in MEASURE.findall(m.group(5))]
        if m.group(5).strip() != 'none':
            assert measures, 'a measuring the pattern does not read: ' + m.group(5)
        runs.append(dict(rows=int(m.group(1)), fill=float(m.group(2)), finish=float(m.group(3)),
                         marks=float(parts['TableView.OnFindingsChanged']), measures=measures))
    return runs


def pick(runs, test, name):
    found = [r for r in runs if test(r)]
    assert len(found) == 2, '%s: %d lines, not 2 (one per size)' % (name, len(found))
    return found


def ms(values):
    return ' and '.join('{:,.1f}'.format(v) for v in values)


def main():
    runs = parse(sys.argv[1])
    states = {
        'T_OPEN': pick(runs, lambda r: r['rows'] == 1007 and len(r['measures']) == 1, 'thousand'),
        'T_WIDE': pick(runs, lambda r: r['rows'] == 1007 and len(r['measures']) == 2, 'thousand-wide'),
        'T_EDIT': pick(runs, lambda r: r['rows'] == 1005, 'thousand-edit'),
        'M_OPEN': pick(runs, lambda r: r['rows'] == 307, 'many'),
        'M_EDIT': pick(runs, lambda r: r['rows'] == 305, 'many-edit'),
        'N_OPEN': pick(runs, lambda r: r['rows'] == 1007 and not r['measures'], 'thousand-native'),
    }
    assert len(runs) == 12, '%d timed lines, not 12' % len(runs)
    v = {}

    def measuring(ms_list):
        return ('{} and {} slices, the longest {} ms ({} ms in all)'.format(
            ms_list[0]['slices'], ms_list[1]['slices'], ms([m['longest'] for m in ms_list]), ms([m['all'] for m in ms_list]))
            + '; then the rows took their heights in ' + ms([m['heights'] for m in ms_list]) + ' ms')

    for key, pair in states.items():
        v[key + '_FINISH'] = ms([r['finish'] for r in pair]) + ' ms'
        v[key + '_MARKS'] = ms([r['marks'] for r in pair]) + ' ms'
        v[key + '_FILL'] = ms([r['fill'] for r in pair]) + ' ms'
        # An edit measures nothing: its rows keep their heights, and the measuring logged is the open's.
        v[key + '_MEASURE'] = measuring([r['measures'][0] for r in pair]) if pair[0]['measures'] else 'none'
    v['T_EDIT_MEASURE'] = 'none: the open\'s heights are kept'
    v['M_EDIT_MEASURE'] = 'none: the open\'s heights are kept'
    v['T_WIDE_MEASURE'] = measuring([r['measures'][1] for r in states['T_WIDE']]) + ', at {} and {} px'.format(
        states['T_WIDE'][0]['measures'][1]['px'], states['T_WIDE'][1]['measures'][1]['px'])

    opens = [r['measures'][0] for r in states['T_OPEN']]
    v['OPENSLICES'] = '{} and {}'.format(opens[0]['slices'], opens[1]['slices'])
    v['OPENLONGEST'] = '{:,.1f}'.format(max(m['longest'] for m in opens))
    v['OPENALL'] = ms([m['all'] for m in opens])
    v['AFILL'] = ms([r['fill'] for r in states['T_OPEN']])
    v['BFILL'] = ms([r['fill'] for r in states['N_OPEN']])

    # The list's own tasks in A at 1,007 rows: its fills, each measuring slice, and each step that sets the heights.
    tasks = []
    for key in ('T_OPEN', 'T_WIDE', 'T_EDIT'):
        for r in states[key]:
            tasks.append((r['fill'], 'a fill'))
            for m in r['measures']:
                tasks.append((m['longest'], 'a measuring slice'))
                tasks.append((m['heights'], 'the step that sets the rows\' heights'))
    top = max(tasks)
    v['LIST_LONGEST'] = '{:,.1f} ms, {}'.format(top[0], top[1])
    marks = [r['marks'] for key in ('T_OPEN', 'T_WIDE', 'T_EDIT', 'N_OPEN') for r in states[key]]
    v['MARKS_RANGE'] = '{:,.1f} to {:,.1f} ms'.format(min(marks), max(marks))

    for part in sys.argv[2:]:
        t = open(part, encoding='utf-8').read()
        for k, value in v.items():
            t = t.replace('{{' + k + '}}', value)
        open(part, 'w', encoding='utf-8').write(t)
    for k in sorted(v):
        print(k, '=', v[k])


main()
