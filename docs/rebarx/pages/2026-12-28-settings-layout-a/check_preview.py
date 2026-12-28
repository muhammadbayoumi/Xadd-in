"""Manual offline browser check. Run with Python, Playwright and Microsoft Edge.

Recreates the review pictures in shots/ and checks the controls and layout.
"""

from playwright.sync_api import sync_playwright
from pathlib import Path

here = Path(__file__).resolve().parent
url = (here / "index.html").as_uri()
base = here / "shots"
base.mkdir(exist_ok=True)
p = sync_playwright().start()
browser = p.chromium.launch(
    channel="msedge",
    headless=True,
    args=["--disable-background-networking", "--disable-extensions"],
)
page = browser.new_page(viewport={"width": 1320, "height": 800}, offline=True)
errors = []
page.on("pageerror", lambda e: errors.append(str(e)))
page.on("console", lambda m: errors.append(m.text[:160]) if m.type == "error" else None)
page.set_default_timeout(5000)


def goto(params=""):
    page.goto(url + "?" + params)
    assert not errors, errors


def field(name):
    return page.locator(f'.value [aria-label="{name}"], .value [data-rule-id="{name}"]')


def topic(name):
    page.locator(f'[data-topic="{name}"]').first.click()


def click(name):
    page.locator("#" + name).click()


def keys(k):
    page.keyboard.press(k)


def check():
    goto()
    assert page.locator(".row").count() == 4
    field("Bottom cover").fill("83")
    assert "83 mm" in page.locator("figure").inner_text()
    assert "83 mm" in page.locator("#details").inner_text()
    click("undo")
    assert field("Bottom cover").input_value() == "90"
    click("redo")
    assert field("Bottom cover").input_value() == "83"
    page.locator('[aria-label="Clear Bottom cover"]').click()
    assert (
        field("Bottom cover").input_value() == ""
        and "75 mm" in page.locator("figure").inner_text()
    )
    keys("Control+z")
    assert field("Bottom cover").input_value() == "83"
    field("Cover").focus()
    page.locator("[data-types]").click()
    assert "P3" in page.locator("#details").inner_text()
    assert page.locator("[data-back]:focus").count() == 1
    keys("Enter")
    assert page.locator("[data-types]:focus").count() == 1
    page.locator("#search").fill("lap")
    assert "If blank / Recommended" in page.locator(".heads").inner_text()
    assert page.locator(".row").count() >= 5
    page.locator("#search").fill("zzq")
    assert "No matching settings" in page.locator("main").inner_text()
    keys("Escape")
    topic("title")
    assert page.locator(".field label").all_inner_texts()[:2] == [
        "Project",
        "Legal owner",
    ]
    assert field("Legal owner").locator("option").count() == 7
    assert field("Legal owner").input_value() == ""
    field("Legal owner").select_option("PMO")
    assert "PMO" in page.locator("figure").inner_text()
    field("Project").fill("برج A <img>")
    assert page.locator("img").count() == 0
    click("light")
    page.select_option("#pack", "Mint")
    page.select_option("#mode", "Debug")
    assert field("Project").input_value().startswith("برج")
    assert page.evaluate("activeRows().filter(f=>!f.rule).length") == 55
    page.select_option("#mode", "Release")
    assert page.evaluate("activeRows().filter(f=>!f.rule).length") == 42
    topic("codes")
    assert field("Detailing reference").evaluate("el=>el.tagName") == "SPAN"
    field("Round as the code says").uncheck()
    assert not field("Round as the code says").is_checked()
    topic("materials")
    field("Steel grade").fill("B500B")
    field("Concrete grade").fill("C35/45")
    topic("laps")
    assert "35" in page.locator("#details").inner_text()
    topic("materials")
    field("Steel grade").fill("BLIND")
    topic("laps")
    assert "Review required" in page.locator("#details").inner_text()
    page.select_option("#sample", "review")
    click("status")
    page.locator(".issue").filter(has_text="Spiral at a cage joint").click()
    assert field("Spiral at a cage joint").evaluate("el=>el===document.activeElement")
    assert "Review required" in page.locator(".row.selected").inner_text()
    assert field("Spiral at a cage joint").locator("option").count() == 4
    assert "Mechanical" in page.locator("#details").inner_text()
    assert not field("Spiral at a cage joint").input_value()
    page.select_option("#sample", "start")
    assert not field("Spiral at a cage joint").input_value()
    assert "Lap" not in page.locator(".row.selected .fallback").inner_text()
    page.select_option("#sample", "readonly")
    topic("head")
    assert field("Bar projection").count() == 1
    page.locator("#search").fill("Bar projection")
    assert "Bar projection" in page.locator("main").inner_text()
    keys("Escape")
    topic("title")
    keys("Tab")
    assert (
        page.evaluate('document.activeElement.getAttribute("aria-label")')
        == "Legal owner"
    )
    assert "Legal owner" in page.locator("#details h2").inner_text()
    page.select_option("#sample", "unread")
    assert page.locator(".qty").count() == 0
    page.locator("[data-retry]").click()
    click("changed")
    field("Bottom cover").fill("75")
    keys("Tab")
    keys("Tab")
    field("Bottom cover").wait_for(state="detached")
    assert field("Bottom cover").count() == 0
    page.set_viewport_size({"width": 600, "height": 400})
    goto("topic=title&field=Legal%20owner")
    field("Legal owner").select_option("Owner")
    click("mobileRef")
    assert page.locator("main").evaluate("el=>el.inert")
    keys("Escape")
    assert page.evaluate("document.activeElement.id") == "mobileRef"
    page.select_option("#compactTopics", "head")
    assert field("Embedment").count() == 1
    goto("topic=warnings")
    assert page.locator(".row").count() == 60
    assert page.locator(".lockedRule").count() == 17
    assert "0 off" in page.locator("#offSummary").inner_text()
    assert field("Z-09").input_value() == "Only where it matters"
    field("Z-09").focus()
    field("Z-09").select_option("Every difference")
    page.locator('[aria-label="Reset Z-09"]').click()
    assert field("Z-09").input_value() == "Only where it matters"
    page.select_option("#sample", "muted")
    assert page.locator("#status").inner_text().strip() == "2 warnings are turned off in Settings."
    assert field("S-01").get_attribute("aria-label") == "Tight bar spacing S-01"
    click("status")
    assert page.locator(".offLine").is_visible()
    page.locator(".offLine").click()
    page.select_option("#ruleGroup", "Cage")
    assert "All groups" in page.locator("#offSummary").inner_text()
    assert field("F-01").inner_text() == "Always on"
    field("S-01").check()
    assert "1 warning is turned off in Settings." in page.locator("#status").inner_text()
    field("K-11").uncheck()
    assert "2 off" in page.locator("#offSummary").inner_text()
    assert "1 warning is turned off in Settings." in page.locator("#status").inner_text()
    click("status")
    page.locator(".issue").filter(has_text="Tight bar spacing").click()
    assert field("S-01").evaluate("el=>el===document.activeElement")
    page.locator("#search").fill("P-06")
    field("P-06").check()
    assert "turned off" not in page.locator("#status").inner_text()
    page.select_option("#sample", "start")
    assert "0 off" in page.locator("#offSummary").inner_text()
    assert not errors, errors
    print("Interaction checks passed")


def matrix():
    visited = 0
    overflow = []
    for pack in ["clay", "mint"]:
        for mode in ["light", "dark"]:
            look = "?pack=" + pack + "&light=" + mode
            stem = pack + "-" + mode
            for w, h in [(1100, 640), (600, 400)]:
                page.set_viewport_size({"width": w, "height": h})
                page.goto(url + look)
                page.mouse.move(w - 1, h - 1)
                page.screenshot(path=str(base / f"{stem}-{w}.png"))
                audit = page.evaluate("""() => {
                  let issues = [], visits=0;
                  for(const build of ['Release','Debug']) {
                    $('mode').value=build;
                    for(const t of topics) {
                      if(!activeRows().some(f=>f.topic===t)) continue;
                      go(t);
                      for(const f of displayed) {
                        choose(f);
                        visits++;
                        const main = document.querySelector('main');
                        const bad = [main, $('workspace'), $('table'), $('inspector'), document.querySelector('header'), document.querySelector('footer'),
                            ...document.querySelectorAll('.field,.fallback,.navrow,.row,.value')]
                            .filter(e=>e.clientWidth && e.scrollWidth>e.clientWidth+2);
                        if(bad.length) issues.push([build,t.id,f.name,bad[0].id||bad[0].className||bad[0].tagName,bad[0].scrollWidth-bad[0].clientWidth]);
                        if(!document.querySelector('.row.selected') || (f.rule ? $('ruleIntro').hidden : !$('figure').querySelector('svg'))) issues.push(['Missing row or sketch',f.name]);
                      }
                    }
                  }
                  return {issues,visits};
                }""")
                visited += audit["visits"]
                if audit["issues"]:
                    overflow.append([stem, w, audit["issues"][:3]])
    print(
        "Field/size/look visits:",
        visited,
        "horizontal overflow or missing visuals:",
        overflow[:2],
    )
    assert visited == 1736
    assert not overflow, overflow
    examples = [
        ("warnings", 1320, 800, "topic=warnings&field=S-01&sample=muted&pack=mint"),
        ("warnings-narrow", 600, 400, "topic=warnings&field=S-01&sample=muted&light=dark"),
        ("warnings-issues", 1100, 640, "topic=warnings&field=S-01&sample=muted&panel=issues"),
        ("legal-owner", 1320, 800, "topic=title&field=Legal%20owner&pack=mint"),
        (
            "legal-narrow",
            600,
            400,
            "topic=title&field=Legal%20owner&pack=mint&light=dark",
        ),
        ("joints", 1320, 840, "topic=joints&light=dark"),
        ("issues", 1180, 720, "topic=joints&sample=review&panel=issues"),
        ("grades", 1200, 735, "topic=laps&mode=debug&pack=mint&light=dark"),
        ("cover", 1440, 850, "topic=cover"),
    ]
    for name, w, h, q in examples:
        page.set_viewport_size({"width": w, "height": h})
        page.goto(url + "?" + q)
        page.mouse.move(w - 1, h - 1)
        page.screenshot(path=str(base / f"{name}.png"))
        if name == "legal-narrow":
            box = field("Legal owner").bounding_box()
            assert (
                box["y"] + box["height"] <= page.locator("footer").bounding_box()["y"]
            )


try:
    check()
    matrix()
    assert not errors, errors
finally:
    browser.close()
    p.stop()
