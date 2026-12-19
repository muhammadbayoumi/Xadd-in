"""W-S6 part 3 (#903), stage 3: one question put to the owner, the empty state's layout in Clay,
drawn as windows to scale.

    python -I build.py <repo root> <probe json> <out.html>

Widths come from the project's model: <probe json> is what probe/ prints (`dotnet run -- 1040 701`),
which runs WidthShare from platform/mbi.window.core. Heights from the probe (WindowSizes). Colours
from OxygenTokens.g.cs (ClayLight). The words are the product's own: RebarX's empty state in
tests/Window.Core.Tests/RebarXFirstVersionTests.cs. Every other number is in INPUTS with its
source. Every number the page shows is asserted before the page is written. Standard library only.
"""
import html, json, pathlib, re, sys

ROOT = pathlib.Path(sys.argv[1]); PROBE = pathlib.Path(sys.argv[2]); OUT = pathlib.Path(sys.argv[3])
HERE = pathlib.Path(__file__).resolve().parent

P = json.loads(PROBE.read_text(encoding="utf-8-sig"))
SZ = P["sizes"]
ROWS = {(r["w"], r["pane"]): r for r in P["rows"]}
src = (ROOT / "platform/mbi.window.core/WindowSizes.cs").read_text(encoding="utf-8")
M = {k: int(v) for k, v in re.findall(r"public const int (\w+) = (\d+);", src)}
for k, v in SZ.items():
    assert M[k] == v, (k, M[k], v)

tests = (ROOT / "tests/Window.Core.Tests/RebarXFirstVersionTests.cs").read_text(encoding="utf-8")
WORDS = {"choice": "Choose element", "first": "Pile", "action": "Recognize this workbook"}
for w in WORDS.values():
    assert f'"{w}"' in tests, w  # the product's own words, as RebarX's test holds them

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
BG = hexc(CL["background"]); FG = hexc(CL["foreground"]); CARD = hexc(CL["card"])
MUTEDFG = hexc(CL["mutedForeground"]) if "mutedForeground" in CL else FG
BORDER = over(CL["border"], CL["background"]); INPUT = over(CL["input"], CL["card"])
SIDE = "#F0EEE6"  # a picture fill telling the sidebar apart, not a window value

INPUTS = {
    "WinH": (640, "a working height, the session's own (as part 1's and part 4's pages)"),
    "Pad": (24, "the page's inner padding: Supabase PageContainer px-6 (layout.mdx), 24 px"),
    "BtnH": (32, "a button's height: Windows' standard button at 100 %, 32 (Fluent Button)"),
    "Gap": (8, "the space between the two buttons: Supabase gap-2, 8 px"),
    "CharW": (7, "about 7 px a character in Segoe UI 9 pt: the session's estimate; the mock measures"),
    "BtnPadX": (24, "a button's side padding, both sides together: the session's estimate"),
}
I = {k: v[0] for k, v in INPUTS.items()}
def bw(s): return len(s) * I["CharW"] + I["BtnPadX"]
CHOICE_W = bw(WORDS["choice"] + " ▾"); ACTION_W = bw(WORDS["action"])
PAIR_W = CHOICE_W + I["Gap"] + ACTION_W

SHOWN = {}
def n(key, val):
    SHOWN[key] = val
    return f'<b data-v="{key}">{val}</b>'

def t(x, y, s, size=13, w="400", fill=FG, anchor="middle"):
    return (f'<text x="{x}" y="{y}" font-size="{size}" font-weight="{w}" fill="{fill}" '
            f'text-anchor="{anchor}" font-family="Segoe UI, sans-serif">{html.escape(s)}</text>')
def r(x, y, w, h, fill="#fff", stroke="none", rx=0, sw=1):
    return f'<rect x="{x}" y="{y}" width="{w}" height="{h}" fill="{fill}" stroke="{stroke}" stroke-width="{sw}" rx="{rx}"/>'
def svg(W, H, label, body, scale=0.62):
    return (f'<svg viewBox="0 0 {W} {H}" width="{W * scale:.0f}" height="{H * scale:.0f}" '
            f'role="img" aria-label="{html.escape(label)}">' + "".join(body) + "</svg>")

def buttons(x, y):
    return [r(x, y, CHOICE_W, I["BtnH"], CARD, INPUT, 4), t(x + CHOICE_W / 2, y + 21, WORDS["choice"] + " ▾", 13),
            r(x + CHOICE_W + I["Gap"], y, ACTION_W, I["BtnH"], CARD, INPUT, 4),
            t(x + CHOICE_W + I["Gap"] + ACTION_W / 2, y + 21, WORDS["action"], 13)]

def window(w, option):
    row = ROWS[(w, False)]
    H = I["WinH"]; top = SZ["TopRowHeight"]; st = SZ["StatusLineHeight"]
    sb, pw = row["sidebar"], row["page"]
    assert sb + pw == w, row
    ph = H - top - st
    out = [r(0, 0, w, H, BG, "#8a8a8a"), r(0, top - 1, w, 1, BORDER),
           t(12, 28, "≡  ◧  ‹  ›   Bar schedule ⌄", 13, "600", anchor="start"),
           t(w - 12, 28, "—  ▢  ✕", 13, anchor="end")]
    if sb:
        out += [r(0, top, sb, H - top, SIDE, BORDER), t(16, top + 28, "RebarX", 13, "600", anchor="start"),
                t(28, top + 52, "Piles", 13, anchor="start"), t(40, top + 76, "Bar schedule", 13, anchor="start")]
    px = sb
    out += [r(px, H - st, pw, st, BG, BORDER), t(px + 12, H - st + 25, "Ready", 12, anchor="start")]
    inner = pw - 2 * I["Pad"]
    assert PAIR_W <= inner, (w, PAIR_W, inner)  # the two buttons fit side by side at this width
    if option == "A":
        bx = px + (pw - PAIR_W) / 2; by = top + ph / 2 - I["BtnH"] / 2
    else:
        bx = px + I["Pad"]; by = top + I["Pad"]
    out += buttons(bx, by)
    out += [t(px + pw / 2, H - st - 10, f"page {pw}", 11, fill="#8a8a8a")]
    return svg(w, H, f"Option {option} at {w} wide", out), pw

sections = []
for opt, title, why in (
    ("A", "A · في المنتصف، كما Supabase (مُوصى به)",
     "Supabase's presentational empty state is centred in the page (empty-states.mdx:6-58), and Supabase is the profile's base. Clay's own sources give none: Claude's empty pages are not measured, and Fluent has no empty-state pattern."),
    ("B", "B · أعلى اليسار، حيث يبدأ محتوى الصفحة",
     "The buttons sit where a page's content starts, under the title, with the page's 24 px padding. No source gives it; it is the session's own alternative."),
):
    pics, widths = [], []
    for w in (1040, 701):
        s, pw = window(w, opt); pics.append(s); widths.append(pw)
    line = (f"At 1040 the page is {n(opt + '1040', widths[0])} wide, at 701 {n(opt + '701', widths[1])}; "
            f"the two buttons take {n(opt + 'pair', PAIR_W)} side by side.")
    sections.append(f'<section id="opt-{opt}"><h2>{html.escape(title)}</h2><p dir="ltr">{html.escape(why)}</p>'
                    f'<p dir="ltr">{line}</p><div class="row">{"".join(pics)}</div></section>')

assert SHOWN["A1040"] == ROWS[(1040, False)]["page"] == SHOWN["B1040"]
assert SHOWN["A701"] == ROWS[(701, False)]["page"] == SHOWN["B701"]
assert SHOWN["Apair"] == SHOWN["Bpair"] == PAIR_W

inputs_html = "".join(f"<li><b>{k}</b> = {v[0]}: {html.escape(v[1])}</li>" for k, v in INPUTS.items())
page = f"""<!DOCTYPE html><html lang="ar" dir="rtl"><head><meta charset="utf-8">
<title>W-S6 الجزء 3: سؤال واحد</title>
<meta name="claude:search" content="A design question page: two layouts of an empty page state in a desktop window, drawn to scale side by side at two window widths. The reader compares a centred empty state with a top-left one and picks one.">
<meta name="viewport" content="width=device-width, initial-scale=1">
<style>
body{{font-family:'Segoe UI',Tahoma,sans-serif;margin:24px;background:#FAF9F5;color:#141413}}
@media (prefers-color-scheme:dark){{body{{background:#262624;color:#FAF9F5}}}}
section{{margin:28px 0}} .row{{display:flex;gap:16px;flex-wrap:wrap;direction:ltr}}
svg{{background:#fff;border-radius:6px}} p,li{{line-height:1.6;max-width:900px}} b{{font-variant-numeric:tabular-nums}}
</style></head><body>
<h1>W-S6 الجزء 3 (#903): أين تقف حالة الصفحة الفارغة؟</h1>
<p>حين تُفتح صفحة RebarX ولا جداول بعد، تعرض الصفحة زرّين: «{WORDS['choice']}» (قائمة، أولها {WORDS['first']}) ثم «{WORDS['action']}». المصادر حسمت كل شيء آخر في الجزء 3 (#903 -7863016354). يبقى سؤال واحد: مكان الزرّين. النافذة مرسومة بمقياس من WidthShare نفسه، Clay فاتح، عرض 1040 و701.</p>
{''.join(sections)}
<h2>المدخلات ومصادرها</h2><ul dir="ltr">{inputs_html}</ul>
<script>{(HERE / 'overlap.js').read_text(encoding='utf-8')}</script>
</body></html>"""
OUT.write_text(page, encoding="utf-8")
for opt in ("A", "B"):
    print(f"{opt}: page {SHOWN[opt + '1040']} at 1040, {SHOWN[opt + '701']} at 701; buttons {SHOWN[opt + 'pair']} side by side")
