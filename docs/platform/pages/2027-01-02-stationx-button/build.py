"""Builds index.html and the pictures of the two options for StationX's button (#3210).

Run from the repository root: python -I docs/platform/pages/2027-01-02-stationx-button/build.py <path of msedge.exe>
The window is a capture of the gallery (2026-12-28-web-projects). The ribbon is a sketch: no Excel was opened for it.
"""
import os
import subprocess
import sys
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
TIP = "Opens StationX when its first pages are ready."
MARK = '<svg viewBox="0 0 24 24" width="32" height="32" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round">%s</svg>'
STATION = MARK % '<rect x="4" y="4" width="16" height="16" rx="3" stroke-dasharray="3 3"/>'

CSS = """
*{box-sizing:border-box}body{margin:0;background:#fff;color:#1b1b1b;font:15px/1.5 "Segoe UI",sans-serif;padding:28px;width:1160px}
h1{font-size:20px;margin:0 0 4px}p{margin:0 0 16px;color:#444}
.ribbon{border:1px solid #c8c8c8;border-radius:8px;background:#f5f5f5;height:150px;display:flex;padding:10px 14px}
.group{width:150px;text-align:center;border-right:1px solid #d0d0d0;position:relative;height:100%}
.button{display:inline-block;padding:8px 14px;margin-top:4px;border-radius:4px}
.button svg,.ribbon img{display:block;margin:0 auto 4px}.off{color:#a0a0a0}.on{background:#e3e3e3}
.name{position:absolute;bottom:0;left:0;width:100%;font-size:12px;color:#666}
.tip{width:330px;border:1px solid #c8c8c8;border-radius:6px;background:#fff;box-shadow:0 4px 12px #0002;padding:12px 14px;margin:8px 0 0 14px}
.tip b{display:block}.note{font-size:13px;color:#666;margin-top:16px}
.ribbon img{width:32px;height:32px}.shot{width:1000px;border:1px solid #c8c8c8;border-radius:8px;display:block;margin-top:12px}
.opt+.opt{margin-top:40px;border-top:1px solid #ddd;padding-top:28px}
"""


def ribbon(state):
    return f"""<div class="ribbon"><div class="group"><span class="button {state}">{STATION}StationX</span>
<span class="name">StationX</span></div><div class="group"><span class="button"><img src="../../../../Icons/btnRebarX/rebarx.png" alt="">RebarX</span>
<span class="name">RebarX</span></div></div>"""


ONE = f"""<section class="opt"><h1>1. The button is off until StationX has pages</h1>
<p>Nothing opens. Its tip says when it will. RebarX's button beside it works.</p>
{ribbon("off")}<div class="tip"><b>StationX</b>{TIP}</div>
<div class="note">A sketch of the ribbon: Excel was not opened, and the dashed square stands for StationX's icon.</div></section>"""

TWO = f"""<section class="opt"><h1>2. The button opens the new window, on Projects</h1>
<p>The window is the one RebarX opens. There is no StationX project to start yet: New project makes a RebarX one.</p>
{ribbon("on")}<img class="shot" src="../2026-12-28-web-projects/shots/03-clay-light-1100.png" alt="The new window on Projects, with Open and New project">
<div class="note">The window is a real capture. The ribbon is a sketch: Excel was not opened.</div></section>"""


def page(body):
    return f'<!doctype html><html lang="en"><meta charset="utf-8"><title>StationX button: two options</title><style>{CSS}</style>{body}</html>\n'


def main(edge):
    with open(os.path.join(HERE, "index.html"), "w", encoding="utf-8", newline="\n") as out:
        out.write(page(ONE + TWO))
    for name, body, height in (("option-1", ONE, 420), ("option-2", TWO, 920)):
        html = os.path.join(HERE, name + ".tmp.html")
        with open(html, "w", encoding="utf-8") as out:
            out.write(page(body))
        try:
            with tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as profile:
                subprocess.run([edge, "--headless=new", "--disable-gpu", "--hide-scrollbars", "--user-data-dir=" + profile,
                                f"--window-size=1160,{height}", "--screenshot=" + os.path.join(HERE, name + ".png"),
                                "file:///" + html.replace("\\", "/")], check=True, timeout=60, capture_output=True)
        finally:
            os.remove(html)


main(sys.argv[1])
