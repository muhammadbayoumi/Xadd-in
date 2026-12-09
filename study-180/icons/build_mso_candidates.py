"""Builds the #180 contact sheet of Office image candidates (imageMso) for the Module toggle and the StationX button.

MOCK (#180; never merges). The owner picks the images later (#180, 2026-12-09); this sheet is kept for that day.

Inputs, all given on the command line so no private path lives in this file:
  icons  the folder the Excel mock writes when it reads mbix-mock-180-dump.txt: <name>-48.png per image Office drew
         (Mock180DumpIcons, through Office's own GetImageMso), plus _missing.txt
  tsv    Microsoft's "Office Fluent User Interface Control Identifiers" list for Excel, as tab-separated text
         (columns: sheet, control name, type, tab set, tab, group, ...)
  out    the HTML to write; render it with headless Edge at 1600 px wide

Each cell names the image and where Excel's own default tabs already use it, for Microsoft's "Provide unique
icons" check: an image a default tab uses for something else should not stand for StationX.
"""
import html
import os
import sys

icons, tsv, out = sys.argv[1], sys.argv[2], sys.argv[3]
core, other = {}, {}
for line in list(open(tsv, encoding="utf-8"))[1:]:
    r = line.rstrip("\n").split("\t")
    if len(r) < 6:
        continue
    name, tabset, tab, group = r[1], r[3], r[4], r[5]
    if tabset == "None (Core Tab)":
        core.setdefault(name, set()).add(f"{tab.replace('Tab', '')} > {group.replace('Group', '')}")
    else:
        other.setdefault(name, set()).add(tabset)

cells = []
for n in sorted(f[:-7] for f in os.listdir(icons) if f.endswith("-48.png")):
    if n in core:
        use = "; ".join(sorted(core[n]))[:60]
    else:
        use = "not on a default tab" + (f" ({', '.join(sorted(other[n]))[:40]})" if n in other else "")
    src = "file:///" + os.path.abspath(os.path.join(icons, n + "-48.png")).replace("\\", "/")
    cells.append(f'<div class="c"><img src="{src}"><b>{html.escape(n)}</b><i>{html.escape(use)}</i></div>')

missing = open(os.path.join(icons, "_missing.txt"), encoding="utf-8").read().split() if os.path.exists(os.path.join(icons, "_missing.txt")) else []
page = """<!DOCTYPE html><html><head><meta charset="utf-8"><style>
body{margin:0;padding:16px;font-family:'Segoe UI',sans-serif;background:#fff;width:1568px}
h1{font-size:18px;font-weight:600;margin:0 0 4px} p{font-size:13px;color:#444;margin:0 0 12px}
.g{display:grid;grid-template-columns:repeat(8,1fr);gap:10px}
.c{border:1px solid #ddd;border-radius:6px;padding:8px;text-align:center;font-size:12px}
.c img{width:48px;height:48px;display:block;margin:4px auto}
b{display:block;word-break:break-all} i{display:block;color:#666;font-style:normal;font-size:11px}
</style></head><body>
<h1>#180: Office's own images (imageMso), drawn by Excel at 48 px, Colorful theme</h1>
<p>Candidates for the Module toggle and the StationX button; the owner picks later. Under each: where Excel's default tabs already use it. An orange disc is Office's stand-in for a name that has no picture.
""" + (f"Names Office does not have: {html.escape(', '.join(missing))}." if missing else "") + """</p>
<div class="g">""" + "".join(cells) + "</div></body></html>"
open(out, "w", encoding="utf-8").write(page)
print(f"{len(cells)} images, {len(missing)} missing -> {out}")
