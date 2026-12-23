"""Captures concept v26's Piles, Pile types, Bar schedule and Cage, as drawn, for #1377 task 3's concept check (#1644).
v26 has no Pile caps page (its PAGES, v26.html line 297), so Pile caps has no v26 side.

python capture_v26.py <v26.html> <out folder>

A copy of #1607's (../../../2026-12-22-results-on-input-pages/concept-check/capture_v26.py), with Piles added and v26's
window at the window's working size. v26 opens on its first-open screen, so the script presses «Recognize this
workbook», then each page in its nav. Cage shows one zone table at a time, under its Longitudinal, Spiral and Rings tabs,
so Cage is taken once per tab. The pack is Clay, light, v26's default. The viewport is 1100 x 730 CSS px: v26's window is
the viewport's width and 90 px less than its height (v26.html line 32), so it is 1100 x 640, the window's working size,
drawn at 1.5, the display scale of the window's pictures. Each table is taken whole too, since in v26's window a wide
table scrolls; Pile types' up to Checks, as #1607's was. v26's review pins are hidden.
"""
import os
import pathlib
import sys

from PIL import Image
from playwright.sync_api import sync_playwright

src, out = pathlib.Path(sys.argv[1]).resolve(), sys.argv[2]
os.makedirs(out, exist_ok=True)
VIEW = {"width": 1100, "height": 730}
WIDE = {"width": 2600, "height": 730}


def press(page, text):
    page.get_by_role("button", name=text, exact=True).first.click()
    page.wait_for_timeout(300)


def whole(page, table, path, cut=None):
    # The table whole: in its window it scrolls, so the view widens and the table's box stops clipping it.
    page.set_viewport_size(WIDE)
    page.add_style_tag(content="#main .tbl{overflow:visible!important;max-width:none!important;width:max-content!important}")
    page.wait_for_timeout(300)
    table.screenshot(path=path)
    if cut:
        # Up to the column cut names: past Checks, #344's later columns run under v26's side pane, which draws over
        # them. Both boxes are in the view's coordinates, so the picture is cut at the column's right edge, at 1.5.
        box = table.bounding_box()
        column = table.locator("thead th", has_text=cut).first.bounding_box()
        image = Image.open(path)
        image.crop((0, 0, min(image.width, round((column["x"] + column["width"] + 12 - box["x"]) * 1.5)), image.height)).save(path)
    page.set_viewport_size(VIEW)
    page.wait_for_timeout(300)


with sync_playwright() as p:
    browser = p.chromium.launch(channel="msedge")
    page = browser.new_page(color_scheme=os.environ["SCHEME"], viewport=VIEW, device_scale_factor=1.5)
    page.goto(src.as_uri())
    page.wait_for_timeout(500)
    press(page, "Recognize this workbook")
    page.add_style_tag(content=".rvlayer{display:none!important}")
    win = page.locator(".win").first
    print("window", win.bounding_box())

    for name, label in (("piles", "Piles"), ("pile-types", "Pile types"), ("schedule", "Bar schedule")):
        press(page, label)
        win.screenshot(path=os.path.join(out, "v26-%s.png" % name))
        table = page.locator("#main .tbl table").first
        print(name, [h.strip() for h in table.locator("thead th").all_inner_texts()])
        if name == "schedule":
            # v26's side pane draws over the schedule's right-hand columns, so it is closed for the whole table and opened
            # again after, as v26 opens it.
            page.locator("#tPane").click()
            page.wait_for_timeout(300)
        whole(page, table, os.path.join(out, "v26-%s-table.png" % name), "Checks" if name == "pile-types" else None)
        if name == "schedule":
            page.locator("#tPane").click()
            page.wait_for_timeout(300)

    press(page, "Cage")
    for tab in ("Longitudinal", "Spiral", "Rings"):
        tabs = page.locator("#main [role=tab]").filter(has_text=tab)
        if tabs.count():
            tabs.first.click()
        else:
            page.locator("#main button").filter(has_text=tab).first.click()
        page.wait_for_timeout(300)
        table = page.locator("#main .tbl table").filter(has=page.locator("th", has_text="No.")).locator("visible=true").first
        table.scroll_into_view_if_needed()
        page.wait_for_timeout(200)
        win.screenshot(path=os.path.join(out, "v26-cage-%s.png" % tab.lower()))
        print("cage", tab, [h.strip() for h in table.locator("thead th").all_inner_texts()])
        whole(page, table, os.path.join(out, "v26-cage-%s-table.png" % tab.lower()))
    browser.close()
