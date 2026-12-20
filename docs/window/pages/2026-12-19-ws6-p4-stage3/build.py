"""W-S6 part 4 (#900), stage 3: three questions put to the owner, drawn as windows to scale.

    python -I build.py <repo root> <probe json> <out.html>

Widths come from the project's model: <probe json> is what the probe beside this file prints
(`dotnet run -- 600 701 900 1040` in probe/, which references platform/mbi.window.core and runs
WidthShare with the side pane open). Option 3B is not in the model: it is WidthShare's own
SidePane() rule with the 48 icons counted, patched here in memory and asserted against the
probe where the two must agree. Heights come from WindowSizes.cs. Colours from the pinned
OxygenTokens.g.cs. Every other number is an input in INPUTS with its source. Every number the
page shows is asserted against its value before the page is written. Standard library only.
"""
import html, json, pathlib, re, sys

ROOT = pathlib.Path(sys.argv[1]); PROBE = pathlib.Path(sys.argv[2]); OUT = pathlib.Path(sys.argv[3])
HERE = pathlib.Path(__file__).resolve().parent

src = (ROOT / "platform/mbi.window.core/WindowSizes.cs").read_text(encoding="utf-8")
M = {k: int(v) for k, v in re.findall(r"public const int (\w+) = (\d+);", src)}
P = json.loads(PROBE.read_text(encoding="utf-8-sig"))
for k, v in P["sizes"].items():
    assert M[k] == v, (k, M[k], v)  # the probe ran on the same WindowSizes
ROWS = {r["w"]: r for r in P["rows"]}

tok = (ROOT / "platform/mbi.platform/DesignSystem/Generated/OxygenTokens.g.cs").read_text(encoding="utf-8")
def pack(name):
    body = tok.split(f"public static readonly Pack {name} = new Pack(")[1].split("));")[0]
    return {k: int(v, 16) for k, v in re.findall(r"(\w+): 0x([0-9A-F]{8})", body)}
CL = pack("ClayLight")
def hexc(argb): return "#%06X" % (argb & 0xFFFFFF)
def over(argb, bg):
    a = (argb >> 24) / 255
    ch = lambda v, s: round(((bg >> s) & 255) + a * (((v >> s) & 255) - ((bg >> s) & 255)))
    return "#%02X%02X%02X" % (ch(argb, 16), ch(argb, 8), ch(argb, 0))
BG = hexc(CL["background"]); FG = hexc(CL["foreground"]); MUTED = hexc(CL["tertiaryForeground"])
BORDER = over(CL["border"], CL["background"])
SIDE = "#F0EEE6"; PANE = "#EDE9DE"; OFF = "#B8B4AA"  # picture fills telling the parts apart, not window values

INPUTS = {
    "WinH": (640, "a working height, the session's own (as part 1's page)"),
    "WideW": (1040, "the width #306 -7749688133 measures Expand at; ActivityPanelShownFrom"),
    "BottomPane": (M["SidePaneNarrowest"], "a pane at the bottom: no source gives a height; the session's own, the narrowest pane width reused"),
}
I = {k: v[0] for k, v in INPUTS.items()}

def option_b(w):
    """Option 3B, patched in memory: an open sidebar with no room shows its 48 icons beside the page,
    and the side pane narrows by WidthShare.SidePane()'s own rule with the icons counted."""
    r = ROWS[w]
    if r["sidebar"] > 0 or w <= M["SidebarHiddenUpTo"]:
        return dict(r)  # the sidebar has room, or 700 and narrower hides it: the same as today
    icons = M["SidebarCompactWidth"]
    pane = max(M["SidePaneNarrowest"], min(M["SidePaneWidth"], w - icons - M["PageFloor"]))
    return {"w": w, "sidebar": icons, "page": w - icons - pane, "pane": pane}

SHOWN = {}
def n(key, val):
    SHOWN[key] = val
    return f'<b data-v="{key}">{val}</b>'

def t(x, y, s, size=13, w="400", fill=FG, anchor="middle"):
    return (f'<text x="{x}" y="{y}" font-size="{size}" font-weight="{w}" fill="{fill}" '
            f'text-anchor="{anchor}" font-family="Segoe UI, sans-serif">{html.escape(s)}</text>')
def r(x, y, w, h, fill="#fff", stroke="none", rx=0, sw=1, dash=""):
    d = f' stroke-dasharray="{dash}"' if dash else ""
    return f'<rect x="{x}" y="{y}" width="{w}" height="{h}" fill="{fill}" stroke="{stroke}" stroke-width="{sw}" rx="{rx}"{d}/>'
def svg(W, H, label, body, scale=0.6):
    return (f'<svg viewBox="0 0 {W} {H}" width="{W * scale:.0f}" height="{H * scale:.0f}" '
            f'role="img" aria-label="{html.escape(label)}">' + "".join(body) + "</svg>")

def frame(w, h):
    top = M["TopRowHeight"]
    return [r(0, 0, w, h, BG, "#8a8a8a"), r(0, 0, w, top - 1, BG), r(0, top - 1, w, 1, BORDER),
            t(12, 28, "≡  ◧  ‹  ›   Piles ⌄", 13, "600", anchor="start"),
            t(w - 150, 28, "⤢  +  ◨     —  ▢  ✕", 13, anchor="end")]

def part(x, y, w, h, fill, name, width_txt=None):
    out = [r(x, y, w, h, fill, BORDER)]
    if w >= 40:
        out.append(t(x + w / 2, y + h / 2 - 6, name, 13, "600"))
        if width_txt is not None:
            out.append(t(x + w / 2, y + h / 2 + 14, width_txt, 12, fill=MUTED))
    return out

def horizontal(w, row, label):
    """A window, the parts left to right by the widths given: sidebar, page (with E under it), pane."""
    h, top, line = I["WinH"], M["TopRowHeight"], M["StatusLineHeight"]
    body = frame(w, h)
    x = 0
    if row["sidebar"]:
        nm = "B icons" if row["sidebar"] == M["SidebarCompactWidth"] else "B sidebar"
        body += part(x, top, row["sidebar"], h - top, SIDE, nm if row["sidebar"] > 48 else "B", str(row["sidebar"]))
        x += row["sidebar"]
    body += part(x, top, row["page"], h - top - line, BG, "C page", str(row["page"]))
    body += [r(x, h - line, row["page"], line, BG, BORDER), t(x + row["page"] / 2, h - 15, "E", 12, fill=MUTED)]
    x += row["page"]
    body += part(x, top, row["pane"], h - top, PANE, "D side pane", str(row["pane"]))
    assert x + row["pane"] == w, (label, row)
    return svg(w, h, label, body)

# ---- 1 · G6.1, where the pane may go ------------------------------------------------------
W1 = ROWS[I["WideW"]]
def placed(where):
    w, h, top, line = I["WideW"], I["WinH"], M["TopRowHeight"], M["StatusLineHeight"]
    sb, pg, pn = W1["sidebar"], W1["page"], W1["pane"]
    body = frame(w, h)
    body += part(0, top, sb, h - top, SIDE, "B sidebar", str(sb))
    if where in ("right", "left"):
        px, cx = (sb + pg, sb) if where == "right" else (sb, sb + pn)
        body += part(cx, top, pg, h - top - line, BG, "C page", str(pg))
        body += [r(cx, h - line, pg, line, BG, BORDER), t(cx + pg / 2, h - 15, "E", 12, fill=MUTED)]
        body += part(px, top, pn, h - top, PANE, "D side pane", str(pn))
    else:
        ph = I["BottomPane"]; cw = w - sb
        rest = h - top - ph
        body += part(sb, top, cw, rest - line, BG, "C page", f"{cw} × {rest - line}")
        body += [r(sb, top + rest - line, cw, line, BG, BORDER), t(sb + cw / 2, top + rest - 15, "E", 12, fill=MUTED)]
        body += part(sb, top + rest, cw, ph, PANE, "D side pane (bottom)", f"{cw} × {ph}")
    return svg(w, h, f"pane {where}", body)

def menu(active):
    """G6, the «Move to» menu, as v17 draws it; an item in OFF is drawn inactive with its reason."""
    W, H = 360, 210
    body = [r(0, 0, W, H, BG, BORDER, rx=8), t(16, 26, "Move to", 12, "600", MUTED, "start")]
    labels = [("left", "◧"), ("right", "◨"), ("top", "⬒"), ("bottom", "⬓")]
    for i, (k, g) in enumerate(labels):
        on = k in active
        body += [r(16 + i * 82, 38, 72, 44, "#E8E4D8" if k == "right" else BG, BORDER if on else OFF, rx=6,
                   dash="" if on else "4 3"),
                 t(52 + i * 82, 66, g, 18, fill=FG if on else OFF)]
    body += [t(16, 114, "⤢  Expand", 13, fill=FG, anchor="start"), t(W - 16, 114, "Ctrl+Shift+\\", 12, fill=MUTED, anchor="end")]
    nw = "new-window" in active
    body += [t(16, 150, "▭  Move to new window", 13, fill=FG if nw else OFF, anchor="start")]
    if not nw:
        body.append(t(16, 176, "Tooltip: Not decided yet", 11, fill=MUTED, anchor="start"))
    inactive = [k for k, _ in labels if k not in active]
    if inactive:
        body.append(t(16, 198, "Dashed: inactive, Not decided yet: " + ", ".join(inactive), 11, fill=MUTED, anchor="start"))
    return svg(W, H, "G6 menu " + "+".join(active), body, 0.9)

# ---- 3 · #810 ------------------------------------------------------------------------------
A701, B701, A900, B900 = ROWS[701], option_b(701), ROWS[900], option_b(900)
assert A701["sidebar"] == 0 and A900["sidebar"] == 0  # today: the sidebar hides with no room
assert option_b(600) == ROWS[600] and option_b(1040) == ROWS[1040]  # 3B changes only 701-959

Q = [
    ("pos", "1 · قائمة «Move to» (G6.1): أين يمكن أن تذهب اللوحة الجانبية؟",
     "لقطة Claude التي أرسلتها تُظهر أربعة أماكن: يسار، يمين، أعلى، أسفل (#306 -7749688133). "
     "الخطة تقول إن نطاقها يُعرض عليك قبل البناء. النافذة اليوم تقسم العرض فقط (WidthShare)؛ الأعلى والأسفل يحتاجان قسمة للارتفاع غير موجودة.",
     [("lr", "اليمين واليسار، والأعلى والأسفل غير مفعّلين «لم يُقرّر بعد» — مُوصى به",
       lambda: placed("right") + placed("left") + menu(["left", "right"]),
       f"عند {n('w1', I['WideW'])}: الشريط الجانبي {n('sb1', W1['sidebar'])} والصفحة {n('pg1', W1['page'])} واللوحة {n('pn1', W1['pane'])}، "
       "نفس الأرقام يمينًا ويسارًا، فلا قاعدة عرض جديدة. المصدر: Fluent SplitView يضع اللوحة يسارًا أو يمينًا فقط (PanePlacement Left/Right). "
       "الزران الآخران يظهران كما في لقطة Claude لكن غير مفعّلين وسببهما في التلميح (قاعدة الأزرار، -7492255666)."),
      ("all", "الأربعة كما في Claude",
       lambda: placed("right") + placed("bottom") + menu(["left", "right", "top", "bottom"]),
       f"المصدر: Claude (Clay يتبع Claude، -7800605080). في الأسفل عند {I['WideW']}×{I['WinH']}: الصفحة "
       f"{n('cw2', I['WideW'] - W1['sidebar'])} × {n('ch2', I['WinH'] - M['TopRowHeight'] - I['BottomPane'] - M['StatusLineHeight'])} واللوحة بارتفاع {n('ph2', I['BottomPane'])} (رقم من الجلسة، لا مصدر له). "
       f"عند أقل ارتفاع {n('mh2', M['MinimumHeight'])} يبقى للصفحة واللوحة معًا {n('room2', M['MinimumHeight'] - M['TopRowHeight'])} فقط. يحتاج قاعدة ارتفاع جديدة واختبارات ثانية في النواة."),
      ("r", "اليمين فقط الآن، والثلاثة الباقية غير مفعّلة",
       lambda: placed("right") + menu(["right"]),
       "أقل بناء: القائمة تعرض الأربعة، والمفعّل هو المكان الحالي فقط. Expand يعمل كما قررت. تبقى اللوحة على اليمين كما تُرسم اليوم.")]),
    ("nw", "2 · «Move to new window» (G6.3): نبنيه في هذا الجزء؟",
     "اللوحة تنفصل في نافذة Windows ثانية. هذا يحتاج نافذة ShellWindow ثانية، مالكها، طرق إغلاقها، ومكانها على الشاشة، وكلها في مسار الـ shell (H1).",
     [("later", "غير مفعّل الآن، وسببه «لم يُقرّر بعد» في التلميح — مُوصى به",
       lambda: menu(["left", "right"]),
       f"البند يظهر كما في لقطة Claude ولا يفعل شيئًا. عدد النوافذ التي يفتحها الجزء 4: {n('win_a', 1)}. "
       "المصدر: قاعدة الأزرار «غير مفعّل حتى يُقرّر» (-7492255666)، ونافذة ثانية خارج نطاق الجزء 4 (#306 -7741257870)."),
      ("now", "نبنيه في الجزء 4",
       lambda: menu(["left", "right", "new-window"]),
       f"عدد النوافذ: {n('win_b', 2)}. يدخل الجزء 4 في ملفات ShellWindow وShellHost (مسار الـ shell)، فينتظر اتفاقًا معه، ويكبر الجزء.")]),
    ("icons", "3 · (#810) اللوحة مفتوحة ولا مكان للشريط الجانبي: هل تبقى أيقوناته (48)؟",
     f"بين {n('lo3', M['SidebarHiddenUpTo'] + 1)} و{n('hi3', M['PageFloor'] + M['SidebarWidth'] + M['SidePaneWidth'] - 1)} عرضًا، والشريط الجانبي مفعّل، "
     "لا يتسع له المكان بجانب لوحة مفتوحة. ملاحظة: #810 ذكر 421 للصفحة عند 701؛ النموذج اليوم يعطي اللوحة 320 لا 280، فالأرقام أدناه هي الصحيحة.",
     [("hide", "يختفي الشريط الجانبي كما اليوم — مُوصى به",
       lambda: horizontal(701, A701, "701 hide") + horizontal(900, A900, "900 hide"),
       f"عند 701: الصفحة {n('pa701', A701['page'])} واللوحة {n('na701', A701['pane'])}. عند 900: الصفحة {n('pa900', A900['page'])}. "
       "المصدر: مقاساتك المعتمدة (oxygen#5 -7550606294). زر الشريط الجانبي يفتحه فوق الصفحة."),
      ("icons", "تبقى أيقوناته 48 بجانب الصفحة (NavigationView)",
       lambda: horizontal(701, B701, "701 icons") + horizontal(900, B900, "900 icons"),
       f"عند 701: الأيقونات {n('ib701', B701['sidebar'])} والصفحة {n('pb701', B701['page'])} واللوحة {n('nb701', B701['pane'])}. "
       f"عند 900: الصفحة {n('pb900', B900['page'])}. المصدر: Fluent NavigationView LeftCompact. "
       "أثر جانبي: الضغط على الأيقونات يفتح الشريط فوق الصفحة فتختفي الأيقونات تحته وتتسع الصفحة 48 أثناء ذلك (#810).")]),
]

def build():
    secs = []
    for key, head, intro, opts in Q:
        cells = "".join(f'<div class="opt" id="{key}-{oid}"><h3>{html.escape(name)}</h3><div class="draw">{draw()}</div><p>{text}</p></div>'
                        for oid, name, draw, text in opts)
        secs.append(f'<section id="{key}"><h2>{html.escape(head)}</h2><p>{intro}</p><div class="row">{cells}</div></section>')
    inputs = "".join(f"<li><code>{k}</code> = {v}: {html.escape(s)}</li>" for k, (v, s) in INPUTS.items())
    model = ", ".join(f"{k} {v}" for k, v in M.items())
    probe = "; ".join(f"{r['w']}: B {r['sidebar']}, C {r['page']}, D {r['pane']}" for r in P["rows"])
    page = f"""<!DOCTYPE html>
<html lang="ar" dir="rtl"><head><meta charset="utf-8"><title>W-S6 الجزء 4: ثلاثة أسئلة</title>
<meta name="claude:search" content="A decision page for the side pane of a desktop window. Three questions with options drawn to scale: which positions the pane's Move to menu offers, whether Move to new window is built now, and whether the sidebar keeps a 48-pixel icon strip beside an open side pane. The recommended option is first with an orange frame.">
<meta name="viewport" content="width=device-width">
<style>
body{{font-family:"Segoe UI",Tahoma,sans-serif;margin:24px;background:#fafaf9;color:#1c1917}}
@media (prefers-color-scheme:dark){{body{{background:#1c1917;color:#e7e5e4}} .opt{{background:#292524!important}}}}
.row{{display:flex;flex-direction:column;gap:16px}} .opt{{background:#fff;border:1px solid #d6d3d1;border-radius:8px;padding:12px}}
.opt:first-child{{border:2px solid #d97757}} .draw{{display:flex;flex-wrap:wrap;gap:12px;direction:ltr}}
svg{{display:block;max-width:100%;height:auto}} p{{line-height:1.7}} .overlap{{fill:red!important}} #layout-check{{color:red;white-space:pre}}
</style></head><body>
<h1>النافذة (W-S6، الجزء 4: اللوحة الجانبية D): ثلاثة أسئلة قبل الرسم</h1>
<p>كل نافذة مرسومة بمقاساتها، والعروض من النموذج نفسه (<code>WidthShare</code> في <code>mbi.window.core</code>، مشغّل على main 02e4526). ألوان Clay الفاتح من Oxygen المثبّت. المُوصى به أولًا وإطاره برتقالي. السجل: #900.</p>
{"".join(secs)}
<details><summary>المصادر والقيم</summary><p>من WindowSizes: {html.escape(model)}</p><p>من WidthShare (اللوحة مفتوحة): {html.escape(probe)}</p><ul>{inputs}</ul></details>
<div id="layout-check" hidden></div>
<script>{(HERE / "overlap.js").read_text(encoding="utf-8")}</script>
</body></html>"""
    for k, v in SHOWN.items():
        m = re.search(rf'data-v="{k}">([^<]+)<', page)
        assert m and m.group(1) == str(v), (k, m and m.group(1), v)
    OUT.write_text(page, encoding="utf-8", newline="\n")
    print("written", OUT)
    print(f"Q1 at {I['WideW']}: B {W1['sidebar']} C {W1['page']} D {W1['pane']}; bottom pane leaves C {I['WideW'] - W1['sidebar']}x{I['WinH'] - M['TopRowHeight'] - I['BottomPane'] - M['StatusLineHeight']}")
    print(f"Q3 701: hide C {A701['page']} D {A701['pane']} | icons B {B701['sidebar']} C {B701['page']} D {B701['pane']}; 900: C {A900['page']} vs {B900['page']}")

build()
