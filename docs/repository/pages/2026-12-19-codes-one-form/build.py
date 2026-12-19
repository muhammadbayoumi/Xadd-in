# Builds the "one form for the Codes menus" page (Xadd-in #705, study #707).
#
#   python -I -X utf8 build.py <codes.tsv> <repo> <out.html>
#
# The model is the CodeLibrary table as the add-in syncs it (its published TSV, SRC_EUROCODE_LIBRARY in
# 3.DataSource) and a port of LibraryMenuTreeBuilder's ordering (mbiXaddin/Core/UI/LibraryMenuTree.cs):
# groups by MENU_GROUP columns (UIGroup, then UISubGroup), each group placed by the smallest MENU_ORDER
# inside it then by name, leaves by MENU_ORDER then label, rows with no group value as leaves after the
# groups. Every count on the page is computed here from the rows and asserted before the page is written.
import base64, csv, html, os, re, sys

TSV, REPO, OUT = sys.argv[1], sys.argv[2], sys.argv[3]
ROWS = list(csv.DictReader(open(TSV, encoding='utf-8'), delimiter='\t'))
LIBS = [('EC', 'Eurocode'), ('AASHTO', 'AASHTO'), ('SBC', 'SBC')]
BIG = 10 ** 9


def order(r):
    try:
        return int(r['UIOrder'])
    except ValueError:
        return BIG


# ---- the add-in's tree, ported ------------------------------------------------------------------
def tree(rows, groups, leaf_key, group_key=None):
    """groups: functions row -> folder name ('' = none), one per level. Mirrors BuildTree."""
    if not groups:
        return [('leaf', r) for r in sorted(rows, key=leaf_key)]
    col, rest = groups[0], groups[1:]
    named, loose = {}, []
    for r in rows:
        g = col(r)
        (named.setdefault(g.lower(), (g, []))[1] if g else loose).append(r)
    gk = group_key or (lambda name, rs: (min(order(r) for r in rs), name.lower()))
    out = [('folder', name, tree(rs, rest, leaf_key, group_key))
           for name, rs in sorted(named.values(), key=lambda t: gk(t[0], t[1]))]
    return out + [('leaf', r) for r in sorted(loose, key=leaf_key)]


def depth(nodes):
    return max([1 + depth(n[2]) for n in nodes if n[0] == 'folder'] or [0])


def leaves(nodes):
    return sum(1 if n[0] == 'leaf' else leaves(n[2]) for n in nodes)


def path_to(nodes, pred, path=()):
    for n in nodes:
        if n[0] == 'leaf' and pred(n[1]):
            return path
        if n[0] == 'folder':
            p = path_to(n[2], pred, path + (n[1],))
            if p is not None:
                return p
    return None


def lib_rows(code):
    return [r for r in ROWS if r['GoverningBodyCode'] == code]


sup = lambda r: r['Status'].upper() == 'SUPERSEDED'
today_leaf = lambda r: (order(r), (r['label'] or r['CodeKey']).lower())


def code_folder(r):
    gk = r['GroupKey']
    if r['GoverningBodyCode'] in ('EC', 'AASHTO'):
        return r['UIGroup']
    if gk.startswith('SBC-'):
        return 'SBC ' + gk[4:]
    return {'MOMAH-REQ': 'Municipal Requirements', 'MOMAH-GUIDE': 'Guides',
            'RAWASEM-SUM': 'Summaries'}.get(gk, r['UIGroup'])


def code_rank(name, rs):
    m = re.search(r'(\d+)$', name)
    return (0 if m else 1, int(m.group(1)) if m else 0, name.lower())


def proposed_leaf(r):
    # current before superseded, then the part number in its natural order, then the newest edition
    y = int(r['EditionYear']) if r['EditionYear'].isdigit() else 0
    part = [int(x) for x in re.findall(r'\d+', r['PartNumber'])]
    return (sup(r), part, -y, r['PartTitle'].lower())


def superseded_last(name, rs):
    return (1 if name.lower().startswith('superseded') else 0, min(order(r) for r in rs), name.lower())


OPTIONS = {
    'today': lambda rows: tree(rows, [lambda r: r['UIGroup'], lambda r: r['UISubGroup']], today_leaf),
    'A': lambda rows: tree(rows, [code_folder, lambda r: 'Superseded' if sup(r) else ''], proposed_leaf,
                           group_key=lambda n, rs: (1, 0, '') if n == 'Superseded' else code_rank(n, rs)),
    'B': lambda rows: tree(rows, [lambda r: 'Superseded' if sup(r) else (r['UIGroup'] if r['GoverningBodyCode'] != 'SBC' else r['UIGroup'])],
                           proposed_leaf, group_key=superseded_last),
    'C': lambda rows: tree(rows, [lambda r: r['UIGroup'], lambda r: r['UISubGroup']], today_leaf,
                           group_key=superseded_last),
}

# The question's examples: one current document per library, found by its key.
TARGET = {'EC': 'EC2-1-1-2004', 'AASHTO': 'AASHTO-LRFD-BDS-2024', 'SBC': 'SBC-304-2024-AR'}

M = {}
for opt, fn in OPTIONS.items():
    for code, _ in LIBS:
        rs = lib_rows(code)
        t = fn(rs)
        p = path_to(t, lambda r, k=TARGET[code]: r['CodeKey'] == k)
        assert p is not None, (opt, code)
        assert leaves(t) == len(rs), (opt, code)
        M[opt, code] = dict(tree=t, top=len(t), folders_top=sum(n[0] == 'folder' for n in t),
                            depth=depth(t), clicks=len(p) + 1, path=p, docs=len(rs))

# Facts the page states, asserted from the model.
sbc_today = [n[1] for n in M['today', 'SBC']['tree'] if n[0] == 'folder']
assert sbc_today.index('Superseded') < sbc_today.index('Municipal Requirements'), sbc_today
ec_sub = {r['UISubGroup'] for r in lib_rows('EC')}
# the code's own editions: SBC's municipal requirements and guides are not SBC editions
main_doc = lambda r: r['GoverningBodyCode'] != 'SBC' or r['GroupKey'].startswith('SBC-')
latest = {c: max(int(r['EditionYear']) for r in lib_rows(c) if not sup(r) and main_doc(r) and r['EditionYear'].isdigit()) for c, _ in LIBS}

# ---- labels and tooltips ------------------------------------------------------------------------
def label_A(r):
    y = f" ({r['EditionYear']})" if r['EditionYear'] else ''
    c = r['GoverningBodyCode']
    if c == 'EC':
        return (f"Part {r['PartNumber']} – {r['PartTitle']}" if r['PartNumber'] else r['PartTitle']) + y
    if c == 'AASHTO':
        return f"{r['PartTitle']} – {r['CodeVersion']}" + y
    gk = r['GroupKey']
    return (f"SBC {gk[4:]} – {r['PartTitle']}" if gk.startswith('SBC-') else r['PartTitle']) + y


STATUS = lambda r: 'Superseded' if sup(r) else ('Draft' if r['DocumentType'] == 'Draft' else 'Current')
LANG = {'en': 'English', 'ar': 'Arabic', 'ar+en': 'Arabic and English'}


def tips_A(r):
    st = r['CodeName'].split(' (')[0] if r['GoverningBodyCode'] != 'EC' else r['screentip']
    body = [r['PartTitle'],
            f"Edition {r['EditionYear'] or '—'} · {r['CodeVersion'] or '—'} · {LANG.get(r['Language'], r['Language'])}",
            f"Status: {STATUS(r)}", f"Issued by: {r['GoverningBody']}"]
    return st, body


EXAMPLES = {c: next(r for r in lib_rows(c) if r['CodeKey'] == TARGET[c]) for c, _ in LIBS}
EX_SUP = {'EC': 'EC2-1-1-2002', 'AASHTO': 'AASHTO-LRFD-BDS-2020', 'SBC': 'SBC-304-2018-EN'}
EX_SUP = {c: next(r for r in lib_rows(c) if r['CodeKey'] == k) for c, k in EX_SUP.items()}
for r in list(EXAMPLES.values()) + list(EX_SUP.values()):
    assert not label_A(r).lower().endswith('.pdf')
assert all(r['label'].lower().endswith('.pdf') for r in EXAMPLES.values())

# ---- drawing ------------------------------------------------------------------------------------
def img(rel):
    with open(os.path.join(REPO, rel), 'rb') as f:
        return 'data:image/png;base64,' + base64.b64encode(f.read()).decode()


ICONS = {'EC': 'Icons/mnuEurocode/european-union.png', 'AASHTO': 'Icons/mnuAashto/aashto-seal.png',
         'SBC': 'Icons/_library/GCC/kingdom-of-saudi-arabia.png', 'folder': 'Icons/mnuRepository/folder.png'}
CSS_ICONS = ''.join(f'.i-{k}{{background-image:url({img(v)})}}' for k, v in ICONS.items())
e = html.escape
NUM = []          # (text shown, value) pairs, asserted below


def n(v):
    NUM.append(v)
    return f'<b class="n">{v}</b>'


def ribbon(names, mark=None):
    b = ''.join(f'<div class="btn{" new" if c == mark else ""}"><span class="ico i-{c}"></span><span>{e(nm)}</span><i>&#8964;</i></div>'
                for c, nm in names)
    return f'<div class="ribbon"><div class="group"><div class="btns">{b}</div><div class="glabel">Codes Library</div></div></div>'


def menu(nodes, title, open_path=(), hint=None, label=lambda r: r['label'], limit=12):
    items, shown = '', 0
    for nd in nodes:
        if shown == limit:
            items += f'<div class="mi more">… {len(nodes) - limit} more</div>'
            break
        shown += 1
        if nd[0] == 'folder':
            op = ' open' if open_path and nd[1] == open_path[0] else ''
            items += f'<div class="mi{op}"><span class="ico i-folder sm"></span><span dir="auto">{e(nd[1])}</span><b>&rsaquo;</b></div>'
        else:
            r = nd[1]
            items += f'<div class="mi{" old" if sup(r) else ""}"><span class="ico pdf sm"></span><span dir="auto">{e(label(r))}</span></div>'
    t = leaves(nodes)
    f = sum(x[0] == 'folder' for x in nodes)
    foot = f'{t} documents' + (f' in {f} folders' if f else '')
    hints = [hint] if isinstance(hint, str) else (hint or [])
    foot = f'<div class="sep"></div><div class="foot">{e(foot)}</div>' + ''.join(f'<div class="foot hint">{e(h)}</div>' for h in hints)
    out = f'<div class="menu"><div class="mtitle">{e(title)}</div>{items}{foot if title.endswith("▾") else ""}</div>'
    if open_path:
        sub = next(x for x in nodes if x[0] == 'folder' and x[1] == open_path[0])
        out += menu(sub[2], open_path[0] + ' ›', open_path[1:], label=label)
    return out


def cascade(opt, code, name, label=lambda r: r['label'], hint=None):
    m = M[opt, code]
    return f'<div class="casc">{menu(m["tree"], name + " ▾", m["path"], hint=hint, label=label)}</div>'


def stats(opt):
    return '<table class="st"><tr><th></th>' + ''.join(f'<th>{e(nm)}</th>' for _, nm in LIBS) + '</tr>' + \
        ''.join(f'<tr><td>{lab}</td>' + ''.join(f'<td>{n(M[opt, c][k])}</td>' for c, _ in LIBS) + '</tr>'
                for lab, k in [('items at the top', 'top'), ('folder levels', 'depth'), ('menus opened to reach the example', 'clicks')]) + '</table>'


def card(tag, title, body, why, rec=False):
    return (f'<section class="opt{" rec" if rec else ""}"><h3><em>{tag}</em> {e(title)}'
            f'{" <span class=badge>Recommended</span>" if rec else ""}</h3>{body}<p class="why">{why}</p></section>')


def tipbox(st, lines):
    return f'<div class="tip"><b dir="auto">{e(st)}</b>' + ''.join(f'<div dir="auto">{e(x)}</div>' for x in lines) + '</div>'


P = []
P.append('<h1>Codes Library: one form for every code menu</h1>'
         f'<p class="lede">Built from the CodeLibrary sheet as the add-in syncs it ({n(len(ROWS))} rows: Eurocode {n(len(lib_rows("EC")))}, '
         f'AASHTO {n(len(lib_rows("AASHTO")))}, SBC {n(len(lib_rows("SBC")))}) and the add-in\'s own menu rules (<code>LibraryMenuTree.cs</code>). '
         'Examples opened in every drawing: Eurocode 2 Part 1-1, AASHTO LRFD 10th edition, SBC 304 (2024). Grey rows are superseded.</p>')

# 0 · the name: who has the final word
# Inputs, read from the config sheet on 2026-12-19: each button's row LABEL (6.RibbonControls), its view's
# LABEL (5.ExportViews, the ACTION_TAG's second half) and the name typed in mbiXRibbon.Designer.cs.
SRC = {'EC': {'row': 'Eurocode (ISSUE)', 'view': 'Eurocode', 'code': 'Eurocodes'},
       'AASHTO': {'row': 'AASHTO', 'view': 'AASHTO', 'code': 'AASHTO'},
       'SBC': {'row': '', 'view': '', 'code': 'SBC'}}
RULES = {'A': ['row', 'view', 'code'], 'B': ['row', 'code'], 'C': ['code']}


def final(code, rule, row_override=None):
    src = dict(SRC[code])
    if row_override is not None:
        src['row'] = row_override
    for k in RULES[rule]:
        if src[k]:
            return src[k], k


WHO = {'row': 'the button\'s row', 'view': 'its view', 'code': 'the code'}


def rule_table(rule):
    t = '<table class="st"><tr><th></th>' + ''.join(f'<th>{nm}</th>' for _, nm in LIBS) + '</tr>'
    for lab, ov in [('today\'s sheet', None), ('after LABEL = EUROCODE on btn_Eurocode', 'EUROCODE')]:
        t += f'<tr><td>{e(lab)}</td>' + ''.join(
            '<td><b>{}</b> <span class="why">from {}</span></td>'.format(e(final(c, rule, ov if c == 'EC' else None)[0]), WHO[final(c, rule, ov if c == 'EC' else None)[1]])
            for c, _ in LIBS) + '</tr>'
    return t + '</table>'


assert final('EC', 'A', 'EUROCODE')[0] == 'EUROCODE' and final('EC', 'C', 'EUROCODE')[0] == 'Eurocodes'
P.append('<h2>Point 2 · Who sets the button\'s final name</h2>'
         '<p>Today the name is typed into the add-in\'s code: <code>mbiXaddin/mbiXRibbon.Designer.cs:581</code>, '
         '<code>this.mnuEurocode.Label = "Eurocodes";</code> (AASHTO\'s at line 590). Two places in the sheet also hold a name and are not read for '
         'a Codes button: the button\'s row in <code>6.RibbonControls</code> (<code>LABEL</code>, today <code>Eurocode (ISSUE)</code>) and its '
         'view in <code>5.ExportViews</code> (<code>V_CODES_EC</code>, <code>LABEL</code> = <code>Eurocode</code>). A rule says which of the three wins. '
         'Each table shows the name every button would show under that rule, from today\'s cells, and after the one cell is set to EUROCODE.</p><div class="row">' +
         card('A', 'The button\'s row wins, then its view, then the code',
              rule_table('A'),
              'The same order single buttons already follow (<code>RibbonControlService.ResolveDisplay</code>): the row overrides everything, and the name typed in '
              'the code is only the fallback when the sheet is empty. One rule for every button in the add-in. Any rename is a sheet edit, with no release '
              '(plan #705 part B.2). Today it would show <b>Eurocode (ISSUE)</b> until that cell is changed, so the cell is set to EUROCODE in the same step.', rec=True) +
         card('B', 'The button\'s row wins, then the code; views are not read',
              rule_table('B'),
              'Views stay names for lists only. A menu button and a list could not share a name by mistake, but the Codes buttons would follow a '
              'different order from single buttons.') +
         card('C', 'The code always wins; the sheet never renames a button',
              rule_table('C'),
              'Today\'s behaviour. EUROCODE needs a one-line code change and a release, and so does every later rename. The LABEL cells stay unread.') + '</div>')

# 1 · today
diff = ('<table class="st"><tr><th></th><th>Eurocode</th><th>AASHTO</th><th>SBC</th></tr>'
        f'<tr><td>button name</td><td>Eurocodes (in code)</td><td>AASHTO (in code)</td><td>SBC (planned, in code)</td></tr>'
        f'<tr><td>button tooltip</td><td>none (row empty)</td><td>AASHTO / issuer</td><td>planned: issuer</td></tr>'
        f'<tr><td>level 1</td><td>the code (Eurocode 0–9)</td><td>the code title</td><td>edition + language (SBC 2024 (Arabic)…)</td></tr>'
        f'<tr><td>level 2</td><td>{n(len(ec_sub) - 1)} title folders + "Superseded drafts"</td><td>none</td><td>none</td></tr>'
        f'<tr><td>superseded</td><td>a sub-folder in each code</td><td>mixed with the current edition</td><td>one folder for the whole menu</td></tr>'
        f'<tr><td>item name</td><td colspan=3>the file name, with ".pdf"; the brackets hold a reference (Eurocode) or the year (AASHTO, SBC)</td></tr>'
        f'<tr><td>item tooltip</td><td colspan=3>one line joined by "|"; the fields and their order differ per code</td></tr>'
        f'<tr><td>latest-edition line</td><td>none</td><td>none</td><td>decided 2026-12-18, not built</td></tr></table>')
P.append('<h2>1 · What each menu shows today</h2><div class="row3">' +
         ''.join(cascade('today', c, nm) for c, nm in [('EC', 'Eurocodes'), ('AASHTO', 'AASHTO'), ('SBC', 'SBC')]) +
         '</div>' + stats('today') + diff +
         '<p class="warn">Found while drawing: in SBC today the "Superseded" folder sits <b>above</b> "Municipal Requirements" and "Guides", '
         'because a folder is placed by the smallest order number inside it, and the superseded rows start at order '
         f'{n(min(order(r) for r in lib_rows("SBC") if r["UIGroup"] == "Superseded"))}.</p>')

# examples: where real documents land under each levels option
EXDOCS = [('EC2-1-1-2004', 'Eurocode 2, Part 1-1, 2004'), ('EC2-1-1-2002', 'Eurocode 2, Part 1-1, 2002 draft (superseded)'),
          ('AASHTO-LRFD-BDS-2024', 'AASHTO LRFD, 10th edition 2024'), ('AASHTO-LRFD-BDS-2020', 'AASHTO LRFD, 9th edition 2020 (superseded)'),
          ('SBC-304-2024-AR', 'SBC 304, 2024, Arabic'), ('SBC-304-2018-EN', 'SBC 304, 2018, English (superseded)'),
          ('SBC-301-2018-AR', 'SBC 301, 2018, Arabic (no 2024 yet)'), ('MOMAH-REQUIREMENTS-2024', 'Municipal requirement, 2024')]
NAMES = {'EC': 'EUROCODE', 'AASHTO': 'AASHTO', 'SBC': 'SBC'}


def where(opt, key):
    r = next(x for x in ROWS if x['CodeKey'] == key)
    c = r['GoverningBodyCode']
    p = path_to(M[opt, c]['tree'], lambda x: x['CodeKey'] == key)
    assert p is not None, (opt, key)
    lab = label_A(r) if opt in ('A', 'B') else r['label']
    root = NAMES[c] if opt in ('A', 'B') else SRC[c]['code']
    return ' › '.join([root] + list(p) + [lab])


def ex_table(opt):
    return '<table class="st paths"><tr><th>document</th><th>where it is</th></tr>' + ''.join(
        f'<tr><td>{e(d)}</td><td dir="auto">{e(where(opt, k))}</td></tr>' for k, d in EXDOCS) + '</table>'


P.append('<h2>2 · The levels: where eight real documents land</h2>'
         '<p>The same eight rows of the CodeLibrary sheet, followed through each option. "›" is one click into a folder.</p><div class="row">' +
         card('Today', 'As the menus are now', ex_table('today'), 'Each menu has its own path.') +
         card('A', 'The code, then its documents; old editions in "Superseded" inside the code', ex_table('A'),
              'Every document is two clicks away, under its own code. An old edition sits one folder below the code it replaced.', rec=True) +
         card('B', 'Today\'s folders; one "Superseded" folder per menu', ex_table('B'),
              'Current documents as today; every old edition in one folder at the end of the menu.') +
         card('C', 'Today\'s levels; "Superseded" moved to the end', ex_table('C'), 'Only SBC\'s folder order changes.') + '</div>')

# 2 · levels
P.append('<h3>The menus drawn for each option</h3><div class="row">' +
         card('A', 'The code, then its documents; old editions in a "Superseded" folder inside the code',
              '<div class="row3">' + ''.join(cascade('A', c, nm, label=label_A) for c, nm in LIBS) + '</div>' + stats('A'),
              'Same two levels everywhere: what you open is the code you want. '
              'Superseded editions stay beside the code they replace, so nothing is hidden and nothing is mixed. '
              'Matches how the files sit on Drive (code › issuer › folder, the issuer not a level: owner, 2026-12-19). '
              'The add-in draws a folder above the documents beside it, so "Superseded" is the first line of a code, as drawn; putting it last would need a code change. '
              f'Its cost: SBC opens on {n(M["A", "SBC"]["top"])} items, one per code. '
              'The session\'s own recommendation. Sheet edits only (UIGroup, UISubGroup, UIOrder).', rec=True) +
         card('B', 'Each code\'s folders as today; one "Superseded" folder at the end of every menu',
              '<div class="row3">' + ''.join(cascade('B', c, nm, label=label_A) for c, nm in LIBS) + '</div>' + stats('B'),
              'SBC\'s pattern applied to all three. The current list is short, but an old edition is far from the code it replaced. '
              'Sheet edits only.') +
         card('C', 'Keep each menu\'s own levels; only move "Superseded" to the end',
              '<div class="row3">' + ''.join(cascade('C', c, nm) for c, nm in [('EC', 'Eurocodes'), ('AASHTO', 'AASHTO'), ('SBC', 'SBC')]) + '</div>' + stats('C'),
              'The smallest change. The three menus still read differently.') + '</div>')

# 3 · item names and tooltips
ex = lambda f: ''.join(f'<div class="ex" dir="auto">{e(f(EXAMPLES[c]))}</div><div class="ex old" dir="auto">{e(f(EX_SUP[c]))}</div>' for c, _ in LIBS)
P.append('<h2>3 · Item names and tooltips</h2><div class="row">' +
         card('Chosen', 'One pattern: "number – title (year)", no ".pdf"; a four-line tooltip',
              ex(label_A) + '<div class="tips">' + ''.join(tipbox(*tips_A(EXAMPLES[c])) for c, _ in LIBS) + '</div>',
              'The year is always last, in brackets, so the edition reads the same in every menu. ".pdf" says nothing to the reader. '
              'The tooltip always has the same four lines: title; edition, reference and language; status; issuer. '
              'Source: Supabase copywriting (one term, one pattern), the writing guide the design profile names. Sheet edits only (label, screentip, supertip).', rec=True) +
         card('B', 'Keep today\'s names and tooltips',
              ex(lambda r: r['label']) + '<div class="tips">' + ''.join(tipbox(EXAMPLES[c]['screentip'], [EXAMPLES[c]['supertip']]) for c, _ in LIBS) + '</div>',
              'No change. The edition is written three different ways, and ".pdf" ends every name.') + '</div>')

# 4 · source and latest-edition lines
# Inputs: each code's issuer and its newest published edition, as the owner would write them in the row.
# Sources: CEN publishes the second-generation Eurocodes from 2023 (EN 1990:2023 first); AASHTO LRFD BDS 10th edition, 2024;
# SBC 2024, Ministerial Decision 181 of 31/12/2024 (#705, 2026-12-18).
PUB = {'EC': ('European Committee for Standardization (CEN)', 'Second-generation Eurocodes', 2023),
       'AASHTO': ('American Association of State Highway and Transportation Officials', '10th Edition', 2024),
       'SBC': ('Saudi Building Code National Committee', 'SBC 2024', 2024)}


def lines(c, auto=True, joined=False):
    who, ed, year = PUB[c]
    missing = year > latest[c]
    l2 = f'Latest edition: {ed} ({year})' + (' · not in this library' if (missing and auto) else '')
    return [f'Source: {who} · ' + l2] if joined else [f'Source: {who}', l2]


assert [c for c, _ in LIBS if PUB[c][2] > latest[c]] == ['EC']
P.append('<h2>4 · The source and latest-edition lines</h2>'
         f'<p>Your answer: a line for the source, and the latest edition, so a newer edition missing from the library is not forgotten. '
         f'Newest edition held today: Eurocode {n(latest["EC"])}, AASHTO {n(latest["AASHTO"])}, SBC {n(latest["SBC"])}. '
         f'Newest published: Eurocode {n(PUB["EC"][2])}, AASHTO {n(PUB["AASHTO"][2])}, SBC {n(PUB["SBC"][2])}.</p><div class="row">' +
         card('A', 'Two grey lines under the count; the add-in adds "not in this library" itself',
              '<div class="row3">' + ''.join(cascade('A', c, nm, label=label_A, hint=lines(c)) for c, nm in [('EC', 'EUROCODE'), ('AASHTO', 'AASHTO'), ('SBC', 'SBC')]) + '</div>',
              'The button\'s row holds three cells you write: the source, the latest edition\'s name, and its year. The add-in compares that year with the newest '
              'edition in the menu, and adds "· not in this library" when the library is behind. When you upload the new edition, the mark goes away by itself. '
              'Extends the decision of 2026-12-18 («Own grey line under the count»). Built in the same code PR as point 2.', rec=True) +
         card('B', 'Two grey lines; you write all of it, the mark included',
              '<div class="row3">' + ''.join(cascade('A', c, nm, label=label_A, hint=lines(c)) for c, nm in [('EC', 'EUROCODE'), ('AASHTO', 'AASHTO'), ('SBC', 'SBC')]) + '</div>',
              'Two cells of free text. Looks the same today, but the mark stays until you edit the cell, even after the new edition is uploaded.') +
         card('C', 'One line holding both',
              '<div class="row3">' + ''.join(cascade('A', c, nm, label=label_A, hint=lines(c, joined=True)) for c, nm in [('EC', 'EUROCODE'), ('AASHTO', 'AASHTO'), ('SBC', 'SBC')]) + '</div>',
              'Shorter, but a long issuer name widens the whole menu (see AASHTO).') + '</div>')

BODY = '\n'.join(P)

# every number on the page that is not inside code/cite must be one the model produced
plain = re.sub(r'<(code|cite|time)>.*?</\1>', '', BODY, flags=re.S)
plain = re.sub(r'<[^>]+>', ' ', plain)
for v in NUM:
    assert str(v) in plain, v

CSS = open(os.path.join(os.path.dirname(__file__), 'page.css'), encoding='utf-8').read()
OVER = open(os.path.join(os.path.dirname(__file__), 'overlap.js'), encoding='utf-8').read()
open(OUT, 'w', encoding='utf-8').write(
    f'<!DOCTYPE html><html lang="en"><head><meta charset="utf-8"><title>Codes Library: one form</title><meta name="claude:search" content="A decision page comparing how three code-library menus in an Excel ribbon look today and how they could share one form. Each option draws the menus, their folders, item names, tooltips and a latest-edition line side by side, with counts. Also answers where a ribbon button name comes from."><meta name="viewport" content="width=device-width">'
    f'<style>{CSS}{CSS_ICONS}</style></head><body>{BODY}<script>{OVER}</script></body></html>')

for opt in ('today', 'A', 'B', 'C'):
    print(opt, {c: (M[opt, c]['top'], M[opt, c]['depth'], M[opt, c]['clicks']) for c, _ in LIBS})
print('latest', latest, 'sbc today top', sbc_today)
