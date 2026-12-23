"""Captures concept v26's Cage, as drawn, for 1299c's concept check (#1644): the window at the gallery's two sizes, and
the type row's boxes and styles, read from the page.

python -I -X utf8 capture_v26_cage.py <v26.html> <out folder>

Based on #1377 task 3's capture_v26.py (docs/rebarx/pages/2026-12-22-grid-look/task3/concept-check/capture_v26.py at
7f3c4f0e). v26 opens on its first-open screen, so the script presses «Recognize this workbook», then «Cage» in its nav,
and v26 shows P1, its first type. The window is drawn at 1100 x 640 and 600 x 400 CSS px, the gallery's two sizes, at
1.5, the display scale of the gallery's pictures. v26 sizes its window from the viewport (v26.html line 32: the stage's
width, and the viewport's height less 90, at least 600), so the script sets the window's own width and height instead,
and v26's ResizeObserver (line 390) lays it out for that width: wide at 1100 (sidebar and pane open), narrow at 600
(sidebar hidden, pane closed). Clay is v26's default look; light at both sizes, and dark at 1100 x 640. v26's review
pins are hidden. Out: v26-cage-<scheme>-<size>.png, and v26-cage-row.json with the row's boxes in CSS px (the page's
coordinates; the window's left top is subtracted) and the computed styles the checklist names.
"""
import json
import os
import pathlib
import sys

from playwright.sync_api import sync_playwright

src, out = pathlib.Path(sys.argv[1]).resolve(), sys.argv[2]
os.makedirs(out, exist_ok=True)
SIZES = ((1100, 640), (600, 400))

READ = r"""() => {
  const win = document.querySelector('#win').getBoundingClientRect();
  const box = el => { const r = el.getBoundingClientRect();
    return {x: +(r.left - win.left).toFixed(2), y: +(r.top - win.top).toFixed(2), w: +r.width.toFixed(2), h: +r.height.toFixed(2)}; };
  const st = (el, keys) => { const s = getComputedStyle(el); const o = {}; keys.forEach(k => o[k] = s.getPropertyValue(k)); return o; };
  const row = document.querySelector('#v15types');
  const label = row.querySelector('.sub');
  const group = row.querySelector('.seg15');
  const range = document.createRange(); range.selectNodeContents(label);
  const lr = range.getBoundingClientRect();
  const card = document.querySelector('#main .card');
  const subs = card ? [...card.querySelectorAll('.sub')].filter(e => e.offsetParent).slice(0, 2) : [];
  return {
    window: {w: +win.width.toFixed(2), h: +win.height.toFixed(2), layout: document.querySelector('#win').dataset.w,
             pane: document.querySelector('#win').dataset.pane, side: document.querySelector('#win').dataset.side},
    title: (document.querySelector('#title') || {}).textContent || '',
    crumb: (document.querySelector('#crumb') || {}).textContent || '',
    main: box(document.querySelector('#main')),
    mainStyle: st(document.querySelector('#main'), ['padding-left', 'padding-top', 'font-size', 'font-family']),
    winStyle: st(document.querySelector('#win'), ['font-size', 'font-family', 'line-height']),
    row: Object.assign(box(row), st(row, ['gap', 'align-items', 'flex-wrap', 'margin-bottom'])),
    label: Object.assign(box(label), {text: label.textContent, textBox: {x: +(lr.left - win.left).toFixed(2), y: +(lr.top - win.top).toFixed(2), w: +lr.width.toFixed(2), h: +lr.height.toFixed(2)}},
                         st(label, ['color', 'font-size', 'font-weight', 'font-family', 'line-height'])),
    group: Object.assign(box(group), st(group, ['border-top-width', 'border-top-color', 'border-top-left-radius', 'background-color'])),
    buttons: [...group.querySelectorAll('button')].map(b => Object.assign(box(b), {text: b.textContent, pressed: b.getAttribute('aria-pressed')},
                         st(b, ['color', 'background-color', 'font-size', 'font-weight', 'padding-left', 'padding-right', 'padding-top', 'padding-bottom', 'line-height']))),
    next: (() => { const n = row.nextElementSibling; return n ? Object.assign(box(n), {cls: n.className, text: n.textContent.trim().slice(0, 80)}) : null; })(),
    cardSubs: subs.map(e => Object.assign(box(e), {text: e.textContent.trim().slice(0, 120)}, st(e, ['color', 'font-size']))),
  };
}"""


def press(page, text):
    page.get_by_role("button", name=text, exact=True).first.click()
    page.wait_for_timeout(300)


def size_window(page, w, h):
    page.set_viewport_size({"width": w, "height": h})
    page.evaluate("""([w, h]) => { const W = document.querySelector('#win');
      W.style.setProperty('width', w + 'px', 'important'); W.style.setProperty('max-width', 'none', 'important');
      W.style.setProperty('height', h + 'px', 'important'); W.style.setProperty('min-height', '0', 'important'); }""", [w, h])
    page.wait_for_timeout(600)


rows = {}
with sync_playwright() as p:
    browser = p.chromium.launch(channel="msedge")
    for scheme, sizes in (("light", SIZES), ("dark", SIZES[:1])):
        page = browser.new_page(viewport={"width": 1100, "height": 730}, device_scale_factor=1.5, color_scheme=scheme)
        page.goto(src.as_uri())
        page.wait_for_timeout(500)
        press(page, "Recognize this workbook")
        press(page, "Cage")
        page.add_style_tag(content=".rvlayer{display:none!important}header.demo{display:none!important}"
                                   ".stage{padding:0!important;min-height:0!important;justify-content:flex-start!important}")
        for w, h in sizes:
            size_window(page, w, h)
            win = page.locator("#win")
            name = "v26-cage-%s-%dx%d" % (scheme, w, h)
            win.screenshot(path=os.path.join(out, name + ".png"))
            rows[name] = page.evaluate(READ)
            r = rows[name]
            print(name, r["window"], "| title:", r["title"], "| label", r["label"]["textBox"], "| group", {k: r["group"][k] for k in ("x", "y", "w", "h")},
                  "| buttons", [(b["text"], b["x"], b["w"], b["pressed"]) for b in r["buttons"]])
        page.close()
    browser.close()
with open(os.path.join(out, "v26-cage-row.json"), "w", encoding="utf-8", newline="\n") as f:
    json.dump(rows, f, indent=1, ensure_ascii=False)
