# Builds the "inactive files in Developer mode" page (Xadd-in #705, finding #1008).
#
#   python -I -X utf8 build.py <codes.tsv> <views.json> <out.html>
#
# The model is the CodeLibrary table as the add-in syncs it (its published TSV, SRC_EUROCODE_LIBRARY in
# 3.DataSource), the seven Codes views' WHERE_FILTERs as 5.ExportViews holds them (views.json), and a port of
# LibraryMenuTreeBuilder's ordering and LibraryMenuFooter's count line (mbiXaddin/Core/UI/LibraryMenuTree.cs).
# Every count on the page is computed here from the rows and asserted before the page is written.
import csv, html, json, re, sys

TSV, VIEWS, OUT = sys.argv[1], sys.argv[2], sys.argv[3]
ROWS = list(csv.DictReader(open(TSV, encoding='utf-8'), delimiter='\t'))
VIEW = json.load(open(VIEWS, encoding='utf-8'))  # [[label, column, value], ...] from WHERE_FILTER col='value'
BIG = 10 ** 9
E = html.escape
SHOWN = []  # every number written on the page, with the value it came from


def active(r):
    return r['IsActive'].strip().upper() in ('TRUE', '1')


def order(r):
    try:
        return int(r['UIOrder'])
    except ValueError:
        return BIG


def g(r, c):
    v = (r.get(c) or '').strip()
    return v or None


# ---- the add-in's tree, ported (BuildTree: groups by UIGroup then UISubGroup) ---------------------------
def tree(rows, cols=('UIGroup', 'UISubGroup')):
    if not cols:
        return [('leaf', r) for r in sorted(rows, key=lambda r: (order(r), (g(r, 'label') or '').lower()))]
    col, rest = cols[0], cols[1:]
    named, loose = {}, []
    for r in rows:
        v = g(r, col)
        (named.setdefault(v.lower(), (v, []))[1] if v else loose).append(r)
    out = [('folder', n, tree(rs, rest)) for n, rs in
           sorted(named.values(), key=lambda t: (min(order(r) for r in t[1]), t[0].lower()))]
    return out + [('leaf', r) for r in sorted(loose, key=lambda r: (order(r), (g(r, 'label') or '').lower()))]


def leaves(nodes):
    return sum(1 if n[0] == 'leaf' else leaves(n[2]) for n in nodes)


def count_line(nodes):  # LibraryMenuFooter.Text
    d, f = leaves(nodes), sum(1 for n in nodes if n[0] == 'folder')
    if d <= 0:
        return None
    s = f"{d:,} document{'s' if d != 1 else ''}"
    return s + (f" in {f:,} folder{'s' if f != 1 else ''}" if f > 0 else '')


def show(n, value):
    assert n == value, (n, value)
    SHOWN.append(n)
    return f'{n:,}'


# ---- per library ---------------------------------------------------------------------------------------
libs = []
for label, col, val in VIEW:
    rs = [r for r in ROWS if (r.get(col) or '').strip() == val]
    act = [r for r in rs if active(r)]
    libs.append(dict(label=label, rows=rs, act=act, ina=len(rs) - len(act),
                     user=count_line(tree(act)), dev=count_line(tree(rs)),
                     user_tree=tree(act), dev_tree=tree(rs)))

total_ina = sum(l['ina'] for l in libs)
by = {l['label']: l for l in libs}
assert by['AASHTO']['ina'] == 176 and by['Eurocode']['ina'] == 14 and by['RICS']['ina'] == 1, \
    [(l['label'], l['ina']) for l in libs]   # the counts posted on #1008 (comment 7882422787)

# ---- the drawn menu: Eurocode > Eurocode 2, as each option draws it -------------------------------------
ec2 = next(n for n in by['Eurocode']['dev_tree'] if n[0] == 'folder' and n[1] == 'Eurocode 2')
sup = next(n for n in ec2[2] if n[0] == 'folder' and n[1] == 'Superseded')
ec2_active = [n[1] for n in ec2[2] if n[0] == 'leaf']
ec2_inactive = [n[1] for n in sup[2]]
assert all(active(r) for r in ec2_active) and not any(active(r) for r in ec2_inactive)
assert len(ec2_inactive) == 2


def pdf_icon(cross=False):
    x = ('<line x1="2" y1="14" x2="14" y2="2" stroke="#c42b1c" stroke-width="2"/>' if cross else '')
    op = '0.45' if cross else '1'
    return (f'<svg class="ic" viewBox="0 0 16 16" width="16" height="16" aria-hidden="true"><g opacity="{op}">'
            '<path d="M3 1h7l3 3v11H3z" fill="#fff" stroke="#6b6b6b"/>'
            '<rect x="4" y="8" width="8" height="4" fill="#c42b1c"/></g>' + x + '</svg>')


def folder_icon():
    return ('<svg class="ic" viewBox="0 0 16 16" width="16" height="16" aria-hidden="true">'
            '<path d="M1 3h5l1 2h8v9H1z" fill="#f2c55c" stroke="#c99a2e"/></svg>')


def item(r, mode):
    lab = E(g(r, 'label'))
    if active(r):
        return f'<div class="mi">{pdf_icon()}<span class="lb">{lab}</span></div>'
    if mode == 'A':
        return f'<div class="mi">{pdf_icon()}<span class="lb">{lab} · not active</span></div>'
    if mode == 'B':
        return (f'<div class="mi big">{pdf_icon()}<span class="lb"><b>{lab}</b>'
                f'<span class="ds">Not active · shown in Developer mode</span></span></div>')
    return f'<div class="mi">{pdf_icon(cross=True)}<span class="lb">{lab}</span></div>'


def menu(mode, footer_line):
    sub = ''.join(item(r, mode) for r in ec2_inactive)
    main = ''.join(item(r, mode) for r in ec2_active)
    return (f'<div class="menus"><div class="menu">'
            f'<div class="mi sel">{folder_icon()}<span class="lb">Superseded</span><span class="ar">›</span></div>'
            f'{main}<div class="sep"></div><div class="mi dis"><span class="ic"></span>'
            f'<span class="lb">{E(footer_line)}</span></div></div>'
            f'<div class="menu sub">{sub}</div></div>')


dev_ec = by['Eurocode']
user_line, dev_line = dev_ec['user'], dev_ec['dev']
FOOT_DEV = f"{dev_line} · {dev_ec['ina']} not active"
assert user_line == f"{show(len(dev_ec['act']), 50)} documents in 10 folders", user_line
assert dev_line == f"{show(len(dev_ec['rows']), 64)} documents in 10 folders", dev_line

# ---- page -----------------------------------------------------------------------------------------------
rowsT = ''.join(
    f"<tr><td>{E(l['label'])}</td><td>{show(len(l['act']), len(l['act']))}</td>"
    f"<td>{show(l['ina'], l['ina'])}</td><td>{E(l['user'] or 'No documents found.')}</td>"
    f"<td>{E((l['dev'] or '') + (' · ' + str(l['ina']) + ' not active' if l['ina'] else ''))}</td></tr>"
    for l in libs)

opt = lambda k, title, rec, body, mock: (
    f'<section class="opt{" rec" if rec else ""}" id="q1{k}"><h3><em>{k}</em> {E(title)}'
    f'{" <span class=badge>Recommended</span>" if rec else ""}</h3>{mock}{body}</section>')

q1 = ''.join([
    opt('A', 'Words after the name: " · not active"', True,
        '<p class="why">The only mark that is words beside the name on every layout: a ribbon menu item has one '
        'font, so "a different style" can only be different words. It repeats the footer\'s own mark, '
        '<code>" · not in this library"</code> (#707, <code>LibraryMenuFooter.NotInLibrary</code>), so the two '
        'read as one family. The tooltip adds: "Not active. Shown because Developer mode is on." The item stays '
        'clickable, so a developer can check its file before turning it on. Source: the owner\'s words <span dir="rtl" lang="ar">«يكتب جنبه»</span> '
        '(write it beside it) and the #707 precedent.</p>',
        menu('A', FOOT_DEV)),
    opt('B', 'A second line under the name', False,
        '<p class="why">Office draws a description line only when the menu\'s items are Large. All seven Codes '
        'menus are <code>Nested</code> (regular size), so Developer mode would have to switch them to Large: '
        'every row gets taller and the developer no longer sees the menu users see.</p>',
        menu('B', FOOT_DEV)),
    opt('C', 'A struck-out icon, no words', False,
        '<p class="why">Compact, but no words: the owner asked for writing beside the name, and the design '
        'profile pairs every icon with text (Supabase governs what each icon means). The icon is a bitmap per '
        'row, so a new image enters <code>Icons/</code>.</p>',
        menu('C', FOOT_DEV)),
])

q2 = ''.join([
    '<section class="opt rec" id="q2A"><h3><em>A</em> A new role, <code>MENU_ACTIVE</code>; until it is tagged, '
    'the column named <code>IsActive</code> <span class=badge>Recommended</span></h3>'
    '<p class="why">The menu finds its other columns by role (rename-safe), and this one joins them. A build that '
    'does not know a new role refuses the cell (#707, <code>SchemaRuleEntity.MENU_EDITION_YEAR</code>), so the '
    'sheet is tagged only after a release carries it. Until then the column named <code>IsActive</code> is used, '
    'so the development build works the day it merges and users are covered by the next release.</p></section>',
    '<section class="opt" id="q2B"><h3><em>B</em> The new role only</h3><p class="why">Nothing changes until a '
    'release carries the role and the sheet is tagged. The owner can check it in Excel only after a release.</p>'
    '</section>',
    '<section class="opt" id="q2C"><h3><em>C</em> The column named <code>IsActive</code> only, no role</h3>'
    '<p class="why">Works at once, but a renamed column silently turns the filter off. Every other menu column is '
    'found by role.</p></section>',
])

ina_aashto = by['AASHTO']['ina']
q3 = ''.join([
    f'<section class="opt rec" id="q3A"><h3><em>A</em> Hide them from users now, through the sheet '
    f'<span class=badge>Recommended</span></h3><p class="why">Add <code>AND IsActive IN (1,\'1\',\'TRUE\','
    f'\'true\')</code> to the seven <code>V_CODES_*</code> filters in <code>5.ExportViews</code>, the same test '
    f'<code>V_DIESEL_*</code> already uses. Released builds read it at their next sync, with no release. Users\' '
    f'AASHTO menu goes from {show(len(by["AASHTO"]["rows"]), 179)} files to {show(len(by["AASHTO"]["act"]), 3)}. '
    f'The filter also hides them from developers, so it comes out of the views again when the release that '
    f'carries this change is out.</p></section>',
    f'<section class="opt" id="q3B"><h3><em>B</em> Wait for the release</h3><p class="why">Users keep seeing all '
    f'{show(total_ina, 191)} inactive files ({show(ina_aashto, 176)} of them AASHTO) until the release that '
    f'carries this change.</p></section>',
])

page = f'''<!DOCTYPE html><html lang="en"><head><meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1"><title>Inactive files in Developer mode</title>
<meta name="claude:search" content="A decision page comparing three ways to mark inactive library files in an Excel ribbon menu shown in Developer mode. It draws each option as a ribbon menu with real document names, gives the menu counts before and after, and lists the recommended choice first.">
<style>{open('page.css', encoding='utf-8').read()}</style></head><body>
<header><h1>Inactive files in Developer mode</h1>
<p class="lead">Xadd-in #705 · finding #1008 · 20 December 2026. The owner asked: <span dir="rtl" lang="ar">«محتوى الازرار يبان فى حالة developer ويكتب جنبه بخط انه مش active»</span>. Every count here is computed from the CodeLibrary sheet as the add-in syncs it
({len(ROWS)} rows).</p></header><main>
<h2>What users see today</h2>
<p>Nothing drops an inactive row: not the sync, not the views, not the menu (#1008). So users already see them.
With the change, users see only active rows and developers see every row, each inactive one marked.</p>
<table class="st"><tr><th>Button</th><th>Active</th><th>Not active</th><th>Footer for users, after</th>
<th>Footer in Developer mode, after</th></tr>{rowsT}</table>
<h2>Question 1 · The mark beside an inactive file</h2>
<p>Drawn here, not a screenshot: Eurocode › Eurocode 2, its Superseded folder open. Real labels from the sheet.</p>
<div class="one">{q1}</div>
<h2>Question 2 · How the menu knows which column says "active"</h2><div class="row">{q2}</div>
<h2>Question 3 · Users, until the release</h2><div class="row">{q3}</div>
</main><script>{open('overlap.js', encoding='utf-8').read()}</script></body></html>'''

for n in SHOWN:
    assert f'{n:,}' in page, n
open(OUT, 'w', encoding='utf-8').write(page)
print('libs:', [(l['label'], len(l['act']), l['ina']) for l in libs])
print('Q1: A " · not active" | B second line (Large only) | C struck icon')
print('Q3 A: AASHTO users', len(by['AASHTO']['rows']), '->', len(by['AASHTO']['act']), '; inactive total', total_ina)
