"""The reference sheet as it stands: every row's latest version across the rounds' sheets on #1438.

Each round's sheet lists only the rows it changes or adds. Round 4 split rows 5, 19 and 20 into 5a and 5b, 19a and
19b, 20a and 20b; round 3 added 4a to 4c; round 7 added 6a and folded row 7 into row 2. A row may name several numbers,
as round 2's "6, 7" does: it stands for each. A row whose class is "folded into row N" is taken out.

Stage 4's sheet (round 1) has a fifth column, "Marked on", the row's marker numbers in the four marked pictures. A later
version of a row keeps them only where the element is the same one: where its bold name is stage 4's. Otherwise the
marker is dropped, and the script says so (round 6, review A should 4).

    python -I full_sheet.py <sheets folder> <out.md> [<later sheet.md> ...]

The folder holds record/stage4.md and sheet-r2.md to sheet-r7.md, each as posted on #1438. A later sheet, such as a round
8 draft, is applied after them. Prints which round each row comes from. It stops on a row of a reference table it can't
read (round 6, review A should 4: round 2's "6, 7" was once skipped without a word).
"""
import pathlib
import re
import sys

ROUNDS = [('record/stage4.md', 'round 1, -7957193458'), ('sheet-r2.md', 'round 2, -7960308231'),
          ('sheet-r3.md', 'round 3, -7964060466'), ('sheet-r4.md', 'round 4, -7967021155'), ('sheet-r5.md', 'round 5, -7970158212'),
          ('sheet-r6.md', 'round 6, -7972893877'), ('sheet-r7.md', 'round 7, -7975546755')]
ORDER = ['1', '2', '3', '4', '4a', '4b', '4c', '5a', '5b', '6', '6a', '7', '8', '9', '10', '11', '12', '13', '14', '15', '16',
         '17', '18', '19a', '19b', '20a', '20b', '21', '22', '23', '24', '25', '26', '27', '28', '29', '30', '31']
REPLACED = {'5': ['5a', '5b'], '19': ['19a', '19b'], '20': ['20a', '20b']}
HEADER = re.compile(r'^\| # \| Element \| Reference \| Class \|( Marked on \|)?$')
ROW = re.compile(r'^\| (\d+[a-z]?(?:, \d+[a-z]?)*) \| (.+) \|$')
FOLDED = re.compile(r'^folded into row (\d+[a-z]?)')
BOLD = re.compile(r'\*\*(.+?)\*\*')


def rows_of(path):
    """The rows of every reference table in a sheet, by number. Stops on a row of one that it can't read."""
    out, inside = {}, False
    for n, line in enumerate(path.read_text(encoding='utf-8').splitlines(), 1):
        if HEADER.match(line):
            inside = True
            continue
        if not inside:
            continue
        if not line.startswith('|'):
            inside = False
            continue
        if line.startswith('|---'):
            continue
        m = ROW.match(line)
        if not m:
            sys.exit('%s:%d: a row of the reference table this script can\'t read: %s' % (path.name, n, line[:80]))
        for key in m[1].split(', '):
            out[key] = [c.strip() for c in m[2].split(' | ')]
    return out


def name_of(element):
    m = BOLD.search(element)
    return m[1].rstrip('.:') if m else None


def merged(folder, later):
    """Every row's latest version: (rows in order, {row: cells}, {row: round}, {row: marker}, {row: note})."""
    sources = [(folder / f, label) for f, label in ROUNDS] + [(pathlib.Path(p), 'this round') for p in later]
    current, marked, origin, first_name, notes = {}, {}, {}, {}, {}
    for path, label in sources:
        for key, cells in rows_of(path).items():
            if len(cells) == 4:  # stage 4: element, reference, class, marked on
                marked[key] = cells[3]
                first_name[key] = name_of(cells[0])
                cells = cells[:3]
            if len(cells) != 3:
                sys.exit('%s, row %s: %d cells, not 3' % (path.name, key, len(cells)))
            current[key], origin[key] = cells, label
    # A marker stays where the row's latest element is stage 4's again: each row is compared once, after every round is
    # applied (round 7, review A optional 2 and review B optional 4).
    for key in [k for k in marked if k in current and name_of(current[k][0]) != first_name[k]]:
        notes[key] = 'marker %s dropped: the element is now "%s", not "%s"' % (marked.pop(key), name_of(current[key][0]),
                                                                              first_name[key])
    for old, new in REPLACED.items():
        assert all(n in current for n in new), old
        current.pop(old, None)
    for key in [k for k, cells in current.items() if FOLDED.match(cells[2])]:
        into = FOLDED.match(current[key][2])[1]
        assert into in current and not FOLDED.match(current[into][2]), (key, into)
        notes[key] = 'folded into row %s (%s)' % (into, origin[key])
        current.pop(key)
        marked.pop(key, None)
    expected = [k for k in ORDER if k not in notes or not notes[k].startswith('folded')]
    if sorted(current, key=ORDER.index) != expected:
        sys.exit('rows missing or unknown: %r' % sorted(set(expected) ^ set(current)))
    return expected, current, origin, marked, notes


def main():
    folder, target = pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2])
    expected, current, origin, marked, notes = merged(folder, sys.argv[3:])
    lines = ['| # | Element | Reference | Class |', '|---|---|---|---|']
    for key in expected:
        lines.append('| %s | %s |' % (key, ' | '.join(current[key])))
    target.write_text('\n'.join(lines) + '\n', encoding='utf-8')
    for key in ORDER:
        if key in current:
            print(key, origin[key], ('marked on: ' + marked[key]) if key in marked else '', notes.get(key, ''))
        else:
            print(key, notes[key])


if __name__ == '__main__':
    main()
