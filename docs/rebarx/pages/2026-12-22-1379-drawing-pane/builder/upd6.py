import io
P = "build6.py"
src = io.open(P, encoding="utf-8", newline="").read()
crlf = "\r\n" in src
src = src.replace("\r\n", "\n")
E = []

E.append((r'''def fill_opacity(sha: str) -> float:''', r'''def dark_roles(sha: str) -> dict[str, int]:
    src = git_show(f"{sha}:platform/mbi.platform/Drawing/DrawingPalettes.cs")
    block = src[src.index("DarkRoles = new Dictionary<string, int>"):]
    block = block[:block.index("};")]
    return {k: int(v, 16) for k, v in re.findall(r'\["([\w.\-]+)"\]\s*=\s*0x([0-9A-Fa-f]{6})', block)}


def fill_opacity(sha: str) -> float:'''))

E.append((r'''def drawn_concrete(png: pathlib.Path, expected: tuple[int, int, int]) -> tuple[tuple[int, int, int], int]:''',
r'''def pane_paper(png: pathlib.Path) -> tuple[int, int, int]:
    """The colour most of the side pane carries (right of the picture's middle): its paper."""
    im = Image.open(png).convert("RGB")
    pane = im.crop((im.width // 2, 0, im.width, im.height))
    counts: dict[tuple[int, int, int], int] = {}
    for p in pane.getdata():
        counts[p] = counts.get(p, 0) + 1
    return max(counts, key=counts.get)


def outline_gap(png: pathlib.Path, outline: tuple[int, int, int], bar: tuple[int, int, int]) -> tuple[int, int]:
    """Scans rows of the side pane for the band's outline next to an outer bar, and returns the least run of other pixels
    between them, and how many such places were measured. Each colour is matched within 60 (sum of channels)."""
    im = Image.open(png).convert("RGB")
    near = lambda c, t: sum(abs(a - b) for a, b in zip(c, t)) <= 60
    gaps = []
    for y in range(im.height // 3, 2 * im.height // 3, 7):
        kinds = []
        for x in range(im.width // 2, im.width):
            c = im.getpixel((x, y))
            k = "o" if near(c, outline) else "b" if near(c, bar) else "."
            if kinds and kinds[-1][0] == k:
                kinds[-1][2] = x
            else:
                kinds.append([k, x, x])
        for i in range(len(kinds) - 2):
            a, mid, b = kinds[i], kinds[i + 1], kinds[i + 2]
            if mid[0] == "." and {a[0], b[0]} == {"o", "b"} and mid[2] - mid[1] + 1 <= 12:
                gaps.append(mid[2] - mid[1] + 1)
    if len(gaps) < 10:
        raise ask.BuildError(f"the outline was found beside a bar in only {len(gaps)} places")
    return min(gaps), len(gaps)


def drawn_concrete(png: pathlib.Path, expected: tuple[int, int, int]) -> tuple[tuple[int, int, int], int]:'''))

E.append((r'''    v.put("wcag.graphics", 3), v.put("alpha.percent", alpha * 100)
''', r'''    v.put("wcag.graphics", 3), v.put("alpha.percent", alpha * 100)
    v.put("A2.outline", ratio(rgb(roles["drawing.spiral"]), concrete))
    elev = git_show(f"{args.mock}:modules/rebarx/mbi.rebarx.ui/Drawing/ElevationScene.cs")
    v.put("A2.setoff", int(re.search(r"radius \+ (\d+) \* across", elev).group(1)))
    gap_px, gap_n = outline_gap(pics / "RebarX-clay-light-o1a-types-p1-1100x640.png", rgb(roles["drawing.spiral"]), bar)
    v.put("A2.gap.px", gap_px)
    # The dark packs: every line on the concrete, against the concrete the window draws (#1273, main's).
    dark = dark_roles(sha)
    for pack in ("clay-dark", "mint-dark"):
        png = pics / f"RebarX-{pack}-o1a-types-p1-1100x640.png"
        seen_d, n_d = drawn_concrete(png, over(dark["drawing.concrete"], pane_paper(png), alpha))
        if n_d < 2000:
            raise ask.BuildError(f"only {n_d} pixels of {pack}'s concrete were found")
        v.put("dark." + pack, min(ratio(rgb(dark[k]), seen_d) for k in ("drawing.bar.1", "drawing.ring", "drawing.spiral")))
'''))

E.append((r'''    mock = git_show("6b861bbf:modules/rebarx/mbi.rebarx.ui/RebarXDrawingTab.MockO1A.cs")''',
          r'''    mock = git_show(f"{args.mock}:modules/rebarx/mbi.rebarx.ui/RebarXDrawingTab.MockO1A.cs")'''))

E.append((r'''    v.put("A3.least", re.search(r"LeastWideCellDip = (\d+)", mock).group(1))''',
r'''    spp = git_show(f"{args.mock}:platform/mbi.platform/Window/SidePaneParts.cs")
    v.put("A3.least", re.search(r"WideCellDip = (\d+);", spp).group(1))
    pad_px, gap_px2 = round(int(re.search(r"PaddingDip = (\d+);", spp).group(1)) * scale), round(int(re.search(r"GapDip = (\d+);", spp).group(1)) * scale)
    tab = git_show(f"{args.mock}:modules/rebarx/mbi.rebarx.ui/RebarXDrawingTab.cs")
    v.put("A3.cap", re.search(r"SectionHeightDip = (\d+)", tab).group(1))
    v.put("A3.cellh", wide["cellPx"][1] / scale), v.put("B3.cellh", three["cellPx"][1] / scale)
    # The height rule: the elevation is the body's height less the sections' first row, never under the floor.
    floor_px = row("o1a-types-p1", big)["elevationPx"][1]
    lines = [r for r in log.values() if r["state"].split("-o1a-")[0] in ("clay-light", "clay-dark", "mint-light", "mint-dark", "contrast")
             and "-o1a-" in r["state"] and r.get("elevationPx")]
    if any(r["elevationPx"][1] != floor_px for r in lines):
        raise ask.BuildError("a capture's elevation is not at the floor: the page says the rule never acts")
    v.put("rule.lines", len(lines))
    first = load_log(args.first_log)
    for key, width in (("big", big), ("small", small)):
        r1 = first[("clay-light-o1a-types-p1", width)]
        need_body = floor_px + 2 * pad_px + int(re.search(r"first=(\d+)", r1["pane"]).group(1))
        v.put(f"rule.body.{key}", need_body / scale)
        v.put(f"rule.window.{key}", (r1["formClient"][1] + need_body - r1["body"][1]) / scale)
    # Before a scroll: the sections' first row under the elevation, its padding and the gap.
    for key, width in (("big", big), ("small", small)):
        v.put(f"scroll.shown.{key}", max(0, row("o1a-types-p1", width)["body"][1] - (pad_px + floor_px + gap_px2)) / scale)'''))

E.append((r'''        (said("o1a-types-star-blank"), "the «*» row, or a pile with no Type (blank)"),''',
          r'''        (said("o1a-types-star-blank"), "the «*» row (blank)"),
        (said("o1a-piles-notype-blank"), "a pile with no Type (blank)"),'''))

E.append((r'''        (caption("o1a-types-p2", "lapped"), "a cut through a lap counts its bars"),
    ]''', r'''        (caption("o1a-types-p2", "lapped"), "a cut through a lap counts its lines, then its bars"),
        (re.search(r"desc=(.*)$", row("o1a-interim-left-out", small)["export"]).group(1).strip(),
         "Export's reason, in the interim build, while the pane draws no type"),
    ]'''))

E.append((r'''        ("o1a-keyboard", "A section reached by the keyboard."),''',
          r'''        ("o1a-keyboard", "A section reached by the keyboard."),
        ("o1a-keyboard-pagedown", "Page Down from the last section: the end of the pane."),
        ("o1a-first-open-keep", "The pane opened after <code>P2</code> was chosen: it draws <code>P2</code>."),
        ("o1a-left-out-other", "A type drawn while another is left out: the list comes first."),
        ("o1a-interim-left-out", "The interim build on a left-out type: Export is off, with its reason."),
        ("o1a-five-cuts", "Five cuts: section D, through a lap, counts its lines and bars."),'''))

E.append((r'''              "o1a-keyboard", "o1a-zoom"]''', r'''              "o1a-keyboard", "o1a-zoom", "o1a-keyboard-pagedown", "o1a-first-open-keep", "o1a-left-out-other",
              "o1a-interim-left-out", "o1a-five-cuts"]'''))

E.append((r'''{option("A", "Blank", '<p>The pane says what to do: «This row has no pile type yet. Enter one in Type to draw it.» <code>D2</code> reads «Drawing».</p><p class="why">The pane never draws a type the row does not name. An empty state says what to do next (<cite>Supabase, empty-states.mdx@86c813ec:31</cite>).</p>', True)}
{option("B", "Keep", "<p>The type drawn last stays, and <code>D2</code> keeps its name, while you are on such a row. The pane then shows a type the row does not name.</p><p class=\"why\">The study's own idea: moving through new rows redraws nothing.</p>")}''',
r'''{option("A", "Blank", f'<p>The pane says what to do, and <code>D2</code> reads «Drawing». On the «*» row: «{html.escape(said("o1a-types-star-blank"))}» For a pile with no Type: «{html.escape(said("o1a-piles-notype-blank"))}»</p><p class="why">The pane never draws a type the row does not name. An empty state says what to do next (<cite>Supabase, empty-states.mdx@86c813ec:3, :6; copywriting.mdx@86c813ec:156-172</cite>). Supabase\'s own preview pane closes when nothing is chosen (<cite>PreviewPane.tsx@86c813ec:130</cite>); a pane that stays, with words, is the study\'s proposal.</p>', True)}
{option("B", "Keep", "<p>The type drawn last stays, and <code>D2</code> keeps its name, also beside a row with no type or with a type that is not drawn. Nothing on the pane names the row it came from.</p><p class=\"why\">The study's own idea: moving through new rows redraws nothing.</p>")}'''))

E.append((r'''{option("A", "The band's outline, no fill", f'<p>On the concrete, the bars stand at {to1("A2.bar")} and the rings at {to1("A2.ring")}. Every colour stays the palette\'s.</p><p class="why">It keeps the system\'s values and passes: the first fix the design rules ask for.</p>', True)}''',
r'''{option("A", "The band's outline, no fill", f'<p>On the concrete, the bars stand at {to1("A2.bar")} and the rings at {to1("A2.ring")}, and the outline at {to1("A2.outline")}. The outline is set {v.show("A2.setoff", 0)} of the drawing\'s pixels outside the outer bars, so the bars meet the concrete: {v.show("A2.gap.px", 0)} px of it lie between them at {big_size}. Every colour stays the palette\'s.</p><p class="why">It keeps the system\'s values and passes: the first fix the design rules ask for.</p>', True)}'''))

E.append((r'''<p><cite>Computed from DrawingPalettes.cs and Polygon.cs at main {sha}; the window draws the concrete as {hexof(seen)}.</cite></p>''',
r'''<p>In the dark packs, every line on the concrete stands at {to1("dark.clay-dark")} in Clay dark and {to1("dark.mint-dark")} in Mint dark,
with the outline or without it. That is today's drawing (<cite>#1273</cite>), not made worse here. Today's main draws the spiral's true
turns at fit (<cite>#1507</cite>); the band comes with <cite>#1454</cite>, and the pane draws the true turns until then.</p>
<p><cite>Computed from DrawingPalettes.cs and Polygon.cs at main {sha}; the window draws the concrete as {hexof(seen)}.</cite></p>'''))

E.append((r'''{fig("cells-wide-vs-three", "The sections: wide cells (left) beside three to a row (right).")}''',
r'''<p>Before a scroll at {big_size}, {v.show("scroll.shown.big", 0)} DIP of the sections' first row shows under the elevation: the top of
section A's {v.show("A3.cellh", 0)}-DIP cell when wide, or of each of three {v.show("B3.cellh", 0)}-DIP cells. At {small_size} the
elevation fills the pane, and {v.show("scroll.shown.small", 0)} DIP shows. The {v.show("A3.least")}-DIP threshold, the square cell and
its {v.show("A3.cap")}-DIP cap, today's section height, are the study's own values.</p>
{fig("cells-wide-vs-three", "The sections: wide cells (left) beside three to a row (right).")}'''))

E.append((r'''<code>0.00</code> at every height up to {v.show("floor.top")} DIP, as it does today (<cite>#1554</cite>).</p>''',
r'''<code>0.00</code> at every height up to {v.show("floor.top")} DIP, as it does today (<cite>#1554</cite>).</p>
<p>Above the floor, the elevation takes the body's height less the sections' first row. In all {v.show("rule.lines")} captures the
floor decides. The rule takes over only in a body over {v.show("rule.body.big", 0)} DIP: a window over {v.show("rule.window.big", 0)} DIP
high at {v.show("size.big.w")} wide, or over {v.show("rule.window.small", 0)} DIP high at {v.show("size.small.w")} wide.</p>
<p>The study's own values, for your review: the floor; the {v.show("A3.least")}-DIP threshold, the square cell and its {v.show("A3.cap")}-DIP
cap; the caption's new words «, lapped: … bars» and «Ring …»; and a pane that stays with words when nothing is drawn.</p>'''))

E.append((r'''             "options": [f"Outline only: bars {v.get('A2.bar'):.2f}:1, rings {v.get('A2.ring'):.2f}:1 (Recommended)",''',
          r'''             "options": [f"Outline only: bars {v.get('A2.bar'):.2f}:1, rings {v.get('A2.ring'):.2f}:1, outline {v.get('A2.outline'):.2f}:1 (Recommended)",'''))

E.append((r'''    p.add_argument("--out", type=pathlib.Path, required=True)''', r'''    p.add_argument("--out", type=pathlib.Path, required=True)
    p.add_argument("--mock", default="72fee667")
    p.add_argument("--first-log", type=pathlib.Path, required=True)'''))

for old, new in E:
    n = src.count(old)
    if n != 1:
        raise SystemExit("not once (%d): %s" % (n, old[:100]))
    src = src.replace(old, new)
io.open(P, "w", encoding="utf-8", newline="").write(src.replace("\n", "\r\n") if crlf else src)
print("ok", len(E))
