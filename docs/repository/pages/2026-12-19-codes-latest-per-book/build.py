# Builds the "Codes menus: the source per menu, the latest edition per book" page (Xadd-in #707, 2026-12-19).
#
#   python -I -X utf8 build.py <codes.tsv> <repo> <out.html>
#
# Model: the CodeLibrary sheet as the add-in syncs it (its published TSV, read 2026-12-19 after the #707 edits),
# and ports of the add-in's own rules: LibraryMenuTreeBuilder's tree (mbiXaddin/Core/UI/LibraryMenuTree.cs:
# groups by UIGroup then UISubGroup, a group placed by the smallest UIOrder inside it, leaves by UIOrder then
# label) and LibraryMenuFooter (count line, "Source: …", "Latest edition: <name> (<year>)" with
# " · not in this library" when that year is newer than every EditionYear held).
# Inputs typed here: the source per menu and the latest edition per book (EXAMPLE values, marked as such on the
# page). Every count and every mark on the page is computed from the rows and asserted before the page is written.
import base64, csv, html, os, re, sys

TSV, REPO, OUT = sys.argv[1], sys.argv[2], sys.argv[3]
ROWS = list(csv.DictReader(open(TSV, encoding='utf-8'), delimiter='\t'))
BIG = 10 ** 9
e = html.escape


def order(r):
    try:
        return int(r['UIOrder'])
    except ValueError:
        return BIG


def tree(rows, groups):
    """Port of BuildTree: named groups by min UIOrder then name, then loose rows; leaves by UIOrder then label."""
    if not groups:
        return [('leaf', r) for r in sorted(rows, key=lambda r: (order(r), r['label'].lower()))]
    col, rest = groups[0], groups[1:]
    named, loose = {}, []
    for r in rows:
        g = r[col]
        (named.setdefault(g.lower(), (g, []))[1] if g else loose).append(r)
    out = [('folder', name, tree(rs, rest))
           for name, rs in sorted(named.values(), key=lambda t: (min(order(r) for r in t[1]), t[0].lower()))]
    return out + [('leaf', r) for r in sorted(loose, key=lambda r: (order(r), r['label'].lower()))]


def leaves(nodes):
    return sum(1 if n[0] == 'leaf' else leaves(n[2]) for n in nodes)


def year(cell):  # LibraryMenuFooter.Year
    m = re.search(r'(?<![0-9])[0-9]{4}(?![0-9])', cell or '')
    return int(m.group(0)) if m else None


def newest(rows):  # LibraryMenuFooter.NewestYear over EditionYear (MENU_EDITION_YEAR)
    ys = [year(r['EditionYear']) for r in rows]
    ys = [y for y in ys if y]
    return max(ys) if ys else None


def count_line(nodes):  # LibraryMenuFooter.Text
    d, f = leaves(nodes), sum(n[0] == 'folder' for n in nodes)
    return f"{d:,} document{'s' if d != 1 else ''}" + (f" in {f:,} folder{'s' if f != 1 else ''}" if f else '')


NOT_IN = ' · not in this library'


def latest_line(name, yr, held):  # LibraryMenuFooter.LatestEditionLine
    t = 'Latest edition: ' + (f'{name} ({yr})' if name and yr else (name or str(yr)))
    return t + (NOT_IN if yr and held and yr > held else '')


LIBS = [('EC', 'EUROCODE'), ('AASHTO', 'AASHTO'), ('SBC', 'SBC')]
lib_rows = lambda c: [r for r in ROWS if r['GoverningBodyCode'] == c]
TREES = {c: tree(lib_rows(c), ['UIGroup', 'UISubGroup']) for c, _ in LIBS}

# ---- inputs (EXAMPLES; the owner writes the real ones) ------------------------------------------------------
# The menu's source, from the button's JSON cell. EC and AASHTO: the values written on 2026-12-19 (#707).
SOURCE = {'EC': 'European Committee for Standardization (CEN)',
          'AASHTO': 'American Association of State Highway and Transportation Officials',
          'SBC': 'Saudi Building Code National Committee'}
# The latest edition per book (UIGroup), as it would sit on the book's row. Second-generation EN 1990 and
# EN 1992-1-1 were published by CEN in 2023; AASHTO LRFD BDS 10th edition, 2024; SBC 2024 (#705, 2026-12-18).
LATEST = {('EC', 'Eurocode 0'): ('EN 1990', 2023), ('EC', 'Eurocode 2'): ('EN 1992-1-1', 2023),
          ('AASHTO', 'LRFD Bridge Design Specifications'): ('10th Edition', 2024),
          ('SBC', 'SBC 301'): ('SBC 301', 2024), ('SBC', 'SBC 304'): ('SBC 304', 2024)}
OPEN = {'EC': 'Eurocode 2', 'AASHTO': 'LRFD Bridge Design Specifications', 'SBC': 'SBC 301'}

books = {c: [n for n in TREES[c] if n[0] == 'folder'] for c, _ in LIBS}
held = {(c, n[1]): newest(rows_of) for c, _ in LIBS for n in books[c]
        for rows_of in [[r for r in lib_rows(c) if r['UIGroup'] == n[1]]]}
for k in LATEST:
    assert k in held, k                      # every example names a real book
behind = {c: [b for (cc, b), (nm, y) in LATEST.items() if cc == c and y > held[cc, b]] for c, _ in LIBS}
assert behind == {'EC': ['Eurocode 0', 'Eurocode 2'], 'AASHTO': [], 'SBC': ['SBC 301']}, behind
assert held['EC', 'Eurocode 2'] == 2004 and held['AASHTO', 'LRFD Bridge Design Specifications'] == 2024
assert held['SBC', 'SBC 301'] == 2018 and held['SBC', 'SBC 304'] == 2024


def book_line(c, b):
    if (c, b) not in LATEST:
        return None
    nm, y = LATEST[c, b]
    return latest_line(nm, y, held[c, b])


# ---- drawing ------------------------------------------------------------------------------------------------
def img(rel):
    with open(os.path.join(REPO, rel), 'rb') as f:
        return 'data:image/png;base64,' + base64.b64encode(f.read()).decode()


ICONS = {'EC': 'Icons/mnuEurocode/european-union.png', 'AASHTO': 'Icons/mnuAashto/aashto-seal.png',
         'SBC': 'Icons/_library/GCC/kingdom-of-saudi-arabia.png', 'folder': 'Icons/mnuRepository/folder.png'}
CSS_ICONS = ''.join(f'.i-{k}{{background-image:url({img(v)})}}' for k, v in ICONS.items())
SHOWN = []   # every footer/tooltip line drawn, checked against the model below


def menu(nodes, title, foot=(), open_name=None, sub_foot=(), limit=12, mark_folder=None):
    items, shown = '', 0
    for nd in nodes:
        if shown == limit:
            items += f'<div class="mi more">… {len(nodes) - limit} more</div>'
            break
        shown += 1
        if nd[0] == 'folder':
            op = ' open' if nd[1] == open_name else ''
            items += f'<div class="mi{op}"><span class="ico i-folder sm"></span><span dir="auto">{e(nd[1])}</span><b>&rsaquo;</b></div>'
        else:
            r = nd[1]
            old = ' old' if r['Status'].upper() == 'SUPERSEDED' else ''
            items += f'<div class="mi{old}"><span class="ico pdf sm"></span><span dir="auto">{e(r["label"])}</span></div>'
    SHOWN.extend(foot)
    ft = ('<div class="sep"></div>' + ''.join(f'<div class="foot{" hint" if i else ""}" dir="auto">{e(x)}</div>'
                                             for i, x in enumerate(foot))) if foot else ''
    out = f'<div class="menu"><div class="mtitle">{e(title)}</div>{items}{ft}</div>'
    if open_name:
        sub = next(n for n in nodes if n[0] == 'folder' and n[1] == open_name)
        out += menu(sub[2], open_name + ' ›', foot=sub_foot)
    return out


def tipbox(title, lines):
    SHOWN.extend(lines)
    return f'<div class="tip"><b dir="auto">{e(title)}</b>' + ''.join(f'<div dir="auto">{e(x)}</div>' for x in lines) + '</div>'


def root_foot(c, extra=None):
    return [count_line(TREES[c]), 'Source: ' + SOURCE[c]] + ([extra] if extra else [])


def option(opt, c, name):
    b = OPEN[c]
    bl = book_line(c, b)
    if opt == 'A':
        casc = menu(TREES[c], name + ' ▾', root_foot(c), b, [bl] if bl else [])
        return f'<div class="casc">{casc}</div>'
    if opt == 'B':
        casc = menu(TREES[c], name + ' ▾', root_foot(c), b)
        tip = tipbox(b, [bl]) if bl else '<div class="tip"><b>' + e(b) + '</b><div>(no latest edition written)</div></div>'
        return f'<div class="casc">{casc}</div><div class="tips">{tip}</div>'
    lst = ', '.join(f'{x} ({LATEST[c, x][1]})' for x in behind[c])
    extra = ('Newer edition not in this library: ' + lst) if lst else None
    return f'<div class="casc">{menu(TREES[c], name + " ▾", root_foot(c, extra), b)}</div>'


def stats(opt):
    rows = []
    for c, nm in LIBS:
        foot = len(root_foot(c)) + (1 if opt == 'C' and behind[c] else 0)
        where = {'A': 'at the foot of the book\'s own menu, one click in',
                 'B': 'only when hovering over the book\'s folder',
                 'C': 'at the foot of the main menu, all books in one line'}[opt]
        rows.append((nm, foot, len(behind[c]), where))
    return ('<table class="st"><tr><th></th><th>lines under the main menu</th><th>books marked "not in this library"</th>'
            '<th>where the mark is seen</th></tr>' +
            ''.join(f'<tr><td>{e(a)}</td><td><b class="n">{b}</b></td><td><b class="n">{c}</b></td><td>{e(d)}</td></tr>'
                    for a, b, c, d in rows) + '</table>'), rows


def card(tag, title, body, why, rec=False):
    return (f'<section class="opt{" rec" if rec else ""}"><h3><em>{tag}</em> {e(title)}'
            f'{" <span class=badge>Recommended</span>" if rec else ""}</h3>{body}<p class="why">{why}</p></section>')


P = ['<h1>Codes menus: the source per menu, the latest edition per book</h1>'
     f'<p class="lede">Built from the CodeLibrary sheet as the add-in syncs it ({len(ROWS)} rows: Eurocode {len(lib_rows("EC"))}, '
     f'AASHTO {len(lib_rows("AASHTO"))}, SBC {len(lib_rows("SBC"))}) and the add-in\'s menu and footer rules. '
     'Your words, 2026-12-19: the three columns are not needed on every button, so one JSON column; and the latest edition '
     'differs per book. <b>The latest editions drawn are examples</b> (Eurocode 0 and 2: 2023; LRFD: 10th, 2024; SBC 301 and 304: 2024); '
     'you write the real ones. Opened in each drawing: Eurocode 2, LRFD Bridge Design Specifications, SBC 301.</p>']

# ---- question 1: where the per-book line shows ----
SA, ra = stats('A')
SB, rb = stats('B')
SC, rc = stats('C')
P.append('<h2>1 · Where a book\'s latest edition shows</h2><div class="row">' +
         card('A', 'At the foot of the book\'s own menu',
              '<div class="row3">' + ''.join(option('A', c, nm) for c, nm in LIBS) + '</div>' + SA,
              'The line sits with the book it is about, in the same grey footer the main menu already has, so it reads the same at both levels. '
              'You see it each time you open the book. The main menu keeps two lines (the count and the source). '
              'A book with no latest edition written shows nothing extra. The session\'s own recommendation.', rec=True) +
         card('B', 'In the book\'s tooltip',
              '<div class="row3">' + ''.join(option('B', c, nm) for c, nm in LIBS) + '</div>' + SB,
              'Nothing is added to any menu, but you only see it when you rest the mouse on the book, so a missing edition is easy to forget.') +
         card('C', 'One line at the foot of the main menu, naming every book that is behind',
              '<div class="row3">' + ''.join(option('C', c, nm) for c, nm in LIBS) + '</div>' + SC,
              'Every book that is behind is seen without opening anything. It names no edition, and with many books behind '
              '(SBC has 25 codes) the line grows long and widens the menu.') + '</div>')

# ---- question 2: the form of the per-book cells ----
EXR = [r for r in lib_rows('AASHTO')]
q2a = ('<table class="st"><tr><th>CodeKey</th><th>EditionYear</th><th>LatestEdition</th><th>LatestYear</th></tr>' +
       ''.join(f'<tr><td>{e(r["CodeKey"])}</td><td>{e(r["EditionYear"])}</td><td>10th Edition</td><td>2024</td></tr>' for r in EXR) + '</table>')
q2b = ('<table class="st"><tr><th>CodeKey</th><th>EditionYear</th><th>MenuConfig</th></tr>' +
       ''.join(f'<tr><td>{e(r["CodeKey"])}</td><td>{e(r["EditionYear"])}</td><td><code>{{"LatestEdition":"10th Edition","LatestYear":2024}}</code></td></tr>' for r in EXR) + '</table>')
P.append('<h2>2 · How a book\'s latest edition is written in CodeLibrary</h2>'
         f'<p>The AASHTO book\'s {len(EXR)} rows, as each form would hold them. A book takes the newest year written on any of its rows, so the cells may also be filled on one row only.</p><div class="row">' +
         card('A', 'Two plain columns, LatestEdition and LatestYear', q2a,
              'Every book has a latest edition, so the column is used on every book: what plain columns are for. '
              'They sort and filter in the sheet like EditionYear beside them, and each gets its own role (as EditionYear has MENU_EDITION_YEAR), '
              'so the add-in never depends on a column\'s name. The session\'s own recommendation.', rec=True) +
         card('B', 'One JSON column, MenuConfig', q2b,
              'The same form as the button\'s cell. But the sheet cannot sort or filter inside it, and a typing mistake in one row hides that book\'s line.') + '</div>')

# ---- settled, not asked ----
P.append('<h2>Settled from the record, not asked</h2><table class="st">'
         '<tr><td>The button\'s cell</td><td>One JSON column <code>MENU_CONFIG</code> on <code>6.RibbonControls</code>, empty on every button that needs nothing. '
         'For EUROCODE: <code>{"Source":"European Committee for Standardization (CEN)"}</code>. The name follows the sheet\'s other JSON cells '
         '(<code>RIBBON_CONFIG</code>, <code>PROCESS_CONFIG</code>, <code>UX_CONFIG</code>); its keys are read like theirs, and an unknown key is reported, not fatal.</td></tr>'
         '<tr><td>The menu\'s source</td><td>Stays one per menu, under the count: your words keep only the source at the menu.</td></tr>'
         '<tr><td>Older add-ins</td><td>A build that does not know <code>MENU_CONFIG</code> or the new roles ignores them and logs it. '
         'The three columns SOURCE, LATEST_EDITION and LATEST_YEAR stay on the sheet until a release carries the change, and are removed after.</td></tr></table>')

BODY = '\n'.join(P)

# ---- checks: every footer and tooltip line drawn is one the model computes ----
model_lines = set()
for c, _ in LIBS:
    model_lines.update(root_foot(c))
    bl = book_line(c, OPEN[c])
    if bl:
        model_lines.add(bl)
    if behind[c]:
        model_lines.add('Newer edition not in this library: ' + ', '.join(f'{x} ({LATEST[c, x][1]})' for x in behind[c]))
for s in SHOWN:
    assert s in model_lines, s
assert book_line('EC', 'Eurocode 2') == 'Latest edition: EN 1992-1-1 (2023)' + NOT_IN
assert book_line('AASHTO', 'LRFD Bridge Design Specifications') == 'Latest edition: 10th Edition (2024)'
assert book_line('SBC', 'SBC 301') == 'Latest edition: SBC 301 (2024)' + NOT_IN

CSS = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'page.css'), encoding='utf-8').read()
OVER = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'overlap.js'), encoding='utf-8').read()
open(OUT, 'w', encoding='utf-8').write(
    f'<!DOCTYPE html><html lang="en"><head><meta charset="utf-8"><title>Codes menus: source and latest edition</title>'
    '<meta name="claude:search" content="A decision page for an Excel add-in\'s code-library menus: where each book\'s latest edition and a not-in-this-library mark appear, drawn as cascading menus for three options, and how the value is stored in the sheet.">'
    f'<meta name="viewport" content="width=device-width"><style>{CSS}{CSS_ICONS}</style></head><body>{BODY}<script>{OVER}</script></body></html>')

for o, rs in (('A', ra), ('B', rb), ('C', rc)):
    print(o, [(a, b, c) for a, b, c, _ in rs])
print('held', {k: v for k, v in held.items() if k in LATEST}, 'behind', behind)
