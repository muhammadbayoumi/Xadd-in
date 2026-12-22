"""#1132 step 3 against concept v26 (#1644): v26's own screens at the mock's sizes, by headless Edge.

    python -I render.py <v26.html> <out folder>

For each page (settings, types, piles) and each size (1100 x 640 and 600 x 400, at 150 %, as the gallery captures), it
writes a copy of v26.html with one style added before </body>, and one line at the end of its script:
- the style shows only the concept's window, filling the viewport (its demo header and the review layer hidden);
- the script opens the page the way the concept's own review pins do (line 938: __v5.set(true), the pane open, page,
  render(), layout()), right after the concept's own script; its ResizeObserver then sets the width mode from the
  window's width, and closes the pane where that is narrow, as the concept does.
It also renders Settings, Pile types and Piles whole (1100 wide, tall enough for every row), and writes each page's DOM
after the script ran (--dump-dom), so the rows can be read as text. Light only, as v26's Clay look draws by default.
"""
import pathlib
import subprocess
import sys
import time

EDGE = r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"
SIZES = {"1100x640": (1100, 640), "600x400": (600, 400)}
PAGES = ("settings", "types", "piles")
TALL = {"settings": 3400, "types": 1400, "piles": 1400}

STYLE = """<style id="r1132">
header.demo,.rv,.rvpin,#rvbar,#rvlayer{display:none!important}
html,body{margin:0!important;padding:0!important;overflow:hidden!important;background:#fff}
.page,.stage{margin:0!important;padding:0!important;max-width:none!important;width:100vw!important}
.win{position:fixed!important;left:0!important;top:0!important;width:100vw!important;max-width:none!important;
 height:100vh!important;min-height:0!important;margin:0!important;border-radius:0!important;box-shadow:none!important}
</style>"""
# The concept's script is one block ({ ... }), so its names are reached only from inside it: this goes before the
# block's closing brace, after every wrapper of render() and layout() is in place.
OPEN = "\n/* #1132 step 3 (#1644): open one page */ window.__v5.set(true);W.dataset.pane='open';page='%s';render();layout();\n"


def wait(path, seconds=90):
    """Edge's launcher returns before its browser writes the picture: wait until the file is there and stops growing."""
    size = -1
    for _ in range(seconds * 4):
        if path.exists() and path.stat().st_size == size and size > 0:
            return
        size = path.stat().st_size if path.exists() else -1
        time.sleep(0.25)
    raise SystemExit("%s: not written" % path)


def main(source, out):
    out = pathlib.Path(out)
    out.mkdir(parents=True, exist_ok=True)
    html = pathlib.Path(source).read_text(encoding="utf-8")
    assert html.count("</body>") == 1
    for page in PAGES:
        copy = out / ("v26-%s.html" % page)
        end = html.rindex("</script>")
        brace = html.rindex("}", 0, end)
        page_html = html[:brace] + OPEN % page + html[brace:]
        copy.write_text(page_html.replace("</body>", STYLE + "</body>"), encoding="utf-8")
        url = copy.resolve().as_uri()
        shots = [("%s-%s" % (page, name), size) for name, size in SIZES.items()] + [("%s-whole" % page, (1100, TALL[page]))]
        for name, (width, height) in shots:
            png = out / ("v26-%s.png" % name)
            subprocess.run([EDGE, "--headless=new", "--disable-gpu", "--hide-scrollbars", "--force-device-scale-factor=1.5",
                            "--blink-settings=preferredColorScheme=1", "--window-size=%d,%d" % (width, height),
                            "--virtual-time-budget=4000", "--screenshot=%s" % png.resolve(), url],
                           check=True, capture_output=True, timeout=120)
            wait(png)
            print(png.name, png.stat().st_size)
        dom = subprocess.run([EDGE, "--headless=new", "--disable-gpu", "--window-size=1100,%d" % TALL[page],
                              "--virtual-time-budget=4000", "--dump-dom", url], check=True, capture_output=True, timeout=120)
        (out / ("v26-%s.dom.html" % page)).write_bytes(dom.stdout)
        print("dom", page, len(dom.stdout))


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
