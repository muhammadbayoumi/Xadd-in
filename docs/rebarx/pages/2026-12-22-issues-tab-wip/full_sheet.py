"""The reference sheet as it stands: every row's latest version across the rounds' sheets on #1438.

Each round's sheet lists only the rows it changes or adds. Round 4 split rows 5, 19 and 20 into 5a and 5b, 19a and
19b, 20a and 20b; round 3 added 4a to 4c. Stage 4's sheet (round 1) has a fifth column, "Marked on", the row's marker
numbers in the four marked pictures; a later version of a row keeps it only where the element is the same one.

    python -I full_sheet.py <sheets folder> <out.md> [<later sheet.md> ...]

The folder holds record/stage4.md and sheet-r2.md to sheet-r6.md, each as posted on #1438. A later sheet, such as a round
7 draft, is applied after them. Prints which round each row comes from.
"""
import pathlib
import re
import sys

ROUNDS = [('record/stage4.md', 'round 1, -7957193458'), ('sheet-r2.md', 'round 2, -7960308231'),
          ('sheet-r3.md', 'round 3, -7964060466'), ('sheet-r4.md', 'round 4, -7967021155'), ('sheet-r5.md', 'round 5, -7970158212'),
          ('sheet-r6.md', 'round 6, -7972893877')]
ORDER = ['1', '2', '3', '4', '4a', '4b', '4c', '5a', '5b', '6', '7', '8', '9', '10', '11', '12', '13', '14', '15', '16',
         '17', '18', '19a', '19b', '20a', '20b', '21', '22', '23', '24', '25', '26', '27', '28', '29', '30', '31']
REPLACED = {'5': ['5a', '5b'], '19': ['19a', '19b'], '20': ['20a', '20b']}
ROW = re.compile(r'^\| (\d+[a-z]?) \| (.+) \|$')


def rows_of(path):
    out = {}
    for line in path.read_text(encoding='utf-8').splitlines():
        m = ROW.match(line)
        if m:
            out[m[1]] = [c.strip() for c in m[2].split(' | ')]
    return out


def main():
    folder, target = pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2])
    sources = [(folder / f, label) for f, label in ROUNDS] + [(pathlib.Path(p), 'this round') for p in sys.argv[3:]]
    current, marked, origin = {}, {}, {}
    for path, label in sources:
        for key, cells in rows_of(path).items():
            if len(cells) == 4:  # stage 4: element, reference, class, marked on
                marked[key] = cells[3]
                cells = cells[:3]
            assert len(cells) == 3, (path.name, key, len(cells))
            current[key], origin[key] = cells, label
    for old, new in REPLACED.items():
        assert all(n in current for n in new), old
        current.pop(old, None)
    assert sorted(current, key=ORDER.index) == ORDER, sorted(set(ORDER) ^ set(current))
    lines = ['| # | Element | Reference | Class |', '|---|---|---|---|']
    for key in ORDER:
        lines.append('| %s | %s |' % (key, ' | '.join(current[key])))
    target.write_text('\n'.join(lines) + '\n', encoding='utf-8')
    for key in ORDER:
        print(key, origin[key], ('marked on: ' + marked[key]) if key in marked else '')


main()
