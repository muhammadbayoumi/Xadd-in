"""Captures concept v26's Pile types and Cage screens, as drawn, for #1607's concept check (#1644).

python capture_v26.py <v26.html> <out folder>

v26 opens on its first-open screen: the script presses «Recognize this workbook», then each page in its own nav. Cage
shows one zone table at a time, under its Longitudinal, Spiral and Rings tabs, so Cage is taken once per tab. The pack
is Clay and the width Wide, v26's defaults, at the display scale of the window's pictures (1.5).
"""
import os
import sys

from PIL import Image
from playwright.sync_api import sync_playwright

src, out = os.path.abspath(sys.argv[1]), sys.argv[2]
os.makedirs(out, exist_ok=True)


def press(page, text):
    page.get_by_role("button", name=text, exact=True).first.click()
    page.wait_for_timeout(300)


with sync_playwright() as p:
    browser = p.chromium.launch(channel="msedge")
    page = browser.new_page(viewport={"width": int(os.environ.get("V26_WIDTH", "1180")), "height": 760}, device_scale_factor=1.5, color_scheme="light")
    page.goto("file:///" + src.replace("\\", "/"))
    page.wait_for_timeout(500)
    press(page, "Recognize this workbook")
    # None of v26's review pins over the page. Its side pane stays open, as v26 draws it.
    page.add_style_tag(content=".rvlayer{display:none!important}")

    win = page.locator(".win").first

    press(page, "Pile types")
    win.screenshot(path=os.path.join(out, "v26-pile-types.png"))
    print("pile types", page.locator("#title").inner_text())
    # The table whole: in its window it scrolls, and the result columns sit past the middle's right edge.
    page.set_viewport_size({"width": 2600, "height": 760})
    page.add_style_tag(content="#main .tbl{overflow:visible!important;max-width:none!important;width:max-content!important}")
    page.wait_for_timeout(300)
    # Up to Checks: past it, #344's later columns run under v26's side pane, which draws over them. Both boxes are in
    # the view's coordinates, so the table's own picture is cut at Checks' right edge, at the display's scale.
    table = page.locator("#main .tbl table").first
    box = table.bounding_box()
    checks = page.locator("#main .tbl table thead th", has_text="Checks").first.bounding_box()
    path = os.path.join(out, "v26-pile-types-table.png")
    table.screenshot(path=path)
    whole = Image.open(path)
    whole.crop((0, 0, min(whole.width, round((checks["x"] + checks["width"] + 12 - box["x"]) * 1.5)), whole.height)).save(path)
    page.set_viewport_size({"width": int(os.environ.get("V26_WIDTH", "1180")), "height": 760})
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
        # The zone table whole, with its heading: in its window it scrolls, like Pile types'.
        page.set_viewport_size({"width": 2600, "height": 760})
        page.wait_for_timeout(300)
        table.locator("xpath=ancestor::div[contains(concat(' ', @class, ' '), ' tbl ')]/..").first.screenshot(
            path=os.path.join(out, "v26-cage-%s-table.png" % tab.lower()))
        page.set_viewport_size({"width": int(os.environ.get("V26_WIDTH", "1180")), "height": 760})
        page.wait_for_timeout(300)
        print("cage", tab, [h.strip() for h in table.locator("thead th").all_inner_texts()])
    # The card v26 draws under the zone tables: Steel per pile, the type's piles in tonnes, Bar marks.
    page.locator("#main .card").filter(has_text="Steel per pile").first.screenshot(path=os.path.join(out, "v26-cage-card.png"))
    browser.close()
