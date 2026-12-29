"""Takes the pictures of index.html in the installed Edge, headless, after its layout check says nothing is cut or lies over another."""
import os
import pathlib

from playwright.sync_api import sync_playwright

from options import LOOKS

PICTURES = [("look-" + l.replace(".", "-").replace("supabase", "mint"), "look", l) for l in LOOKS] + [
    ("close-up", "close", "clay.light,clay.dark"), ("tower-a", "small", "clay.light"), ("sizes", "sizes", "clay.light"),
    ("sizes-dark", "sizes", "clay.dark"), ("page-drawing", "sheet", "clay.dark")]


def main(page_folder):
    url = pathlib.Path(page_folder, "index.html").as_uri()
    os.makedirs(os.path.join(page_folder, "sheets"), exist_ok=True)
    faults = []
    with sync_playwright() as p:
        browser = p.chromium.launch(channel="msedge", headless=True)
        page = browser.new_page(viewport={"width": 1440, "height": 900}, device_scale_factor=1.25)
        page.on("pageerror", lambda e: faults.append("script: " + str(e)))
        page.on("request", lambda r: None if r.url.startswith(("file:", "data:")) else faults.append("network: " + r.url))
        page.goto(url)
        for look in LOOKS:
            page.click('[data-look="%s"]' % look)
            r = page.evaluate("checkLayout()")
            print("page", look, r["drawings"], "drawings", r["labels"], "labels", r["faults"] or "clean")
            faults += r["faults"]
        for name, board, looks in PICTURES:
            page.goto(url + "?board=%s&look=%s" % (board, looks))
            r = page.evaluate("checkLayout()")
            faults += [name + ": " + f for f in r["faults"]]
            page.locator("body").screenshot(path=os.path.join(page_folder, "sheets", name + ".png"))
            print(name, r["drawings"], "drawings", r["labels"], "labels", r["faults"] or "clean")
        browser.close()
    if faults:
        raise SystemExit("\n".join(sorted(set(faults))))
