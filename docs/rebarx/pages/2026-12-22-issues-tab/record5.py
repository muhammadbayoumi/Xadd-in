"""Writes record/stage5.md: the questions as filled, the reference sheet as it stands, the measures and the review's result.

    python -I -X utf8 record5.py <stage5-questions-filled.md> <colours-r9.json> <costs-r9.md> <out.md>
"""
import json, pathlib, re, subprocess, sys
HERE = pathlib.Path(__file__).resolve().parent
qs, colours, costs, out = (pathlib.Path(a) for a in sys.argv[1:5])
sheet = out.with_name('sheet-as-it-stands.md')
subprocess.run([sys.executable, '-I', '-X', 'utf8', str(HERE / 'full_sheet.py'), str(HERE), str(sheet), str(HERE / 'sheet-r8.md'), str(HERE / 'rows-r9.md')], check=True, stdout=subprocess.DEVNULL)
table = sheet.read_text(encoding='utf-8')
table = table[table.index('| # |'):].split('\n\n')[0].strip()
c = json.loads(colours.read_text(encoding='utf-8-sig'))
looks = [('ClayLight', 'Clay light'), ('ClayDark', 'Clay dark'), ('MintLight', 'Mint light'), ('MintDark', 'Mint dark')]
def pair(look, name):
    line = next(l for l in c[look if look in c else look.replace('Mint', 'Supabase')] if l.startswith(name + ':'))
    m = re.search(r'(#\w+) on (#\w+), ([\d.]+):1', line)
    return '%s on %s, %.2f:1' % (m[1], m[2], float(m[3]))
contrast = '| Look | A title | The lines under it | Those lines on a hovered row |\n|---|---|---|---|\n' + '\n'.join(
    '| %s | %s | %s | %s |' % (words, pair(k, 'title'), pair(k, 'detail and place'), pair(k, 'detail and place hovered')) for k, words in looks)
rows = [[x.strip() for x in l.strip().strip('|').split(' | ')] for l in costs.read_text(encoding='utf-8').splitlines() if l.startswith('| ')]
def cost(start):
    r = next(r for r in rows if r[0].startswith(start))
    return r[0], r[2].split(' ms')[0] + ' ms', r[4], r[7]
def ticks(text):
    m = re.match(r'(\d+(?: to \d+)?) ticks, the longest ([\d. to]+) ms', text)
    return '%s, the longest %s ms' % (m[1], m[2].strip()) if m else 'none'
kept = [cost(s) for s in ('The open, 307 rows', 'The open, 1,007 rows |'.rstrip(' |'), 'An edit of 2 rows, at 307', 'A DPI change', 'Q5 B')]
cost_table = '| When | The list\'s fill | Its measuring, on ticks | The tables\' own run around it (#1575) |\n|---|---|---|---|\n' + '\n'.join(
    '| %s | %s | %s | %s |' % (a, b, ticks(t), r) for a, b, t, r in kept)
classes = (HERE / 'record/stage4.md').read_text(encoding='utf-8')
classes = classes[classes.index('**Classes:**'):classes.index('**The reference sheet.**')].strip()
text = """**#1438's design study (mbi-design), stage 5: the review's result and the questions for the owner** (data entry 8, 2026-12-23), on `claude/1438-issues-tab` at 68bc3920 (PR #1599, draft).

{qs}

## The reference sheet as it stands

{classes}

**The reference sheet.** Each row's latest version across the nine sheets on #1438.

{table}

## Measured

**Contrast as drawn.** Text needs 4.5:1. The contrast themes take Windows' own pairs.

{contrast}

A hovered row's chevron measures 4.16:1 in Clay light, over the 3:1 a sign needs.

**The cost** of the list, at 150 % on a test machine shared with other sessions, so the figures run high. Each cell is the range across this round's runs. The window should not hold its thread for 50 ms or more at a time.

{cost}

The list passes 50 ms at a change of screen scaling and, on this busy machine, at the open. The tables' own work around it is far longer (#1575).

## The review's result

Nine rounds. The last ran under the owner's interim gate (#328 -7979226307): two reviewers, and only what a user meets blocks. The UI lane read the window's side and concept v26 as well.

- **The window's side:** the UI lane found a tab that could go blank and a focused row that could leave the screen. Both are fixed, and it reports that nothing blocks (#1599).
- **What the user meets:** one fault, fixed. Edits that cleared rows while a small list stood at its end could stop the list with an error.
- **The tests:** a banner could cover the focused row, now fixed. The press from a row to its cell, the rows' order and the live wiring had no test, and now have.
- **Kept for the build's last stage:** your answers, the tests of the keys, the approved-list and gap rows, and the release note.

\U0001f916 Generated with [Claude Code](https://claude.com/claude-code)
""".format(qs=qs.read_text(encoding='utf-8').strip(), classes=classes, table=table, contrast=contrast, cost=cost_table)
out.write_text(text, encoding='utf-8', newline='\n')
print(len(text), 'characters')
