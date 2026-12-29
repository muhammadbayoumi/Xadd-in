"""The owner's answer of 2026-12-29 drawn: grey bars, and what is selected in the theme's colour. It draws on index.html, which build.py made.

usage: python -X utf8 grey.py
"""
import json
import os
import pathlib

from playwright.sync_api import sync_playwright

from colour import BLIND, contrast, difference, hexed, over, rgb
from options import LOOKS, MARGIN, NAMES, WASH

PAGE = pathlib.Path(__file__).resolve().parent.parent
HEADS = {"today": ("Today", "Rust bars, magenta spiral, teal rings"),
         "G": ("Grey, nothing selected", "Main bars darkest, spiral lightest"),
         "G1": ("1 · Selected bars in the theme's colour", "Only inside the zone, 0 to 3 m"),
         "G2": ("2 · Light band over the zone", "The bars stay grey under it")}


def greys(look, page, paper, concrete, pick):
    """Main bars and rings are Oxygen's two quiet inks. The spiral is the faintest grey that keeps 3.10:1 on the paper, on the concrete's fill (3.60:1 in dark, #149 stage 6) and on the band over it."""
    ground = over(concrete, paper, WASH)
    # The band as #2914 draws it at 90b37592.
    dark = look.endswith("dark")
    band = over(pick, over(concrete if dark else paper, ground, .65 if dark else .85), .15)
    main, ring = page["--color-muted-foreground"], page["--color-tertiary-foreground"]
    step = 1 if contrast(paper, "#ffffff") < contrast(paper, "#000000") else -1
    spiral = ring
    while True:
        near = hexed([max(0, min(255, v + step)) for v in rgb(spiral)[0]])
        if min(contrast(near, paper), contrast(near, band), contrast(near, ground) * (MARGIN / 3.60 if dark else 1)) < MARGIN:
            break
        spiral = near
    return ground, band, main, ring, spiral


SCRIPT = """([looks, heads]) => {
  const plain = drawing;
  let zones = 0;
  window.greyBoard = (look) => {
    const set = looks[look], at = DATA.looks[look];
    for (const o of ['G', 'G1', 'G2']) at.options[o] = { ...at.options.A, ...set };
    for (const o in heads) at.titles[o] = heads[o];
    const selection = at.options.today.selection[0];
    const one = (name, kind, option, height) => {
      const box = plain(name, kind, look, option, DATA.width, height), svg = box.firstElementChild;
      const band = svg.querySelector('.band');
      if (!band) return box;
      const area = band.getAttribute('d');
      band.remove();
      if (option === 'today' || option === 'G') return box;
      if (option === 'G2') {
        // #2914 at 90b37592: a ground that quiets the concrete, and the selection's colour at 15 % over it.
        const dark = look.endsWith('dark'), ground = svg.querySelector('path[fill-opacity]');
        for (const [fill, opacity] of [[selection, .15], [dark ? 'var(--drawing-concrete-area)' : 'var(--drawing-paper)', dark ? .65 : .85]]) {
          const p = document.createElementNS(NS, 'path');
          p.setAttribute('d', area); p.setAttribute('fill', fill); p.setAttribute('fill-opacity', opacity);
          ground.after(p);
        }
        return box;
      }
      // The selected zone is the top one: its spiral is the first in the drawing.
      const first = svg.querySelector('path[stroke^="var(--drawing-spiral"]').dataset.entity;
      const chosen = [...svg.querySelectorAll('path')].filter(p => p.dataset.entity === first && p.hasAttribute('stroke'));
      // Another zone can hold bars of the same mark: a copy, cut to the zone, takes the colour.
      const clip = document.createElementNS(NS, 'clipPath'), cut = document.createElementNS(NS, 'path');
      clip.id = 'zone-' + (++zones);
      cut.setAttribute('d', area);
      clip.append(cut);
      svg.prepend(clip);
      for (const p of chosen) {
        const copy = p.cloneNode(), g = document.createElementNS(NS, 'g');
        copy.setAttribute('stroke', selection);
        g.setAttribute('clip-path', `url(#${clip.id})`);
        g.append(copy);
        p.after(g);
      }
      box.dataset.chosen = chosen.length;
      return box;
    };
    const rows = (name, kind, height, titled) => {
      const r = $('div', 'row');
      for (const o in heads) { const c = $('div', 'cell'); if (titled) c.append(head(o, look)); c.append(one(name, kind, o, height)); r.append(c); }
      return r;
    };
    const b = board(look, DATA.names[look] + ': grey bars, the selected zone is Spiral 1, 0 to 3 m', [
      rows('dense.elevation', 'fit', fitHeight('dense'), true), caption('The first three metres, enlarged'), rows('dense.elevation', 'top', 380, false)]);
    document.body.className = 'only';
    paint(document.documentElement, look);
    document.body.replaceChildren(b);
    const n = [...document.querySelectorAll('[data-chosen]')].map(x => +x.dataset.chosen);
    return [n, checkLayout()];
  };
}"""


def main():
    with sync_playwright() as p:
        browser = p.chromium.launch(channel="msedge", headless=True)
        page = browser.new_page(viewport={"width": 1440, "height": 900}, device_scale_factor=1.25)
        page.goto((PAGE / "index.html").as_uri())
        data = page.evaluate("() => Object.fromEntries(Object.entries(DATA.looks).map(([l, d]) => [l, [d.page, d.options.A]]))")
        looks, faults = {}, []
        for look in LOOKS:
            tokens, a = data[look]
            pick = a["selection"][0]
            ground, band, main_, ring, spiral = greys(look, tokens, a["paper"][0], a["concrete-area"][0], pick)
            looks[look] = {r: [v, "grey"] for r, v in {"bar": main_, "bar-1": main_, "bar-2": main_, "bar-3": main_, "bar-4": main_, "ring": ring, "spiral": spiral}.items()}
            print("   on the band %s: spiral %.2f, ring %.2f, main %.2f; lap %s on main %.2f, on concrete %.2f; on paper: spiral %.2f"
                  % (band, contrast(spiral, band), contrast(ring, band), contrast(main_, band), a["lap"][0], contrast(a["lap"][0], main_), contrast(a["lap"][0], ground), contrast(spiral, a["paper"][0])))
            print("%-11s main %s ring %s spiral %s | main on spiral %.2f, spiral on concrete %.2f, selected %s on concrete %.2f, selected on spiral %.2f, on main %.2f"
                  % (NAMES[look], main_, ring, spiral, contrast(main_, spiral), contrast(spiral, ground), pick, contrast(pick, ground), contrast(pick, spiral), contrast(pick, main_)),
                  "| least difference, selected against spiral and main: %.0f" % min(difference(pick, c, k) for c in (spiral, main_) for k in (None, *BLIND)))
        page.evaluate(SCRIPT, [looks, HEADS])
        for look in LOOKS:
            chosen, layout = page.evaluate("l => greyBoard(l)", look)
            assert chosen and all(chosen), "no bar is selected"
            faults += layout["faults"]
            page.locator("body").screenshot(path=str(PAGE / "sheets" / ("grey-" + look.replace(".", "-").replace("supabase", "mint") + ".png")))
            print(look, chosen, layout)
        browser.close()
    if faults:
        raise SystemExit("\n".join(sorted(set(faults))))


main()
