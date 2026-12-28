"""Optional offline reproduction and browser checks for the navigation study."""
from pathlib import Path

from playwright.sync_api import expect, sync_playwright

HERE = Path(__file__).resolve().parent
SHOTS = HERE / "shots"
VIEW = HERE / "view"
SHOTS.mkdir(exist_ok=True)


def verify(page, width, height, mode):
    def snap(name):
        page.screenshot(path=SHOTS / f"{width}-{name}.png", animations="disabled")

    page.set_viewport_size({"width": width, "height": height})
    query = f"?topic=joints&mode=release&{mode}"
    page.goto((VIEW / "before/index.html").as_uri() + query)
    expect(page.locator("#topic")).to_have_text("Cage joints")
    snap("before")
    page.goto((VIEW / "index.html").as_uri() + query)
    nav = page.locator(".navigation")
    top = page.locator(".top")
    compact = width <= 700

    def button(area, name):
        return area.get_by_role("button", name=name, exact=True)

    def open_menu():
        if compact:
            button(top, "Show navigation").click()

    def check_topic(title):
        expect(page.locator("#topic")).to_have_text(title)
        expect(top.locator(".top-title")).to_contain_text("RebarX Settings")
        expect(page.locator(".status")).to_contain_text("Release")
        assert page.locator("#editor").evaluate("e => e.scrollWidth <= e.clientWidth")

    def check_index(in_settings):
        expect(nav.locator(".settings-index")).to_have_count(int(in_settings))
        expect(nav.locator(".product-index")).to_have_count(int(not in_settings))
        expect(page.locator(".nav-foot")).to_be_visible()

    check_topic("Cage joints")
    if compact:
        snap("workspace")
    open_menu()
    check_index(True)
    expect(nav.locator(".nav-heading")).to_have_count(4)
    expect(nav.locator('[aria-current="page"]')).to_contain_text("Cage joints")
    expect(nav.locator('[aria-current="page"]')).to_be_in_viewport(ratio=0.99)
    snap("topics")
    back = button(page, "Back to RebarX")
    back.click()
    check_index(False)
    expect(nav.locator(".product-index .nav-row")).to_have_count(4)
    expect(nav.locator('[aria-disabled="true"]')).to_have_count(3)
    snap("pages")
    button(nav, "Settings").press("Enter")
    check_index(True)
    expect(nav.locator('[aria-current="page"]')).to_be_in_viewport(ratio=0.99)
    if compact:
        nav.get_by_role("button", name="Cage joints").click()
        expect(nav).to_be_hidden()

    # Change only the index and verify that the editor keeps its state.
    field = page.locator("#setting-101")
    field.fill("10999")
    back.click()
    check_index(False)
    button(nav, "Settings").click()
    if compact:
        button(top, "Hide navigation").click()
    expect(field).to_have_value("10999")
    expect(page.locator("#details h2")).to_have_text("Maximum lifted cage length")
    button(page, "Undo").click()
    expect(field).to_have_value("")
    search = page.locator("#search")
    search.fill("Cover")
    back.click()
    button(nav, "Settings").click()
    expect(search).to_have_value("Cover")
    search.fill("")
    nav.get_by_role("button", name="Cover & spacing").click()
    check_topic("Cover & spacing")
    button(top, "Back").click()
    check_topic("Cage joints")
    button(top, "Forward").click()
    check_topic("Cover & spacing")
    button(top, "Back").click()

    # Window controls keep their roles when a different topic is active.
    pane = page.locator(".pane")
    if compact:
        expect(pane).to_be_hidden()
        button(top, "Show side pane").click()
        expect(pane).to_be_visible()
        button(top, "Hide side pane").click()
        expect(pane).to_be_hidden()
    else:
        expect(pane).to_be_visible()
        button(top, "Hide side pane").click()
        expect(pane).to_be_hidden()
        button(top, "Show side pane").click()
        expect(pane).to_be_visible()
    button(top, "More for this page").click()
    expect(page.get_by_role("menuitem", name="Preview options")).to_be_visible()
    snap("top")
    page.keyboard.press("Escape")
    open_menu()
    button(page, "MBI Window").click()
    page.get_by_role("menuitem", name="Appearance", exact=True).click()
    expect(page.get_by_role("dialog")).to_be_visible()
    page.keyboard.press("Escape")
    if not compact:
        # A Debug-only topic can be on either side of the current topic.
        for direction, expected in [("Back", "Cage joints"), ("Forward", "Cover & spacing")]:
            page.goto((VIEW / "index.html").as_uri() + "?topic=joints&mode=debug")
            nav.get_by_role("button", name="Concrete & testing").click()
            expect(page.locator("#topic")).to_have_text("Concrete & testing")
            nav.get_by_role("button", name="Cover & spacing").click()
            if direction == "Forward":
                button(top, "Back").click()
                button(top, "Back").click()
            page.locator(".status button").filter(has_text="Debug").click()
            page.locator("dialog[open] button").filter(has_text="Debug").click()
            page.get_by_role("option", name="Release", exact=True).click()
            page.keyboard.press("Escape")
            expect(nav.get_by_role("button", name="Concrete & testing")).to_have_count(0)
            button(top, direction).click()
            check_topic(expected)
            expect(button(top, direction)).to_be_disabled()
    print(f"Passed at {width} x {height} ({mode})")


with sync_playwright() as driver:
    browser = driver.chromium.launch(channel="msedge", headless=True)
    errors = []
    for size in [(1400, 800, "pack=clay&light=light"), (600, 560, "pack=mint&light=dark")]:
        page = browser.new_page(offline=True)
        page.set_default_timeout(7000)
        page.on("pageerror", lambda error: errors.append(str(error)))
        page.on("console", lambda line: errors.append(line.text) if line.type == "error" else None)
        verify(page, *size)
        page.close()
    browser.close()
    assert not errors, errors
