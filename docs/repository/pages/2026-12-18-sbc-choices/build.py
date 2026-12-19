# Builds the SBC choices page (#705 / study #707 stage 3). Icons are the repo's own PNGs, embedded.
import base64, os, sys

REPO = sys.argv[1]
OUT = sys.argv[2]

def img(rel):
    with open(os.path.join(REPO, rel), 'rb') as f:
        return 'data:image/png;base64,' + base64.b64encode(f.read()).decode()

ICONS = {'i-eu':'Icons/mnuEurocode/european-union.png','i-aa':'Icons/mnuAashto/aashto-seal.png',
 'i-map':'Icons/_library/GCC/kingdom-of-saudi-arabia.png','i-pin':'Icons/_library/GCC/saudi-arabia.png',
 'i-flag':'Icons/_library/GCC/saudi-arabia (1).png','i-folder':'Icons/mnuRepository/folder.png'}
ICON_CSS = ''.join(f'.{k}{{background-image:url({img(v)})}}' for k,v in ICONS.items())
EU, AA, MAP, MAPPIN, FLAG, FOLDER = 'i-eu','i-aa','i-map','i-pin','i-flag','i-folder'

def ribbon(group_label, buttons, note=''):
    b = ''.join(
        f'<div class="btn{" new" if n else ""}"><span class="ico {src}"></span><span>{lab}</span><i>&#8964;</i></div>'
        for src, lab, n in buttons)
    return (f'<div class="ribbon"><div class="group"><div class="btns">{b}</div>'
            f'<div class="glabel">{group_label}</div></div>{note}</div>')

def ribbon_groups(groups):
    out = ''
    for label, buttons in groups:
        b = ''.join(f'<div class="btn{" new" if n else ""}"><span class="ico {src}"></span><span>{lab}</span><i>&#8964;</i></div>' for src, lab, n in buttons)
        out += f'<div class="group"><div class="btns">{b}</div><div class="glabel">{label}</div></div>'
    return f'<div class="ribbon">{out}</div>'

CODES = [(EU, 'Eurocodes', False), (AA, 'AASHTO', False)]

def menu(rows, footer_lines, combined=None):
    items = ''.join(f'<div class="mi"><span class="ico {FOLDER} sm"></span><span>{r}</span><b>&rsaquo;</b></div>' for r in rows)
    foot = ''
    if combined:
        foot = f'<div class="sep"></div><div class="foot">{combined}</div>'
    else:
        foot = '<div class="sep"></div>' + ''.join(f'<div class="foot{" hint" if i else ""}">{t}</div>' for i, t in enumerate(footer_lines))
    return f'<div class="menu">{items}{foot}</div>'

SBC_FOLDERS = ['SBC 2024 (Arabic)', 'SBC 2018 (Arabic)', 'SBC 2018 (English)', 'Requirements', 'Additions']
COUNT = '63 documents in 5 folders'
HINT = 'Latest available: SBC 2024'

def card(tag, title, body, why, rec=False):
    return (f'<section class="opt{" rec" if rec else ""}"><h3><em>{tag}</em> {title}'
            f'{" <span class=badge>Recommended</span>" if rec else ""}</h3>{body}<p class="why">{why}</p></section>')

parts = []

parts.append('<h2>1 · Where the SBC button goes</h2><div class="row">' +
    card('A', 'Beside Eurocodes and AASHTO, in Codes Library',
         ribbon('Codes Library', CODES + [(MAP, 'SBC', True)]),
         'SBC is a building code, the same kind as the other two. It reuses AASHTO\'s pattern: one codes table (the CodeLibrary sheet, GoverningBodyCode = SBC), one filtered view, and one button built like mnuAashto. It needs no new library slot, so the 12 slots stay for the four libraries after it.', True) +
    card('B', 'In a new group, Libraries',
         ribbon_groups([('Codes Library', CODES), ('Libraries', [(MAP, 'SBC', True)])]),
         'The first of the 12 slots. It puts a code in a different group from Eurocodes and AASHTO.') +
    '</div>')

parts.append('<h2>2 · The button\'s name</h2><div class="row">' +
    card('A', 'SBC', ribbon('Codes Library', CODES + [(MAP, 'SBC', True)]),
         'Short like AASHTO. It is the code\'s own abbreviation, used on sbc.gov.sa and on every part (SBC 201 … SBC 1102).', True) +
    card('B', 'Saudi Code', ribbon('Codes Library', CODES + [(MAP, 'Saudi Code', True)]),
         'Says the country. It wraps to two lines on a large button.') +
    card('C', 'Saudi Building Code', ribbon('Codes Library', CODES + [(MAP, 'Saudi Building<br>Code', True)]),
         'The full name. It takes two lines and the widest button in the group.') +
    '</div>')

parts.append('<h2>3 · The icon</h2><div class="row">' +
    card('A', 'The Kingdom\'s map', ribbon('Codes Library', CODES + [(MAP, 'SBC', True)]),
         'Plain and readable at 32 px. It is the repo\'s own icon (Icons/_library/GCC/kingdom-of-saudi-arabia.png).', True) +
    card('B', 'The map with a pin', ribbon('Codes Library', CODES + [(MAPPIN, 'SBC', True)]),
         'The same map with a location mark (Icons/_library/GCC/saudi-arabia.png).') +
    card('C', 'The flag', ribbon('Codes Library', CODES + [(FLAG, 'SBC', True)]),
         'Matches the EU flag on Eurocodes. But the Saudi flag carries the Shahada, and its use in commercial marks is restricted, so it is not recommended.') +
    '</div>')

parts.append('<h2>4 · The latest-edition line (text from the button\'s row in the sheet)</h2><div class="row">' +
    card('A', 'Its own line under the count', '<div class="mwrap">' + ribbon('Codes Library', CODES + [(MAP, 'SBC', True)]) + menu(SBC_FOLDERS, [COUNT, HINT]) + '</div>',
         'Two separate lines, both in grey like today\'s count. Your sentence stands alone and is never cut. A row with no hint text shows only the count, as today.', True) +
    card('B', 'One line with the count', '<div class="mwrap">' + ribbon('Codes Library', CODES + [(MAP, 'SBC', True)]) + menu(SBC_FOLDERS, [], COUNT + ' · ' + HINT) + '</div>',
         'Shorter, but a long sentence widens the whole menu.') +
    card('C', 'Above the count, in the normal text colour', '<div class="mwrap">' + ribbon('Codes Library', CODES + [(MAP, 'SBC', True)]) + menu(SBC_FOLDERS, [HINT.replace('Latest', '<strong>Latest') + '</strong>', COUNT]).replace('class="foot hint"', 'class="foot grey"').replace('<div class="foot">', '<div class="foot dark">', 1) + '</div>',
         'Stands out more. The ribbon\'s disabled lines are grey, so a dark line reads as clickable when it is not.') +
    '</div>')

html = f'''<!DOCTYPE html><html lang="en"><head><meta charset="utf-8"><title>SBC button: placement, name, icon, latest-edition line</title>
<meta name="viewport" content="width=device-width, initial-scale=1">
<style>
:root{{--bg:#f5f5f5;--card:#fff;--ink:#242424;--sub:#616161;--line:#e0e0e0;--acc:#0f6cbd}}
@media (prefers-color-scheme:dark){{:root{{--bg:#1f1f1f;--card:#292929;--ink:#f0f0f0;--sub:#adadad;--line:#3d3d3d;--acc:#479ef5}}}}
body{{margin:0;font:14px/1.5 "Segoe UI",system-ui,sans-serif;background:var(--bg);color:var(--ink)}}
main{{max-width:1180px;margin:0 auto;padding:24px}}
h1{{font-size:22px;margin:0 0 4px}} .lead{{color:var(--sub);margin:0 0 20px}}
h2{{font-size:17px;margin:28px 0 10px}}
.row{{display:grid;grid-template-columns:repeat(auto-fit,minmax(360px,1fr));gap:14px}}
.opt{{background:var(--card);border:1px solid var(--line);border-radius:8px;padding:14px}}
.opt.rec{{border-color:var(--acc);box-shadow:0 0 0 1px var(--acc) inset}}
.opt h3{{font-size:15px;margin:0 0 10px}} .opt h3 em{{font-style:normal;color:var(--acc);font-weight:700}}
.badge{{font-size:11px;background:var(--acc);color:#fff;border-radius:10px;padding:1px 8px;margin-left:6px;vertical-align:2px}}
.why{{color:var(--sub);margin:10px 0 0;font-size:13px}}
/* ribbon drawn light, as Office draws it */
.ribbon{{display:flex;background:#fff;border:1px solid #d1d1d1;border-radius:4px;padding:4px 2px 0;color:#242424;width:max-content;max-width:100%}}
.group{{display:flex;flex-direction:column;border-right:1px solid #e1e1e1;padding:0 6px}}
.btns{{display:flex;gap:2px;align-items:flex-start;min-height:86px}}
.btn{{display:flex;flex-direction:column;align-items:center;width:64px;padding:3px 2px;border-radius:3px;text-align:center;font-size:12px;line-height:1.2}}
.btn.new{{outline:2px dashed #0f6cbd;outline-offset:-2px}}
.ico{{display:block;flex:none;background:center/contain no-repeat}} .btn .ico{{width:32px;height:32px;margin-bottom:3px}} .ico.sm{{width:16px;height:16px}}
.btn i{{font-style:normal;font-size:10px;color:#616161}}
.glabel{{font-size:11px;color:#616161;text-align:center;padding:2px 0 3px}}
.mwrap{{position:relative;padding-bottom:6px}}
.menu{{text-align:left;white-space:nowrap;margin:2px 0 0 16px;background:#fff;color:#242424;border:1px solid #c7c7c7;border-radius:6px;box-shadow:0 4px 12px rgba(0,0,0,.18);width:max-content;padding:4px 0;font-size:13px}}
.mi{{display:flex;justify-content:flex-start;align-items:center;gap:8px;padding:5px 12px}} .mi img{{width:16px;height:16px}} .mi span:not(.ico){{flex:1;text-align:left}} .mi b{{color:#616161;font-weight:400;padding-left:18px}}
.sep{{height:1px;background:#e0e0e0;margin:4px 0}}
.foot{{padding:4px 12px 4px 36px;color:#8a8a8a}} .foot.dark{{color:#242424}} .foot.grey{{color:#8a8a8a}}
footer{{color:var(--sub);font-size:12px;margin-top:28px}}
#overlap{{display:none}}
{ICON_CSS}
</style></head><body><main>
<h1>Saudi Code (SBC): placement, name, icon and the latest-edition line</h1>
<p class="lead">Plan #705, part B, library 1. The recommended option comes first in each section and is framed in blue. The dashed frame marks the new button. Numbers come from your folder: 63 SBC documents. The folder names are proposals, built from your sub-folders.</p>
{''.join(parts)}
<footer>Icons are the repo's own files under Icons/. The menu is drawn like today's library menu, including the "documents in folders" count line from #726. Builder: docs/repository/pages/2026-12-18-sbc-choices/build.py.</footer>
<div id="overlap"></div>
</main>
<script>
// Overlap check (mbi-ask): every label inside each drawing must stay inside its card and not overlap a sibling.
(function(){{
  const bad=[];
  document.querySelectorAll('.opt').forEach((c,ci)=>{{
    const cr=c.getBoundingClientRect();
    c.querySelectorAll('.btn span,.mi span,.foot,.glabel').forEach(e=>{{
      const r=e.getBoundingClientRect();
      if(r.right>cr.right+1||r.left<cr.left-1) bad.push('card '+ci+': "'+e.textContent.trim()+'" runs past its card');
    }});
    const labs=[...c.querySelectorAll('.btn')];
    for(let i=0;i<labs.length;i++)for(let j=i+1;j<labs.length;j++){{
      const a=labs[i].getBoundingClientRect(),b=labs[j].getBoundingClientRect();
      if(a.left<b.right&&b.left<a.right&&a.top<b.bottom&&b.top<a.bottom) bad.push('card '+ci+': buttons overlap');
    }}
  }});
  const o=document.getElementById('overlap'); o.textContent=JSON.stringify(bad); window.__overlap=bad;
}})();
</script></body></html>'''

with open(OUT, 'w', encoding='utf-8') as f:
    f.write(html)
print('written', OUT, len(html))
