"""The owner's page for Cage's pile-type row (#1299, 1299c, mbi-design stage 6): three looks, every state.

Every picture is the gallery's own capture: the real window and the real row, on a hidden desktop at 150 %
(hidden-run.ps1), from the branch's code. Every number on the page comes from a measured file:
  --cap       the capture folder (capture.json, markers.md and the pictures)
  --contrast  1299c-row-contrast.json: looks A and B, the contrast theme and the tooltip, from the packs' tokens
  --c         1299c-c-contrast.json: look C, read from the pictures' pixels (Windows draws it)
  --edges     1299c-edges5.json: A's and B's edges, read from the pictures' pixels
  --cost      1299c-cost8.txt: a choice, the drawings' left-out list and the line's mass, timed in a Release build
  --keys      1299c-keys.txt: the row's tests, as hidden-test.ps1 reported them
  --broken    1299c-break.txt: the edge test run with the edges' fix taken out, as hidden-test.ps1 reported it
  --broken2   1299c-break2.txt: the corner test run with the ring's corners all rounded again, as reported
  --broken3   1299c-break3.txt: the edges' corner tests run on ChoiceRow.cs as it was before their fix, as reported
  --broken4   1299c-break4.txt: the glyph's test run on ChoiceRow.cs as it was before its fix, as reported
  --broken5   1299c-break5.txt: the held-key test run on the key tests as they were before their walk started from a
              key state with nothing down, as reported
  --broken6   1299c-break6.txt: the band's test run with the band put back to its old width, as reported
  --twin-before  1299c-twin-before.txt: the ring tests with the canvas's ring and halo made wider, on the row before it
                 read them, as reported
  --twin-after   1299c-twin-after.txt: the same, on the row that reads them, as reported
  --canvas    DrawingCanvas.cs: the canvas's ring and halo, which the row reads
  --band-first  1299c-band-before.txt: the band's test run first, on the code it was written against, as reported
  --runs-before  the row's tests run six times before the glyph's fix (run-set.ps1), as reported
  --runs-middle  the same, after the glyph's fix and before the key state's
  --diag         the same, twelve times, with each choice's key state logged (the DIAG1299c commit)
  --runs-after   the same, after every fix, at the pictures' commit
  --tests     the folder of ChoiceRowKeyTests.cs, ChoiceRowEdgeTests.cs and ChoiceRowGlyphTests.cs, whose tests the
              page names
  --row       ChoiceRow.cs: the row's sizes, from its constants
  --study     stage23-comment.md: the stage 2 and 3 comment on #1299, which the page quotes word for word
  --review    review.md (optional): stage 5's fifth round, as written
  --sha       the commit the pictures were taken from
  --out       the page folder (index.html, question.json and img/)

It writes nothing when a check fails: every ratio, timing and size shown must be one it put from those files, every
picture of the capture must be on the page and captured whole, and every quote must stand in the study.
"""
import argparse, html, json, pathlib, re, shutil, sys
from PIL import Image

ap = argparse.ArgumentParser()
for name in ("cap", "contrast", "c", "edges", "cost", "keys", "broken", "broken2", "broken3", "broken4", "broken5", "broken6", "tests", "row", "study", "sha", "out"):
    ap.add_argument("--" + name, required=True)
ap.add_argument("--runs-before", required=True)
ap.add_argument("--band-first", required=True)
ap.add_argument("--runs-middle", required=True)
ap.add_argument("--diag", required=True)
ap.add_argument("--runs-after", required=True)
ap.add_argument("--twin-before", required=True)
ap.add_argument("--twin-after", required=True)
ap.add_argument("--canvas", required=True)
ap.add_argument("--review")
ap.add_argument("--tests-sha")
ap.add_argument("--cost-ab", required=True)
a = ap.parse_args()
# The commit the row's tests, breaks, twins and runs ran at; the pictures' own where it is not given.
TESTS_SHA = a.tests_sha or a.sha
cap, out = pathlib.Path(a.cap), pathlib.Path(a.out)
study = pathlib.Path(a.study).read_text(encoding="utf-8")
row_src = pathlib.Path(a.row).read_text(encoding="utf-8")
tokens = json.loads(pathlib.Path(a.contrast).read_text(encoding="utf-8"))
cpix = json.loads(pathlib.Path(a.c).read_text(encoding="utf-8"))
edges = json.loads(pathlib.Path(a.edges).read_text(encoding="utf-8"))
capture = json.loads((cap / "capture.json").read_text(encoding="utf-8"))
keys_run = pathlib.Path(a.keys).read_text(encoding="utf-8-sig")
tests_dir = pathlib.Path(a.tests)
errors = []
shown = set()  # every number put on the page, as it reads there


def fail(msg):
    errors.append(msg)


# ---- the values -------------------------------------------------------------------------------------------------
PACKS = [("clay.light", "clay-light", "Clay light"), ("clay.dark", "clay-dark", "Clay dark"),
         ("supabase.light", "mint-light", "Mint light"), ("supabase.dark", "mint-dark", "Mint dark")]
CONTRAST = "contrast (this machine)"
TOOLTIP = "every pack (Windows' tooltip)"


def ratio(value):
    text = "%.2f:1" % value
    shown.add(text)
    return text


def tok(theme, look, pair):
    hits = [r for r in tokens if r["theme"] == theme and r["look"] == look and r["pair"] == pair]
    if len(hits) != 1:
        fail("contrast: %d rows for %s %s %r" % (len(hits), theme, look, pair))
        return {"ratio": 0.0, "passes": False, "needs": 3.0, "fg": "#000000", "bg": "#000000"}
    return hits[0]


def tr(theme, look, pair):
    return ratio(tok(theme, look, pair)["ratio"])


def cp(theme, pair):
    v = cpix[theme]["pairs"].get(pair)
    if v is None:
        fail("look C: no %r in %s" % (pair, theme))
        return "?"
    return ratio(v)


const = {m.group(1): int(m.group(2)) for m in re.finditer(r"private const int (\w+) = (\d+);", row_src)}
# The ring and its band are the canvas's ring and halo (stage 5 round 4, should fix 2): the row reads them from
# DrawingCanvas, and the page takes their values from the canvas.
canvas_src = pathlib.Path(a.canvas).read_text(encoding="utf-8")
canvas_ring = re.search(r"public const float FocusRingDip = (\d+)f, FocusHaloDip = (\d+)f;", canvas_src)
if not canvas_ring:
    fail("DrawingCanvas.cs no longer holds FocusRingDip and FocusHaloDip as whole DIPs")
for name, field, group in (("FocusRing", "FocusRingDip", 1), ("FocusOffset", "FocusHaloDip", 2)):
    if "private const int %s = (int)DrawingCanvas.%s;" % (name, field) not in row_src:
        fail("ChoiceRow.cs no longer reads %s from the canvas's %s" % (name, field))
    elif name in const:
        fail("ChoiceRow.cs types %s again" % name)
    elif canvas_ring:
        const[name] = int(canvas_ring.group(group))


def found(pattern, what):
    m = re.search(pattern, row_src)
    if not m:
        fail("ChoiceRow.cs no longer draws " + what)
        return -1
    return int(m.group(1))


# The focus ring and its band take their widths from FocusRing and FocusOffset, in PaintSegment.
if "int ring = Math.Max(1, Px(FocusRing)), band = Math.Max(1, Px(FocusOffset));" not in row_src:
    fail("ChoiceRow.cs no longer draws the focus ring FocusRing wide with a band FocusOffset wide")
const["(ring)"] = const.get("FocusRing", -1)
const["(band)"] = const.get("FocusOffset", -1)
# What the page says the row does, each held to the line that does it.
for needle, said in [
        ("PixelOffsetMode = PixelOffsetMode.Half;", "draws its shapes with PixelOffsetMode.Half (section 5)"),
        ("_look == ChoiceRowLook.C ? Px(Gap) : 0", "puts Gap between C's buttons only (section 4)"),
        ("using (GraphicsPath outer = Frame(whole, radius, ring, left, right))", "gives the ring the choice's own corners (section 3)"),
        ("bool left = !grouped || segment.GroupLeft >= 0, right = !grouped || segment.GroupRight <= box.Width;",
         "squares A's ring where a choice touches the next (section 3)"),
        ("private const int MinWidth = ChoiceHeight;", "keeps each choice at least as wide as it is high (section 4)"),
        ("return Math.Max(width, Px(MinWidth));", "applies MinWidth (section 4)"),
        ("_tips.AutoPopDelay = short.MaxValue;", "keeps the tooltip up for 32767 ms (section 4)"),
        ("if (keyData == Keys.Escape) _row.HideTips();", "puts the tooltip away on Escape (section 4)"),
        ("using (GraphicsPath face = Rounded(Rectangle.Inflate(group, -edge, -edge), Math.Max(1, radius - edge)))",
         "fills A's face an edge inside the group's shape, on the same corner centres (section 5)"),
        ("using (var brush = new SolidBrush(ringed ? c.Raised : c.RaisedEdge))", "lays B's band over the raised edge (section 5)"),
        ("lock (ErrorGlyphLock)", "lets the rows take turns with the error glyph they share (section 5)")]:
    if needle not in row_src:
        fail("ChoiceRow.cs no longer " + said)
const["MinWidth"] = const.get("ChoiceHeight", -1)


def dip(name):
    if name not in const:
        fail("ChoiceRow.cs has no constant " + name)
        return "?"
    text = "%d DIP" % const[name]
    shown.add(text)
    return text


def lum(hexs):
    def lin(c):
        c = c / 255.0
        return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4
    r, g, b = (int(hexs[i:i + 2], 16) for i in (1, 3, 5))
    return 0.2126 * lin(r) + 0.7152 * lin(g) + 0.0722 * lin(b)


def exact(fg, bg):
    la, lb = lum(fg), lum(bg)
    return (max(la, lb) + 0.05) / (min(la, lb) + 0.05)


def need(n):
    text = "%g:1" % n
    shown.add(text)
    return text


COST = re.compile(r"types=(\d+) piles=(\d+) drawn=(\d+) leftOut=(\d+): choice median ([\d.]+) ms, min ([\d.]+), max ([\d.]+); "
                  r"change, Drawing tab shut \(LeftOutOf\) median ([\d.]+) ms, min ([\d.]+), max ([\d.]+); "
                  r"change, as before \(Draw\) median ([\d.]+) ms, min ([\d.]+), max ([\d.]+); "
                  r"change, the line's mass \(BbsSchedule\.Of, KgPerPile\) median ([\d.]+) ms, min ([\d.]+), max ([\d.]+) "
                  r"kg=([\d.]+)")
cost_text = pathlib.Path(a.cost).read_text(encoding="utf-8")
if "Release build, median of 9 runs" not in cost_text:
    fail("cost: the file does not say it was a Release build, median of 9 runs")
cost = sorted((m.groups() for m in COST.finditer(cost_text)), key=lambda c: int(c[0]))
if len(cost) != 4:
    fail("cost: %d lines, 4 expected" % len(cost))


def ms(text):
    shown.add(text + " ms")
    return text + " ms"


shots = {s["file"]: s for s in capture["scenarios"]}
for f, s in shots.items():
    if (s["result"], s["capturePath"], s["settled"]) != ("captured", "composed", True):
        fail("capture: %s is %s/%s/%s" % (f, s["result"], s["capturePath"], s["settled"]))
    if not (cap / f).exists():
        fail("capture: %s is missing" % f)
dpis = {s["windowDpi"] for s in shots.values()}
if len(dpis) != 1:
    fail("capture: more than one DPI: %s" % dpis)
scale = "%d %%" % round(100 * dpis.pop() / 96)
shown.add(scale)
shown.update(["100 %", "200 %"])
used = set()

# The gallery draws each window at the size it is given since #1545 fixed #1526: it had set the client for a standard
# caption, and the window's drawn frame then took the caption into the client. The client drawn, from the window's
# bounds: its sides and its foot are the frame's border, one width.
DRAWN, taller = {}, set()
for size in sorted({s["size"] for s in shots.values()}):
    w, h = (int(v) for v in size.split("x"))
    seen = set()
    for s in shots.values():
        if s["size"] == size:
            k = s["windowDpi"] / 96.0
            side = (s["bounds"]["width"] - w * k) / 2
            seen.add((side, (s["bounds"]["height"] - side) / k))
    if len(seen) != 1:
        fail("capture: the %s windows are not one size: %s" % (size, sorted(seen)))
        continue
    side, high = seen.pop()
    if side < 0 or high != int(high):
        fail("capture: the %s window's client is not whole: %s high, border %s px" % (size, high, side))
    DRAWN[size] = "%d×%d" % (w, high)
    taller.add(int(high) - h)
if DRAWN != {"1100x640": "1100×640", "600x400": "600×400"} or taller != {0}:
    fail("capture: the windows drawn are not the sizes they were given (#1545): %s" % DRAWN)

# The edges, read from the pictures: every edge run must be one width, the same in every pack and look.
widths = {w for t in edges.values() for look in t.values() for w in look["edge widths (px)"]}
if len(widths) != 1 or len(edges) != 4:
    fail("edges: widths %s in %d packs, one width in 4 packs expected" % (sorted(widths), len(edges)))
edge_px = "%d px" % (widths.pop() if widths else -1)
shown.add(edge_px)

# The tests: their names from the sources, their result from the run.
tests = {}
for f in ("ChoiceRowKeyTests.cs", "ChoiceRowEdgeTests.cs", "ChoiceRowGlyphTests.cs"):
    src = (tests_dir / f).read_text(encoding="utf-8")
    for m in re.finditer(r"\[(Fact|Theory)\][^\n]*\n(?:\s*\[[^\n]*\n)*\s*public void (\w+)\(", src):
        tests[m.group(2)] = f
run = re.search(r"Passed!\s+-\s+Failed:\s+(\d+), Passed:\s+(\d+), Skipped:\s+(\d+), Total:\s+(\d+)", keys_run)
run_sha = re.search(r"at ([0-9a-f]{7,}),", keys_run)
if not run or run.group(1) != "0" or run.group(2) != run.group(4):
    fail("tests: the run did not pass whole: %s" % (run.group(0) if run else "no result line"))
if "exit=0" not in keys_run:
    fail("tests: the run did not exit 0")
# The break run: the edge test with the edges' fix taken out must fail in every case.
broken_run = pathlib.Path(a.broken).read_text(encoding="utf-8-sig")
brk = re.search(r"Failed!\s+-\s+Failed:\s+(\d+), Passed:\s+(\d+), Skipped:\s+(\d+), Total:\s+(\d+)", broken_run)
if not brk or brk.group(2) != "0" or brk.group(1) != brk.group(4):
    fail("the break run did not fail whole: %s" % (brk.group(0) if brk else "no result line"))
if "PixelOffsetMode.Half made Default" not in broken_run or "Each_edge" not in broken_run:
    fail("the break run does not say which fix it took out, or which test it ran")
brk_sha = re.search(r"at ([0-9a-f]{7,}) plus that one change", broken_run)
# The second break run: the corner test with the ring's corners all rounded again must fail in every case.
broken2_run = pathlib.Path(a.broken2).read_text(encoding="utf-8-sig")
brk2 = re.search(r"Failed!\s+-\s+Failed:\s+(\d+), Passed:\s+(\d+), Skipped:\s+(\d+), Total:\s+(\d+)", broken2_run)
if not brk2 or brk2.group(2) != "0" or brk2.group(1) != brk2.group(4):
    fail("the second break run did not fail whole: %s" % (brk2.group(0) if brk2 else "no result line"))
if "the ring's corners all rounded" not in broken2_run or "The_keyboards_ring_follows" not in broken2_run:
    fail("the second break run does not say which fix it took out, or which test it ran")
brk2_sha = re.search(r"at ([0-9a-f]{7,}) plus that one change", broken2_run)
# The third: the edges' corner tests on ChoiceRow.cs as it was before their fix must fail in every case, and say how.
broken3_run = pathlib.Path(a.broken3).read_text(encoding="utf-8-sig")
brk3 = re.search(r"Failed!\s+-\s+Failed:\s+(\d+), Passed:\s+(\d+), Skipped:\s+(\d+), Total:\s+(\d+)", broken3_run)
if not brk3 or brk3.group(2) != "0" or brk3.group(1) != brk3.group(4):
    fail("the third break run did not fail whole: %s" % (brk3.group(0) if brk3 else "no result line"))
if "as before the edges' fix" not in broken3_run or "ChoiceRowEdgeTests.In_" not in broken3_run:
    fail("the third break run does not say which code it ran on, or which tests it ran")
brk3_before = re.search(r"as before the edges' fix \(([0-9a-f]{7,}),", broken3_run)
brk3_seen = {}
for line in broken3_run.splitlines():
    said = line.strip()
    for which in ("P1 chosen, against P1 at rest", "P1 focused, inside its ring"):
        if said.startswith(which) and ", not " in said:
            brk3_seen.setdefault(which, said)
if len(brk3_seen) != 2:
    fail("the third break run does not show what each of the two tests saw: %s" % sorted(brk3_seen))
# The fourth: the glyph's test on ChoiceRow.cs as it was before the lock must fail, with GDI+'s error.
broken4_run = pathlib.Path(a.broken4).read_text(encoding="utf-8-sig")
brk4 = re.search(r"Failed!\s+-\s+Failed:\s+(\d+), Passed:\s+(\d+), Skipped:\s+(\d+), Total:\s+(\d+)", broken4_run)
if not brk4 or brk4.group(2) != "0" or brk4.group(1) != brk4.group(4):
    fail("the fourth break run did not fail whole: %s" % (brk4.group(0) if brk4 else "no result line"))
if "as before the glyph's fix" not in broken4_run or "ChoiceRowGlyphTests" not in broken4_run:
    fail("the fourth break run does not say which code it ran on, or which test it ran")
if "Object is currently in" not in broken4_run:
    fail("the fourth break run does not show GDI+'s error")
brk4_before = re.search(r"as before the glyph's fix \(([0-9a-f]{7,}),", broken4_run)


def runs_of(path):
    """The row's tests run several times (run-set.ps1): each run's part, those that lost a test, those that passed
    whole, how many showed GDI+'s error, and the commit they ran at."""
    text = pathlib.Path(path).read_text(encoding="utf-8-sig")
    parts = re.split(r"^=== run \d+\s*$", text, flags=re.M)[1:]
    lost = [p for p in parts if "Failed!" in p]
    whole = [p for p in parts if re.search(r"Passed!\s+-\s+Failed:\s+0,", p) and "exit=0" in p]
    gdi = sum(1 for p in parts if "Object is currently in use elsewhere" in p)
    at = re.search(r"run \d+ times at ([0-9a-f]{7,}),", text)
    return parts, lost, whole, gdi, at.group(1) if at else "?"


def n_runs(n):
    return "%d run" % n if n == 1 else "%d runs" % n


runs_b, lost_b, whole_b, gdi_b, sha_b = runs_of(a.runs_before)
runs_m, lost_m, whole_m, gdi_m, sha_m = runs_of(a.runs_middle)
runs_d, lost_d, whole_d, gdi_d, sha_d = runs_of(a.diag)
runs_a, lost_a, whole_a, gdi_a, sha_a = runs_of(a.runs_after)
counts_a = {re.search(r"Total:\s+(\d+)", q).group(1) for q in whole_a if re.search(r"Total:\s+(\d+)", q)}
if len(counts_a) != 1:
    fail("the runs after every fix do not each run the same number of tests: %s" % sorted(counts_a))
run_count_a = counts_a.pop() if len(counts_a) == 1 else "?"
if run and run_count_a != run.group(4):
    fail("the runs after every fix ran %s tests each, the row's run %s" % (run_count_a, run.group(4)))
if len(runs_b) < 2 or not lost_b or gdi_b != len(lost_b):
    fail("the runs before the glyph's fix do not show its error in each run that lost a test")
ARROWS = "The_arrows_move_among_the_choices_and_choose_as_they_move"
if gdi_m or not lost_m or any(ARROWS not in p or not re.search(r"Actual:\s+List<string> \[\]", p) for p in lost_m):
    fail("the runs between the two fixes do not show only the arrows' test lost, with nothing chosen")
# The logged run: at every choice the focus reached, Tab up and the left button down.
diag_text = pathlib.Path(a.diag).read_text(encoding="utf-8-sig")
seen = re.findall(r"(enter|focus) (P\d+) Tab=(-?\d+) Shift=-?\d+ L=(-?\d+) R=-?\d+ M=-?\d+ X1=-?\d+ X2=-?\d+ buttons=(\w+)", diag_text)
if len(lost_d) != 1 or ARROWS not in lost_d[0] or not seen or any(s[2] != "0" or s[3] != "-128" or s[4] != "Left" for s in seen):
    fail("the logged runs do not show one lost arrows' test with the left button down at every choice")
reached = sum(1 for s in seen if s[0] == "enter")
if not runs_a or len(whole_a) != len(runs_a) or len(runs_a) < 12:
    fail("the runs after every fix did not all pass, or are too few: %d of %d" % (len(whole_a), len(runs_a)))
# The fifth break run: the held-key test on the key tests before the fix must fail whole.
broken5_run = pathlib.Path(a.broken5).read_text(encoding="utf-8-sig")
brk5 = re.search(r"Failed!\s+-\s+Failed:\s+(\d+), Passed:\s+(\d+), Skipped:\s+(\d+), Total:\s+(\d+)", broken5_run)
if not brk5 or brk5.group(2) != "0" or brk5.group(1) != brk5.group(4):
    fail("the fifth break run did not fail whole: %s" % (brk5.group(0) if brk5 else "no result line"))
if "with nothing down (" not in broken5_run or "The_arrows_choose_though" not in broken5_run:
    fail("the fifth break run does not say which code it ran on, or which test it ran")
brk5_before = re.search(r"with nothing down \(([0-9a-f]{7,}),", broken5_run)
# The sixth: the band's test with the band put back to its old width must fail in every case.
broken6_run = pathlib.Path(a.broken6).read_text(encoding="utf-8-sig")
brk6 = re.search(r"Failed!\s+-\s+Failed:\s+(\d+), Passed:\s+(\d+), Skipped:\s+(\d+), Total:\s+(\d+)", broken6_run)
if not brk6 or brk6.group(2) != "0" or brk6.group(1) != brk6.group(4):
    fail("the sixth break run did not fail whole: %s" % (brk6.group(0) if brk6 else "no result line"))
band_was = re.search(r"FocusOffset \(the canvas's halo, (\d+)\) made (\d+)", broken6_run)
if not band_was or "The_keyboards_ring_has_the_canvas_halo" not in broken6_run:
    fail("the sixth break run does not say which fix it took out, or which test it ran")
elif int(band_was.group(1)) != const.get("FocusOffset"):
    fail("the sixth break run changed FocusOffset from %s, and the row has %s" % (band_was.group(1), const.get("FocusOffset")))
was_dip = "%s DIP" % (band_was.group(2) if band_was else "?")
shown.add(was_dip)
brk6_sha = re.search(r"at ([0-9a-f]{7,}) plus that one change", broken6_run)
# The band's test, run first on the code it was written against: it must fail in every case, and say where.
first_run = pathlib.Path(a.band_first).read_text(encoding="utf-8-sig")
first = re.search(r"Failed!\s+-\s+Failed:\s+(\d+), Passed:\s+(\d+), Skipped:\s+(\d+), Total:\s+(\d+)", first_run)
if not first or first.group(2) != "0" or first.group(1) != first.group(4):
    fail("the band's test did not fail whole on the code before its fix: %s" % (first.group(0) if first else "no result line"))
if "before the fix (tests first)" not in first_run or "The_keyboards_ring_has_two_DIP" not in first_run:
    fail("the band's first run does not say which code it ran on, or which test it ran")
first_sha = re.search(r"at ([0-9a-f]{7,}),", first_run)
first_seen = next((l.strip() for l in first_run.splitlines() if l.strip().startswith("P2 focused, ") and ", not " in l), "?")
if first_seen == "?":
    fail("the band's first run does not show what the test saw")
# The twin runs (stage 5 round 4, should fix 2): with the canvas's ring and halo made wider, the two ring tests fail
# whole on the row as it was, with its own typed widths, and pass whole on the row that reads the canvas's.
def outcome(path):
    text = pathlib.Path(path).read_text(encoding="utf-8-sig")
    m = re.search(r"(Passed|Failed)!\s+-\s+Failed:\s+(\d+), Passed:\s+(\d+), Skipped:\s+(\d+), Total:\s+(\d+)", text)
    made = re.search(r"FocusRingDip and FocusHaloDip (\d+)f made (\d+)f", text)
    return text, m, made
twin_b, tb, made_b = outcome(a.twin_before)
twin_a, ta, made_a = outcome(a.twin_after)
if not tb or tb.group(1) != "Failed" or tb.group(3) != "0" or tb.group(2) != tb.group(5):
    fail("the first twin run did not fail whole: %s" % (tb.group(0) if tb else "no result line"))
if not ta or ta.group(1) != "Passed" or ta.group(2) != "0" or ta.group(3) != ta.group(5):
    fail("the second twin run did not pass whole: %s" % (ta.group(0) if ta else "no result line"))
if tb and ta and tb.group(5) != ta.group(5):
    fail("the twin runs ran %s and %s tests" % (tb.group(5), ta.group(5)))
if not made_b or not made_a or made_b.groups() != made_a.groups() or (canvas_ring and made_b.group(1) != canvas_ring.group(1)):
    fail("the twin runs do not say the same change of the canvas's ring and halo, from its own value")
twin_typed = re.search(r"ChoiceRow\.cs as at ([0-9a-f]{7,}) \(the row's own typed", twin_b)
twin_sha = re.search(r", at ([0-9a-f]{7,}) but for", twin_a)
twin_sha_b = re.search(r", at ([0-9a-f]{7,}) but for", twin_b)
if not twin_typed or not twin_sha or not twin_sha_b:
    fail("the twin runs do not say which commits they ran at")
elif twin_sha_b.group(1) != twin_sha.group(1) or not (
        TESTS_SHA.startswith(twin_sha.group(1)) or twin_sha.group(1).startswith(TESTS_SHA)):
    fail("the twin runs ran at %s and %s, the row's tests at %s" % (twin_sha_b.group(1), twin_sha.group(1), TESTS_SHA))
TWIN_TESTS = ("The_keyboards_ring_follows_the_choices_own_corners_in_A",
              "The_keyboards_ring_has_the_canvas_halo_of_the_page_colour_inside_it")
twin_lost = re.findall(r"^\s+Failed Platform\.Tests\.Window\.ChoiceRowEdgeTests\.(\w+)", twin_b, flags=re.M)
if set(twin_lost) != set(TWIN_TESTS) or any(t not in tests for t in TWIN_TESTS) or (
        tb and len(twin_lost) != int(tb.group(5))):
    fail("the first twin run did not lose the ring's two tests in every case: %s" % sorted(set(twin_lost)))
twin_dip = "%s DIP" % (made_b.group(2) if made_b else "?")
shown.add(twin_dip)
# The first runs: one that lost a test with GDI+'s error also lost the wrap test, with the first choice for the last.
wrap_b = [q for q in lost_b if "An_arrow_wraps" in q]
if len(wrap_b) != 1 or not re.search(r'Expected:\s+"P40"', wrap_b[0]) or not re.search(r'Actual:\s+"P1"', wrap_b[0]):
    fail("the runs before the glyph's fix do not show one wrap test lost, with P1 for P40")
# The page says the commits after the row's tests change none: only tests, and the row's lock round the glyph's drawing.
import subprocess
root = pathlib.Path(a.row).resolve().parents[3]
def git(*args):
    return subprocess.run(["git", "-C", str(root)] + list(args), capture_output=True, text=True, check=True).stdout
# Where the pictures were taken at a later commit than the row's tests, the page says that commit adds only the gallery's
# states and comment lines of RebarXContent.cs: the row, the canvas and every test are as the tests ran them.
GALLERY_PATH = "tools/gallery/RebarXScenarios.cs"
CONTENT_PATH = "modules/rebarx/mbi.rebarx.ui/RebarXContent.cs"
if TESTS_SHA != a.sha:
    try:
        git("merge-base", "--is-ancestor", TESTS_SHA, a.sha)
    except subprocess.CalledProcessError:
        fail("the row's tests (%s) ran at no commit before the pictures' (%s)" % (TESTS_SHA, a.sha))
    between = git("diff", "--name-only", TESTS_SHA, a.sha).split()
    if not between or any(f not in (GALLERY_PATH, CONTENT_PATH) for f in between):
        fail("between the row's tests and the pictures more than the gallery and comments change: %s" % between)
    content_lines = [l[1:].strip() for l in git("diff", "-U0", TESTS_SHA, a.sha, "--", CONTENT_PATH).splitlines()
                     if l[:1] in "+-" and not l.startswith(("+++", "---"))]
    if any(l and not l.startswith("//") for l in content_lines):
        fail("RebarXContent.cs changes more than comments between the row's tests and the pictures: %s" % content_lines)
changed = git("diff", "--name-only", TESTS_SHA, sha_a).split()
ROW_PATH = "platform/mbi.platform/Window/ChoiceRow.cs"
if any(f != ROW_PATH and not f.startswith("tests/") for f in changed):
    fail("the commits after the pictures change more than tests and the row: %s" % changed)
row_lines = [l[1:].strip() for l in git("diff", "-w", "-U0", TESTS_SHA, sha_a, "--", ROW_PATH).splitlines()
             if l[:1] in "+-" and not l.startswith(("+++", "---"))]
if any(l not in ("{", "}", "lock (ErrorGlyphLock)", "private static readonly object ErrorGlyphLock = new object();")
       and not l.startswith("//") for l in row_lines):
    fail("the row's change after the pictures is more than the glyph's lock: %s" % row_lines)


def quote(text):
    if text not in study:
        fail("not in the study, word for word: " + text)
    return "<blockquote>" + md(text) + "</blockquote>"


def md(text):
    text = html.escape(text, quote=False)
    text = re.sub(r"`([^`]+)`", r"<code>\1</code>", text)
    return re.sub(r"\*\*([^*]+)\*\*", r"<strong>\1</strong>", text)


# The stage 2 map's rows, as the study holds them.
map_rows = {}
for m in re.finditer(r"^\| (\d+) \| (.+?) \| (.+?) \| (.+?) \|$", study, re.M):
    map_rows[int(m.group(1))] = (m.group(2), m.group(3), m.group(4))
if len(map_rows) != 23:
    fail("the study's map has %d rows, 23 expected" % len(map_rows))

# ---- the pictures -----------------------------------------------------------------------------------------------
img = out / "img"
if img.exists():
    shutil.rmtree(img)
img.mkdir(parents=True)
ROW_BAND = (520, 100, 1710, 215)  # the row in a 1100x640 picture: the window's body from x 520, the row from y 100
TALL_BAND = (520, 100, 1710, 330)  # two lines of choices, or the long mark's tooltip, which opens below


def shot(theme, look, state, size):
    suffix = "" if size is None else "-" + size
    f = "RebarX-%s-row-%s-%s%s.png" % (theme, look, state, suffix)
    if f not in shots:
        fail("no picture " + f)
        return f
    used.add(f)
    if not (img / f).exists():
        shutil.copy(cap / f, img / f)
    return f


def crop(theme, look, state, band, size):
    f = shot(theme, look, state, size)
    name = "row-%s-%s-%s.png" % (theme, look, state)
    with Image.open(cap / f) as im:
        im.crop(band).save(img / name, optimize=True)
    return name


def figure(src, caption, cls=""):
    return ('<figure class="%s"><a href="img/%s"><img src="img/%s" alt="%s"></a><figcaption>%s</figcaption></figure>'
            % (cls, src, src, html.escape(caption), caption))


LOOK = {"a": "A · concept v26's group", "b": "B · Claude's segmented control", "c": "C · Windows' own buttons"}
THEME = {"clay-light": "Clay light", "clay-dark": "Clay dark", "mint-light": "Mint light", "mint-dark": "Mint dark",
         "contrast": "contrast theme (simulated)"}


def windows(state, looks, themes, size):
    cells = "".join(figure(shot(t, l, state, size), "%s, %s, %s" % (
        LOOK[l], THEME[t], DRAWN.get(size or capture_size(t, l, state), "?"))) for t in themes for l in looks)
    return '<div class="grid g%d">%s</div>' % (len(looks), cells)


def capture_size(theme, look, state):
    return shots.get("RebarX-%s-row-%s-%s.png" % (theme, look, state), {}).get("size", "?")


def rows(state, looks, themes, band=ROW_BAND, size="1100x640"):
    return '<div class="strips">%s</div>' % "".join(
        figure(crop(t, l, state, band, size), "%s, %s: the row at the picture's own pixels" % (LOOK[l], THEME[t]), "strip")
        for t in themes for l in looks)


# ---- the page -----------------------------------------------------------------------------------------------------
P = []
add = P.append
CL = list(PACKS)
names = [n for _, _, n in CL]


def per_pack(values):
    return ", ".join("%s %s" % (n, v) for n, v in zip(names, values))


A_fill = [tr(p, "A", "the chosen state: its fill against the ground") for p, _, _ in CL]
A_edge = [tr(p, "A", "the group's edge (input) against the ground") for p, _, _ in CL]
A_rest = [tr(p, "A", "a choice at rest: words on the ground") for p, _, _ in CL]
B_raise = [tr(p, "B", "the chosen state: the raised choice (card) against the track") for p, _, _ in CL]
B_edge = [tr(p, "B", "the chosen state: its edge (border-control-hover) against the track") for p, _, _ in CL]
B_track = [tr(p, "B", "the track against the ground") for p, _, _ in CL]
C_face = {t: cp(t, "chosen fill vs unchosen face") for _, t, _ in CL}
C_edges = {t: cp(t, "chosen edge vs unchosen edge") for _, t, _ in CL}
C_focus = {}
for t in ("clay-light", "clay-dark"):
    cues = cpix[t].get("focus cue") or []
    if len(cues) != 1:
        fail("look C: %d focus cues in %s, 1 expected" % (len(cues), t))
        C_focus[t] = "?"
    else:
        C_focus[t] = ratio(cues[0]["focused vs chosen fill"])
for t in ("clay-dark", "mint-dark"):
    if cpix[t]["colours"]["chosen edge"] != cpix[t]["colours"]["unchosen edge"]:
        fail("look C: the page says the edges are one colour in %s, and they are not" % t)
A_min = need(int(min(tok(p, "A", "the chosen state: its fill against the ground")["ratio"] for p, _, _ in CL)))

OPTIONS = [
    ("A · Concept v26's group", True,
     "One bordered group, its choices touching, as concept v26 draws it; Supabase's toggle group spaces its items "
     "(<code>toggle-group.tsx@86c813ec:22</code>), as C does. The chosen type is filled with the text colour, its mark "
     "in the page colour: %s against the page. The group's edge: %s. The other marks: %s. Every colour is the pack's "
     "own but the error mark, Windows' own grid glyph. The window draws it over Windows' own radio buttons, so the keys "
     "and focus stay Windows'. It needs your exception to native-first." % (
         per_pack(A_fill), per_pack(A_edge), per_pack(A_rest)),
     "The choice decides which rows the three tables show, and A shows it at over %s in every pack, where WCAG 1.4.11 "
     "asks %s. It is Supabase's own checked look, the text colour with the page colour's words (<code>checkbox.tsx@86c813ec:24</code>, "
     "<code>radio-group.tsx@86c813ec:85</code>), and concept v26 draws the row this way; the owner asked for the concept "
     "or better (#1357)." % (A_min, need(3))),
    ("B · Claude's segmented control", False,
     "A grey track, the chosen type raised on it with an edge. The raised choice against the track: %s, under %s, so "
     "its edge carries the choice: %s. The track against the page: %s. Supabase draws this kind of choice as separate "
     "cards (<code>RadioGroupLargeItem</code>): B takes its unchosen card's fill for the track "
     "(<code>bg-surface-200</code>, <code>radio-group.tsx@86c813ec:61</code>, which <code>compat.css@86c813ec:30</code> "
     "maps to the pack's muted) and its chosen card's edge (<code>border-control-hover</code>, <code>:66</code>). One "
     "track with a raised choice is Claude's segmented control (oxygen#5), measured in light only: the raised choice's "
     "fill, the pack's card, and B's dark look have no source. Under the pointer only a mark's words change, as on "
     "Supabase's tabs (<code>tabs.tsx@86c813ec:29</code>). The window draws it over Windows' own radio buttons. It needs "
     "your exception to native-first." % (per_pack(B_raise), need(3), per_pack(B_edge), per_pack(B_track)), None),
    ("C · Windows' own buttons", False,
     "Windows' own push-like radio buttons: no exception needed. In a light pack the chosen button is light blue with a "
     "blue edge: its fill is %s against an unchosen button's, its edge %s against theirs. In a dark pack the window asks "
     "Windows for its dark look, and there both edges are one grey (%s), so only the fill shows the choice: %s in Clay "
     "dark and %s in Mint dark, under %s. Windows' focus cue on the chosen button is %s in Clay dark. Windows draws no "
     "error mark on a button: only the line and the tooltip say that a type is left out." % (
         C_face["clay-light"], C_edges["clay-light"], C_edges["clay-dark"], C_face["clay-dark"], C_face["mint-dark"],
         need(3), C_focus["clay-dark"]), None),
]
QUESTION = "How should Cage's pile-type row mark the chosen type? A and B need your exception to native-first."

# The keyboard's ring and its band (A and B): the pairs section 3 states, each held to pass.
ring_bg_min = need(int(min(min(tok(p, look, "the focus ring (ring) against its band (background)")["ratio"]
                               for look in ("A", "B")) for p, _, _ in CL)))
band_fill_min = need(int(min(tok(p, "A", "the focus band (background) against the chosen fill inside it")["ratio"] for p, _, _ in CL)))
for p, _, _ in CL:
    for look, pair in (("A", "the focus ring (ring) against its band (background)"),
                       ("A", "the focus band (background) against the chosen fill inside it"),
                       ("B", "the focus ring (ring) against its band (background)"),
                       ("B", "the focus ring (ring) against the track it sits on")):
        if not tok(p, look, pair)["passes"]:
            fail("section 3 says these pairs pass, and %s %s %r does not" % (p, look, pair))
    if tok(p, "B", "the focus band (background) against the raised choice inside it")["passes"]:
        fail("section 3 says B's band is close to the raised choice's colour, and in %s it stands apart from it" % p)

add("<header><h1>RebarX: how Cage's pile-type row shows the chosen type</h1>")
add('<p class="lead">Cage\'s page gets a row above its three tables: «Pile type», one choice for each pile type in the '
    "workbook, and under it the chosen type's line. The three tables show the chosen type's zones. One question: how "
    "the row marks the chosen type. Three looks are drawn below by the real window, in every state, side by side. "
    "<strong>A is recommended.</strong></p>")
if not TESTS_SHA.startswith(sha_a) and not sha_a.startswith(TESTS_SHA):
    fail("the runs after every fix (%s) are not at the row's tests' commit (%s)" % (sha_a, TESTS_SHA))
if not run_sha or (not TESTS_SHA.startswith(run_sha.group(1)) and not run_sha.group(1).startswith(TESTS_SHA)):
    fail("the row's tests did not run at their commit (%s)" % TESTS_SHA)
add('<p class="meta">#1299, part 1299c, the design study\'s stage 6, after stage 5\'s review (section 9). '
    "Pictures: the gallery, on a hidden desktop at %s, from branch <code>claude/vibrant-bardeen-840594</code> at "
    "<code>%s</code>, the study's branch: nothing merges before your answer. %s %d pictures. Each picture opens at full "
    "size when pressed.</p></header><main>" % (scale, html.escape(a.sha), (
        "Section 5's tests ran at the same commit, but for the runs it names on older code." if TESTS_SHA == a.sha else
        "Section 5's tests of the row ran at <code>%s</code>, but for the runs it names on older code; the pictures' "
        "commit adds to it only the gallery's state of a type of no pile and comment lines, as git checks each time "
        "this page is built." % html.escape(TESTS_SHA)), len(shots)))


def options(opts):
    add('<div class="options">')
    for label, rec, text, why in opts:
        add('<div class="option%s">%s<h3>%s</h3><p class="outcome">%s</p>%s</div>' % (
            " recommended" if rec else "", '<p class="badge">Recommended</p>' if rec else "", label, text,
            '<p class="why"><strong>Why:</strong> %s</p>' % why if why else ""))
    add("</div>")


def hexrgb(h):
    return tuple(int(h[i:i + 2], 16) for i in (1, 3, 5))


def ring_box(theme, look, state, ring_hex):
    """The focused choice's box in a 1100x640 picture: the extent of the pixels exactly in the ring's colour, in the row."""
    with Image.open(cap / shot(theme, look, state, "1100x640")) as im:
        part = im.convert("RGB").crop(ROW_BAND)
    target, data, (w, h) = hexrgb(ring_hex), part.load(), part.size
    hits = [(x, y) for y in range(h) for x in range(w) if data[x, y] == target]
    if not hits:
        fail("no pixel of the ring's colour %s in %s %s %s" % (ring_hex, theme, look, state))
        return None
    xs, ys = [p[0] for p in hits], [p[1] for p in hits]
    return (min(xs) + ROW_BAND[0], min(ys) + ROW_BAND[1], max(xs) + 1 + ROW_BAND[0], max(ys) + 1 + ROW_BAND[1])


ZOOM, ZOOM_MARGIN = 6, 8


def zoom(theme, look):
    """The focused chosen choice at the picture's own pixels made 6 times larger, found by the ring's colour. Across its
    left side at mid-height: the ring, then the band of the page colour, then the choice's own fill, each checked."""
    pack = next(p for p, t, _ in CL if t == theme)
    ring_hex = tok(pack, "A", "the focus ring (ring) against the chosen fill it sits on")["fg"]
    page_hex = tok(pack, "A", "the focus band (background) against the chosen fill inside it")["fg"]
    box = ring_box(theme, look, "focused", ring_hex)
    if box is None:
        return ""
    ring_px = round(const["(ring)"] * dpis_value / 96.0)
    band_px = round(const["(band)"] * dpis_value / 96.0)
    with Image.open(cap / shot(theme, look, "focused", "1100x640")) as im:
        rgb = im.convert("RGB")
        mid = (box[1] + box[3]) // 2
        across = [rgb.getpixel((box[0] + i, mid)) for i in range(ring_px + band_px + 1)]
        if across[:-1] != [hexrgb(ring_hex)] * ring_px + [hexrgb(page_hex)] * band_px or across[-1] == hexrgb(page_hex):
            fail("%s %s focused: across the ring's left side %s, not %d px of %s, %d of %s, then the fill" % (
                theme, look, ["#%02X%02X%02X" % c for c in across], ring_px, ring_hex, band_px, page_hex))
        z = rgb.crop((box[0] - ZOOM_MARGIN, box[1] - ZOOM_MARGIN, box[2] + ZOOM_MARGIN, box[3] + ZOOM_MARGIN))
        z = z.resize((z.width * ZOOM, z.height * ZOOM), Image.NEAREST)
        name = "zoom-%s-%s-focused.png" % (theme, look)
        z.save(img / name, optimize=True)
    return figure(name, "%s, %s: the focused choice at 6 times the picture's pixels" % (LOOK[look], THEME[theme]), "zoom")


dpis_value = next(iter({s["windowDpi"] for s in shots.values()}))
add('<section id="question"><h2>1 · The question</h2><h3>Which look marks the chosen type?</h3>')
options(OPTIONS)
add(quote("This choice decides which rows the three tables show, so it must not be missed."))
add(quote("A and B are drawn by the window, which is an exception to native-first that the owner approves with its "
          "reason, as for B1b's rows (#1027). C is native."))
add("<p><strong>The reason for the exception, if A or B is chosen:</strong> in a dark window C's chosen button differs "
    "from the others only by its fill, %s and %s against an unchosen button in Clay dark and Mint dark, under WCAG "
    "1.4.11's %s; Windows' focus cue on it is %s in Clay dark; and C can show no error mark on a type the drawings leave "
    "out. The chosen look is then listed in the design profile's native list (section 3), with this reason.</p>" % (
        C_face["clay-dark"], C_face["mint-dark"], need(3), C_focus["clay-dark"]))
add("</section>")

add('<section id="side"><h2>2 · Side by side</h2>')
add("<p>Each caption gives the window's size as the gallery drew it, the size it was given: #1545 stopped the "
    "gallery drawing every window taller (#1526).</p><h3>The whole window, Clay light and Clay dark, %s</h3>" % (
        DRAWN.get("1100x640", "?")))
add(windows("three-types", "abc", ["clay-light", "clay-dark"], "1100x640"))
add("<h3>The row at the picture's own pixels</h3>")
add(rows("three-types", "abc", ["clay-light", "clay-dark", "mint-light", "mint-dark"]))
add("<h3>A Windows contrast theme</h3><p>Simulated with this machine's own system colours, as the gallery's other "
    "contrast states are: B draws as A there, and C as Windows draws it now.</p>")
add(rows("three-types", "ac", ["contrast"]))
add(windows("three-types", "ac", ["contrast"], "1100x640"))
add("<h3>Mint, the whole window</h3>")
add(windows("three-types", "abc", ["mint-light", "mint-dark"], "1100x640"))
add("<h3>The narrowest window, %s</h3>" % DRAWN.get("600x400", "?"))
add(windows("three-types", "abc", ["clay-light", "clay-dark", "mint-light", "mint-dark"], "600x400"))
add(windows("three-types", "ac", ["contrast"], "600x400"))
add("</section>")

STATES = [
    ("twelve-types", "Twelve types", "P1 to P12 keep one line in every look, even in the narrowest window.", ROW_BAND),
    ("forty-types", "Forty types", "P1 to P40, P1 chosen. The choices take at most %d lines, this study's own bound; past "
     "it they scroll inside the row, beside Windows' own scrollbar (dark in a dark pack), and the tables keep the rest of "
     "the page. In the wide window A and B fit the forty on two lines; C's buttons are wider and %s apart, so C "
     "scrolls. In the narrowest every look scrolls." % (const.get("MaxLines", -1), dip("Gap")), TALL_BAND),
    ("forty-types-last-chosen", "Forty types, the last chosen", "P40 chosen: the row opens scrolled, so the chosen type "
     "is in view.", TALL_BAND),
    ("error", "A type the drawings leave out, chosen", "P3 is typed twice in Pile types, so the drawings leave it out "
     "(Error); P3 is chosen. A and B put the error mark (a red circle with a white «!») before its mark, and the line "
     "ends «… · 1 pile · mass per pile – · Not drawn (Error)»: the core keeps no type under a mark typed twice, so the "
     "sheet prints no mass for P3, and the line shows the dash. C cannot draw the mark on Windows' button: only the "
     "line and the tooltip say it. The words «Not drawn (Error)» are an enum's name, as the Drawing tab shows them: "
     "#1464 changes both together.", ROW_BAND),
    ("error-not-chosen", "A type the drawings leave out, not chosen", "P3 left out, P1 chosen: A and B mark P3 before it "
     "is chosen. C shows nothing on P3; its tooltip says why.", ROW_BAND),
    ("nothing-drawn", "Nothing can be drawn", "The drawings cannot be made at all: here the gallery's store refuses Pile "
     "caps, as Excel refuses a table while a cell is being edited (Busy). The cause is in no type, so no type is marked, "
     "and the line says it once, in the page's own words for a table not read: «… · mass per pile – · Not drawn: the "
     "table RebarX_PileCaps could not be read (Busy)», its mass the dash, as no schedule can be read. Both name the "
     "table as Excel does (<code>TableSchema.DefaultName</code>). RebarX's log has the line the page writes for any "
     "table it could not read: «RebarX could not read RebarX_PileCaps (Busy): no detail». Rounds 2 to 4 of this page "
     "quoted the table as «Pile caps», which the product never says. The Drawing tab's own log line is written only when its drawing throws, which "
     "a refused read does not. Round 1 marked every type here; round 2 found that wrong (section 9).", ROW_BAND),
    ("focused", "The chosen type focused", "Tab enters the row on the chosen type. A and B: the canvas's ring over its "
     "halo (#149), read from the canvas: %s in the pack's ring colour with %s of the page colour between it and the "
     "choice, the shape of Supabase's toggle ring (<code>focus-ring</code>). Supabase's ring lies outside its toggle; "
     "this one lies inside the choice, as the window's rings do, since A's choices touch and B's sit on a track. "
     "Its corners are the "
     "choice's own, as Supabase's ring takes its toggle's: rounded at the line's ends, square in A where a choice "
     "touches the next. The ring against the band is over %s in both looks and every pack, the band against A's chosen "
     "fill over %s; in B the band lies over the raised choice's edge, close to the choice's own colour (section 6). "
     "Below the pictures, the focused choice at 6 times their pixels. C: Windows' own dotted rectangle, %s on the "
     "chosen fill in Clay light and %s in Clay dark (section 6)." % (
         dip("(ring)"), dip("(band)"), ring_bg_min, band_fill_min, C_focus["clay-light"], C_focus["clay-dark"]), ROW_BAND),
    ("long-mark", "A long mark", "A fourth type, «P4-NORTH-ABUTMENT-TEMPORARY», is cut with an ellipsis at %s, never "
     "inside a letter and its marks, and its tooltip holds the whole mark. The gallery opens the tooltip at the "
     "choice's foot (<code>ChoiceRow.ShowTip</code>); a pointer resting on the choice opens it beside the pointer." % dip("Cap"), TALL_BAND),
    ("one-type", "One type", "A one-type workbook: the row shows its one choice, chosen.", ROW_BAND),
    ("kept-after-recognize-again", "Kept after Recognize again", "P2 chosen, then the page's Recognize again pressed: the "
     "tables are read again, and P2 stays chosen.", ROW_BAND),
]
add('<section id="states"><h2>3 · Every state</h2><p>Each state in A, B and C, in Clay light and Clay dark, at %s '
    "and %s as drawn, unless its heading says otherwise. The three types of section 2 are the first state.</p>" % (
        DRAWN.get("1100x640", "?"), DRAWN.get("600x400", "?")))
for state, title, text, band in STATES:
    add('<h3 id="%s">%s</h3><p>%s</p>' % (state, title, text))
    add(rows(state, "abc", ["clay-light", "clay-dark"], band))
    add(windows(state, "abc", ["clay-light", "clay-dark"], "1100x640"))
    add(windows(state, "abc", ["clay-light", "clay-dark"], "600x400"))
    if state == "focused":
        add('<div class="grid g4">%s</div>' % "".join(zoom(th, lk) for th in ("clay-light", "clay-dark") for lk in "ab"))
add('<h3 id="types-not-read">Pile types not read (in A: with no choices, no look changes it)</h3><p>Pile types is not '
    "in the workbook: the row shows no choices, and says why in the page's own words; the tables show every type.</p>")
add(rows("types-not-read", "a", ["clay-light", "clay-dark"], TALL_BAND))
add(windows("types-not-read", "a", ["clay-light", "clay-dark"], "1100x640"))
add(windows("types-not-read", "a", ["clay-light", "clay-dark"], "600x400"))
add('<h3 id="filtered-to-nothing">Filtered to nothing (in A: the state is the tables\' words)</h3><p>P4 chosen, which '
    "has no zones yet: each table names the type, «No longitudinal zones for P4 yet.», with its «Add zone». With no "
    "zones the drawings leave P4 out, so the row marks it as in the error state. The core's Error for it (Z-02, no "
    "zones) stops every bar of P4, so the sheet leaves it out too, and the line's mass per pile is the dash.</p>")
add(windows("filtered-to-nothing", "a", ["clay-light", "clay-dark"], "1100x640"))
add(windows("filtered-to-nothing", "a", ["clay-light", "clay-dark"], "600x400"))
add('<h3 id="no-piles">A type of no pile (in A: the state is the line\'s mass)</h3><p>P2 chosen, its Pile count typed 0 '
    "and no pile standing for it: the core counts that an Info alone (P-03), so the drawings and the sheet keep P2, "
    "and the sheet prints no Mass per pile for it (#1449 A). The line ends «0 piles · mass per pile –», the mass the "
    "dash. Its reason is the «0 piles» just before it: #1378's row 15 puts a dash's reason in Pile types' Checks, which "
    "#1378's part 2 adds and which counts Errors and Warnings only (#1378 Q3 A), so it says nothing of an Info.</p>")
add(rows("no-piles", "a", ["clay-light", "clay-dark"], ROW_BAND))
add(windows("no-piles", "a", ["clay-light", "clay-dark"], "1100x640"))
add(windows("no-piles", "a", ["clay-light", "clay-dark"], "600x400"))
for state, title, text in [
        ("hover", "Under the pointer (A and B: Windows draws C's)", "The pointer on P2: A fills it with the pack's "
         "accent, as Supabase's outlined toggle does (<code>toggle.tsx@86c813ec:16</code>, <code>hover:bg-accent</code>); B "
         "writes its mark in the text colour and fills nothing, as Supabase's tabs do "
         "(<code>tabs.tsx@86c813ec:29</code>). Supabase's <code>RadioGroupLargeItem</code> fills its card on hover "
         "(<code>radio-group.tsx@86c813ec:65</code>); B, a track, does not. A tooltip opens only under a resting pointer, "
         "and only where a choice has one: a cut mark, or a type left out."),
        ("pressed", "Pressed (A and B)", "P2 pressed: in each look it looks as it does under the pointer. The study's "
         "map gave accent to both in every look (row 9); that holds for A only (section 4).")]:
    add('<h3 id="%s">%s</h3><p>%s</p>' % (state, title, text))
    add(rows(state, "ab", ["clay-light", "clay-dark"], ROW_BAND, None))
    add(windows(state, "ab", ["clay-light", "clay-dark"], None))
add("</section>")

# The reference sheet: the parts pictures, and the map's rows for each marker.
markers = [("1", "The label «Pile type»", [5]), ("2", "Choice P1, chosen", [6, 7, 8, 10]), ("3", "Choice P2", [6, 9]),
           ("4", "Choice P3", [6, 9]), ("5", "The chosen type's line", [15, 16, 17]),
           ("·", "The focus ring (the focused state)", [11]), ("·", "Many types (the forty-types states)", [12]),
           ("·", "A long mark (the long-mark state)", [13]), ("·", "The error mark (the error states)", [18])]
FIXES = {
    5: "Round 1: re-cited; sentence case is <code>copywriting.mdx@86c813ec:229-232</code>.",
    9: "Round 2: true of A only. B's hover and press change only a mark's words, muted to the text colour, as Supabase's "
       "tabs do (<code>tabs.tsx@86c813ec:29</code>, <code>text-foreground-lighter hover:text-foreground</code>): S. "
       "Supabase's <code>RadioGroupLargeItem</code> fills on hover (<code>radio-group.tsx@86c813ec:65</code>); B does not. "
       "C's are Windows' own: T.",
    10: "Round 1: classes part by part. A is S: Supabase's own checked state (<code>checkbox.tsx@86c813ec:24</code>, "
        "<code>bg-foreground</code> with <code>text-background</code>; <code>radio-group.tsx@86c813ec:85</code>); its "
        "choices touching in one group are concept v26's, where Supabase's toggle group spaces them "
        "(<code>toggle-group.tsx@86c813ec:22</code>). C is T (profile section 3). Round 2, B: its track is "
        "<code>RadioGroupLargeItem</code>'s unchosen fill (<code>radio-group.tsx@86c813ec:61</code>) and its raised "
        "choice's edge the chosen card's (<code>:66</code>), both S; one track with a raised choice, the raised fill and "
        "B's dark look are N: Claude's control was measured in light only (oxygen#5).",
    11: "Round 2 made it S as Supabase's <code>focus-inset</code>; round 3 found that wrong: <code>focus-inset</code> is "
        "for flush surfaces such as table rows, and rounds every corner (<code>utilities.css@86c813ec:191, 200-208</code>). "
        "It is S, the toggle's own <code>focus-ring</code> (<code>toggle.tsx@86c813ec:10</code>; "
        "<code>utilities.css@86c813ec:196-198</code>, <code>ring-2</code> with <code>ring-offset-2</code> of the "
        "background), drawn inside the choice as the window's ring is (T: a choice paints only itself; A's choices "
        "touch, B's sit on a track). The band is the offset. Round 4: the ring and the band are the canvas's ring and "
        "halo, read from the canvas (#149 -7800403240). For the Clay packs (#306 -7800605080), #887 -7881855932 "
        "records Claude's ring as <code>1 px, offset 2</code>: the same offset; the width is #149's, the owner's "
        "answer. Its corners are the choice's own, as Supabase's ring takes its toggle's.",
    12: "Round 1: at most %d lines, then the choices scroll inside the row with the chosen one in view: this study's own "
        "bound." % const.get("MaxLines", -1),
    13: "Round 1: cut by text elements, so a letter and its marks stay whole. Round 2: the cut is not R: it is the "
        "window's own <code>EndEllipsis</code> reused (one feature in one place); the whole mark in a tooltip is a gap "
        "whose source is Microsoft's Windows guide (Tooltips and Infotips, «Full name infotips»): its gap row lands in "
        "Oxygen with the build.",
    15: "Round 1: «Ø1200 mm», «cage length 18000 mm»: the tables' own number format and header, as the two sit on one "
        "screen. Round 5: the line ends with the type's mass per pile, from #1378 (below).",
    16: "Round 2: R by the rule «one feature in one place»; the code cited is where that feature already lives.",
    17: "Round 2: as row 16.",
    18: "Round 2: not G. Oxygen 0036 covers a table's rows, not a choice, so the glyph on a choice is a gap: its source is "
        "Windows Forms' own row error glyph (<code>DataGridView</code>), the one sign for an error across the window; its "
        "gap row lands in Oxygen with the build. Where nothing can be drawn no type is marked (section 3). The words "
        "«Not drawn (Error)»: #1464.",
}
add('<section id="sheet"><h2>4 · The reference sheet</h2><p>The numbered markers on these pictures name the parts. '
    "Each part's rows are quoted from the study's map (#1299, stage 2), word for word; the last column says what stage 5's "
    "four rounds corrected.</p>")
add('<div class="grid g3">%s</div>' % "".join(figure(shot("clay-light", l, "parts", None), "%s, Clay light, with markers" % LOOK[l]) for l in "abc"))
add('<div class="wide"><table><thead><tr><th>Marker</th><th>Part</th><th>Map row</th><th>Element</th><th>Reference</th>'
    "<th>Class</th><th>Corrected in stage 5</th></tr></thead><tbody>")
for n, part, refs in markers:
    for i, r in enumerate(refs):
        if r not in map_rows:
            fail("no map row %d" % r)
            continue
        e, ref, cls = map_rows[r]
        lead = "<td rowspan=%d>%s</td><td rowspan=%d>%s</td>" % (len(refs), n, len(refs), part) if i == 0 else ""
        add("<tr>%s<td>%d</td><td class=\"q\">%s</td><td class=\"q\">%s</td><td class=\"q\">%s</td><td>%s</td></tr>" % (
            lead, r, md(e), md(ref), md(cls), FIXES.get(r, "")))
add("</tbody></table></div>")
add("<h3>Decided or corrected since stage 3</h3><ul>")
LINE = sorted(set(re.findall(r"The chosen type's line «([^»]+)»", (pathlib.Path(a.cap) / "markers.md").read_text(encoding="utf-8"))))
if len(LINE) != 1 or not re.search(r" · mass per pile \d+\.\d kg$", LINE[0]):
    fail("markers: the parts states' line is not one line ending with its mass per pile: %s" % LINE)
add("<li><strong>The line's words</strong> (row 15): «%s», as the parts pictures show it, "
    "with a space before each unit (Microsoft Writing Style Guide, Units of measure terms; Supabase's copywriting guide "
    "has no rule on units). Its text is %s, as Supabase's form description (<code>form.tsx@86c813ec:144</code>, "
    "<code>text-sm</code>), where row 15 said 12.</li>" % (html.escape(LINE[0] if LINE else "?", quote=False), dip("WordsText")))
add("<li><strong>The error mark</strong> (row 18) is Windows' own grid error glyph (DataGridView's <code>error.bmp</code>, "
    "the one the tables' rows show): a red circle with a white «!», the one colour on the row that is not the pack's. "
    "C cannot show it. It marks a type the drawings leave out; where nothing can be drawn at all, no type is marked and "
    "the line says why once (section 3).</li>")
add("<li><strong>A cut mark</strong> (row 13): its tooltip holds the whole mark (Microsoft's Windows guide, Tooltips and "
    "Infotips, «Full name infotips»). The cap, %s, is this study's own value.</li>" % dip("Cap"))
add("<li><strong>The tooltip</strong> opens only under a resting pointer, and only on a choice that has one: a cut "
    "mark's whole mark, a left-out type's reason, or both. It goes when the pointer leaves, on a press, or on Escape "
    "while a choice has the keyboard's focus; else Windows takes it down after %s, the longest its tooltip allows. "
    "WCAG 2.2 1.4.13 asks that content shown on hover can be put away without moving the pointer, and that it stays "
    "while the pointer rests on it. Two parts fall short: Escape puts it away only while a choice has the keyboard's "
    "focus, and the time ends it while the pointer still rests. The window's other hover tooltips share both: filed "
    "for the window as #1517. Whether the pointer can move onto the tooltip without closing it is Windows' own "
    "tooltip's behaviour, not tested here. The keyboard needs no tooltip: an arrow "
    "chooses as it moves, so the line under the row says the same words for the type it lands on. In C, where no mark "
    "is drawn, an unchosen type's reason shows only in its tooltip or once it is chosen.</li>" % ms("32767"))
BARE = "the focus ring (ring) against the chosen fill it sits on"
add("<li><strong>The focus ring</strong> (row 11) is the canvas's ring over its halo, the owner's answer on #149: %s "
    "with %s of the page colour between it and the choice, read from the canvas's own values, in the shape of "
    "Supabase's toggle ring, <code>focus-ring</code>. It is drawn inside the choice, as the window's rings are. The "
    "window has no one rule for a ring over a fill yet: its other rings, the tree's, the strips' and the close "
    "button's, are a bare ring with no band, and the dialog family brings a third form (#1515); filed as #1542. A bare "
    "ring on A's chosen fill would be %s in Clay light, %s in Clay dark and %s in Mint dark (%s in Mint light), under "
    "%s in three packs, so the row takes the canvas's form. Its corners are the choice's own: rounded at the line's "
    "ends, square in A where a choice touches the next.</li>" % (
        dip("(ring)"), dip("(band)"), ratio(tok("clay.light", "A", BARE)["ratio"]),
        ratio(tok("clay.dark", "A", BARE)["ratio"]), ratio(tok("supabase.dark", "A", BARE)["ratio"]),
        ratio(tok("supabase.light", "A", BARE)["ratio"]), need(3)))
if sum(1 for p, _, _ in CL if tok(p, "A", BARE)["ratio"] < 3) != 3 or tok("supabase.light", "A", BARE)["ratio"] < 3:
    fail("the bare ring on A's chosen fill is not under 3:1 in exactly Clay light, Clay dark and Mint dark")
add("<li><strong>The label</strong> starts where the tables' captions start: both are inset by Windows' own text "
    "margin, measured from the drawn text.</li>")
add("<li><strong>Sizes:</strong> each choice %s high, %s padding, %s text, corner radius %s. Each choice is at least as "
    "wide as it is high, %s, so a one-letter mark is still a target over WCAG 2.2's 24 by 24 (2.5.8): Supabase's toggle "
    "sets no width. Between the label and the choices, %s: this study's own value, which concept v26 also has (the "
    "concept governs nothing). A and B are one group, with no space between choices; C's buttons are %s apart "
    "(<code>toggle-group.tsx@86c813ec:22</code>). B's raised choice sits %s inside its track (no record measures "
    "Claude's), the error mark %s before its mark, and the line %s under the choices: this study's own values.</li>" % (
        dip("ChoiceHeight"), dip("ChoicePadding"), dip("ChoiceText"), dip("Radius"), dip("MinWidth"), dip("LabelGap"),
        dip("Gap"), dip("Inset"), dip("GlyphGap"), dip("LineGap")))
add("<li><strong>A type retyped in another case</strong> (P2 becomes p2 in Pile types) stays chosen, spelled as the "
    "table spells it now, as the tables match marks; before round 2 the next change of the tables threw on Excel's "
    "thread (section 9). A test retypes it and changes the tables twice.</li>")
add("<li><strong>The Drawing tab keeps its own type picker</strong> (#1379): this row chooses only which zones Cage's "
    "tables show.</li>")
add("<li><strong>The type's mass per pile ends the line.</strong> #1378's map puts it there (its row 4, -7943814720), "
    "and the coordinator moved it from #1378's part 2 into this study (#1378 -7960577236; #1299 -7962868524), ruling "
    "that the owner's «All six» on #1378 approved it: so it is drawn here before the question, not asked as a new "
    "one. Its words and unit are the owner's answer Q2 on #1378, «Mass per pile» in kg (-7945365417): the line gives "
    "the sheet's by-type column name, lowercased as the line takes a header, then the value and its unit, as it gives "
    "«cover 75 mm». The value is what the sheet prints for the type, read from <code>BbsMasses.KgPerPile</code> and "
    "never worked out again (#1449 A, -7957299383), in the column's own format, one decimal, and in italics as a value "
    "the reading derives (#986). Where the sheet prints none, the line shows (–) in its own muted colour, as "
    "Supabase's grid shows a value it cannot give (<code>QueryPerformanceGrid.tsx@86c813ec:255</code>, "
    "<code>text-muted</code>; #1378's row 15): for a type of no pile, after its «0 piles» (the no-pile state, section "
    "3); for a type the sheet leaves out, whose Errors the Issues tab lists (the filtered-to-nothing state); for a type "
    "the core builds none of, its mark typed twice (the error states); and where no schedule can be read (the "
    "nothing-drawn state). #1378's row 15 puts the reason in Pile types' Checks, which #1378's part 2 adds and which "
    "counts Errors and Warnings only (#1378 Q3 A); a type of no pile is an Info there, so "
    "its reason is the «0 piles» just before the dash. The line reads the one schedule the drawings read for each "
    "change, and the sheet's own split of it, made once for each schedule; with #1378's part 2, both read its one "
    "shared read. The line wraps part by part: where the mass does not fit, it starts a second line under the first, "
    "and nothing is cut.</li>")
add("<li><strong>Other work on the same files:</strong> main is merged into this branch with #1545 (the gallery draws "
    "each window at the size it is given, #1526), #1535 (<code>BbsMasses.KgPerPile</code>) and #1534 (main bars that "
    "stop end at their zone), after #1448, #1475 and #1484. One open PR changes this study's lines: #1562 (#1377 task "
    "2, part 2, stacked on #1519) changes <code>RebarXContent.cs</code>'s page body and <code>RebarXDerived.cs</code> "
    "where this study does, so the two do not merge cleanly. It docks a legend line above a page's first table, naming "
    "the kinds of value the tables show; on Cage the build keeps this row first and puts the legend under it, directly "
    "above the first table, where #1562 places it. #1515 (the dialog family's AlertCard and the window's confirm) "
    "changes <code>WindowView.cs</code> and <code>PageBodyTests.cs</code>, in other lines. #1378's part 2, under way "
    "with no PR yet, gives the tables and the Drawing tab one shared read of the core's results; at the build the "
    "line's mass and the drawings' left-out list read it, and this study's own read goes. No open PR touches "
    "<code>ChoiceRow.cs</code> or its tests. The line's «cover» is the Cover column, as its header says; Bottom cover, "
    "which #1475 added, is not on the line, as the task's line has none.</li></ul></section>")

# Keyboard, screen readers and edges, tested.
KEY_TESTS = [
    ("Tab_enters_on_the_chosen_choice_and_leaves_past_the_scrollbar",
     "Tab enters on the chosen choice; Tab again leaves the row, past its scrollbar; Shift+Tab comes back to the chosen choice."),
    ("The_arrows_move_among_the_choices_and_choose_as_they_move",
     "Right and Down move to the next choice and choose it; Left and Up to the one before. One choice is chosen, and "
     "only it takes Tab."),
    ("An_arrow_wraps_at_the_ends_and_brings_a_choice_out_of_sight_into_view",
     "From the first choice Left goes to the last, out of sight on the last line, and the row scrolls to it; from the "
     "last, Right goes back to the first."),
    ("Space_Enter_and_a_letter_leave_the_choice_where_it_is_and_never_reach_the_workbook",
     "Space, Enter and a letter leave the choice where it is."),
    ("A_screen_reader_reads_the_names_and_hears_a_new_line_while_on_a_choice",
     "What the row gives Windows' UI Automation: a group named «Pile type», its description the chosen type's line; "
     "each choice a radio button named by its mark, checked only when chosen, a left-out type's reason as its "
     "description. A new line is announced while a choice has the keyboard's focus, and not while focus is elsewhere."),
    ("Each_edge_is_one_whole_pixel_in_its_own_colour_at_100_percent",
     "A's and B's edges are one whole pixel of their own colour at 100 %, in four packs, A and B (8 cases)."),
    ("A_choice_is_never_narrower_than_it_is_high",
     "Marks of one letter («I», «1», «B») and «P12»: in A, B and C every choice is at least 24 high and at least as "
     "wide as it is high (3 cases). Before round 2 a one-letter mark gave a choice 19 to 23 wide."),
    ("The_keyboards_ring_has_the_canvas_halo_of_the_page_colour_inside_it",
     "In A and B, P2 chosen and given the keyboard's focus, at 100 % and 150 % in four packs (16 cases): in from the "
     "middle of each side, the ring in its colour, then the band in the page colour, each as wide as the canvas's ring "
     "and halo, read from <code>DrawingCanvas</code> and rounded as the row rounds its sizes, then the choice's own "
     "fill. Named <code>…_has_two_DIP_…</code> until round 4."),
    ("The_keyboards_ring_follows_the_choices_own_corners_in_A",
     "In A, P2 and then P1 chosen and given the keyboard's focus, at 100 % in four packs (4 cases): where the choice "
     "touches the next, the ring's corner is whole in the ring's colour and the band's corner pixel is the page colour; "
     "P1's corner at the line's start stays rounded."),
    ("In_A_the_chosen_fill_stays_inside_the_groups_edge_at_the_lines_ends",
     "In A at 150 %, in four packs (4 cases): at P1's two rounded corners, outside the edge's inner rim, P1 chosen is "
     "the same pixels as P1 at rest, within two levels, so the chosen fill shows nowhere outside the group's edge."),
    ("In_B_the_band_hides_the_raised_choices_edge_at_its_corners",
     "In B at 150 %, P1 chosen and given the keyboard's focus, in four packs (4 cases): at its four corners, inside the "
     "ring, each pixel is a blend of the band's colour and the raised choice's face only, so nothing of the raised edge "
     "shows inside the band."),
    ("Rows_made_at_once_on_several_threads_each_scale_the_error_glyph",
     "Eight threads each make 50 rows at once, and each row scales Windows' error glyph from the one image the rows "
     "share: none of them throws."),
    ("The_arrows_choose_though_the_thread_began_with_a_button_or_Shift_down",
     "The test's thread begins with the left button, or Shift, down in its key state, as one run's thread began with "
     "the left button (2 cases): the tests' walk first sets the key state to nothing down, so Tab still enters the "
     "row, and Right and Down still move and choose. It checks that reset, not the row: with a button really down, "
     "the row chooses nothing on an arrow, as Windows Forms' radio buttons do."),
]
for name, _ in KEY_TESTS:
    if name not in tests:
        fail("no test " + name)
for name in tests:
    if name not in [n for n, _ in KEY_TESTS]:
        fail("a test the page does not name: " + name)
add('<section id="tested"><h2>5 · What the tests check, and what waits for Excel</h2><p>The keys are run by tests '
    "through the window's own key route (<code>NativeKeyRoute</code>), with messages pumped as Excel pumps them, in a "
    "window too small for forty choices, so the row scrolls. In every key test no key reaches the workbook. The run: "
    "%s of %s passed, at <code>%s</code>.</p>" % (run.group(2) if run else "?", run.group(4) if run else "?",
                                                 run_sha.group(1) if run_sha else "?"))
add('<div class="wide"><table><thead><tr><th>Test</th><th>What it checks</th></tr></thead><tbody>')
for name, what in KEY_TESTS:
    add("<tr><td><code>%s</code></td><td>%s</td></tr>" % (name, what))
add("</tbody></table></div>")
add("<p><strong>Screen readers.</strong> The test above reads what the row hands Windows, not what a screen reader then "
    "says. The announcement is a UI Automation notification, as the page's own changes are said "
    "(<code>PageArea.cs:712</code>); when Pile types is not read, the group's description is the note instead of a "
    "line, which the code does and no test checks. What Narrator speaks, and in which order, is heard only in Excel: it "
    "waits for the build, with the chosen look.</p>")
add("<p><strong>Edges.</strong> In every picture of this page (%s), each edge of A and B is %s of exactly its token's "
    "colour, in all four packs, so its contrast is the token's (section 6). At 100 %% the test above checks that each "
    "is one whole pixel. Before round 1's fix an edge at 100 %% was spread over two rows of pixels, under %s. The fix "
    "was taken out on purpose (<code>PixelOffsetMode.Half</code> made <code>Default</code>, at <code>%s</code>): %s of "
    "the edge test's %s cases failed, and the fix was put back.</p>" % (
        scale, edge_px, need(3), brk_sha.group(1) if brk_sha else "?", brk.group(1) if brk else "?",
        brk.group(4) if brk else "?"))
add("<p><strong>The ring's corners.</strong> Before round 3 the ring was rounded at every corner, and A's chosen fill, "
    "square where it touches the next type, showed 2 to 3 pixels of the text colour outside it at those corners "
    "(found by this study in zooms of the focused state, before round 3's review). The ring and its band now take the "
    "choice's own corners, each filled as the space between two shapes on the same corner centres; a 1-pixel pen left "
    "the band's square corner three quarters covered. With the ring's corners all rounded again, on purpose, at "
    "<code>%s</code>: %s of the corner test's %s cases failed, and the fix was put back.</p>" % (
        brk2_sha.group(1) if brk2_sha else "?", brk2.group(1) if brk2 else "?", brk2.group(4) if brk2 else "?"))
add("<p><strong>The edges' corners.</strong> The same zooms showed the edges not holding at the rounded corners. Each "
    "edge was a 1-pixel pen half its width inside its shape, on the shape's own radius, so round a corner it lay inside "
    "the fill's outline: in A the chosen fill showed outside the group's edge at the line's ends, and in B an arc of the "
    "raised choice's edge showed inside the band. Each edge is now its shape filled whole, with the face filled on top, "
    "the same shape an edge inside it on the same corner centres; where the band is drawn it lies over the raised "
    "edge. The two tests above hold this at 150 %%, the pictures' scale. Run on the code before the fix "
    "(<code>%s</code>, the commit that added them), %s of their %s cases failed; for example «%s» and «%s».</p>" % (
        brk3_before.group(1) if brk3_before else "?", brk3.group(1) if brk3 else "?", brk3.group(4) if brk3 else "?",
        html.escape(brk3_seen.get("P1 chosen, against P1 at rest", "?")),
        html.escape(brk3_seen.get("P1 focused, inside its ring", "?"))))
add("<p><strong>The band.</strong> Round 3 found that Supabase's own toggle puts a band of the page colour between its "
    "ring and the toggle (<code>ring-offset-2</code>; section 4, row 11), where this study's band was %s, after WinUI's "
    "focus visual. The band's test above was written first and run on that band (<code>%s</code>): %s of its %s cases "
    "failed, for example <code>%s</code>. The band is now %s. With it put back to %s on purpose, at <code>%s</code>: %s "
    "of the "
    "test's %s cases failed, and the fix was put back. Round 4 found the row typing its own widths beside the "
    "canvas's: it now reads the canvas's. With the canvas's ring and halo made %s for a run, the ring's two tests, its "
    "corners in A and its band, failed %s of %s on the row as it was (<code>%s</code>, its own widths), and passed %s "
    "of %s on the row that reads them (<code>%s</code>); the canvas was put back.</p>" % (
        was_dip, first_sha.group(1) if first_sha else "?", first.group(1) if first else "?",
        first.group(4) if first else "?", html.escape(first_seen), dip("(band)"), was_dip,
        brk6_sha.group(1) if brk6_sha else "?", brk6.group(1) if brk6 else "?", brk6.group(4) if brk6 else "?",
        twin_dip, tb.group(2) if tb else "?", tb.group(5) if tb else "?", twin_typed.group(1) if twin_typed else "?",
        ta.group(3) if ta else "?", ta.group(5) if ta else "?", twin_sha.group(1) if twin_sha else "?"))
add("<p><strong>Two faults that showed only now and then.</strong> Run %d times at <code>%s</code>, the row's tests "
    "lost a test in %d runs, each with «Object is currently in use elsewhere», GDI+'s error when two threads use one "
    "image at once: every row scales Windows' error glyph, as it is made, from one image the rows share, and xunit "
    "runs each test class on a thread of its own. One of those runs also lost the wrap test, with «P1» where «P40» "
    "was due: the second fault's shape, below. The rows now take turns with that image. The glyph's test above makes "
    "rows on eight threads at once; run on the code before the fix (<code>%s</code>, the commit that added it), it "
    "failed with that error.</p>" % (len(runs_b), sha_b, len(lost_b), brk4_before.group(1) if brk4_before else "?"))
add("<p>Run %d times after that fix, at <code>%s</code>, the tests lost the arrows' test in %s: the focus moved from "
    "choice to choice, and nothing was chosen. Run %d times more with a log (<code>%s</code>), they lost it in %s, and "
    "the log showed why: each of the %d times the focus entered a choice, the test thread's key state said the left "
    "mouse button was down, which no test had pressed, and a WinForms radio button chooses on an arrow only while no "
    "mouse button is down. The key tests now start their walk from a key state with nothing down. The last test above "
    "begins its thread with the left button, or Shift, down: run on the key tests as they were before (<code>%s</code>, "
    "the commit that added it), %s of its %s cases failed. After every fix the row's tests passed in %d runs of %d, at "
    "<code>%s</code>, %s tests each. In Excel the thread's key state is the real keyboard's and mouse's, so the row "
    "itself was not "
    "changed for this.</p></section>" % (
        len(runs_m), sha_m, n_runs(len(lost_m)), len(runs_d), sha_d, n_runs(len(lost_d)), reached,
        brk5_before.group(1) if brk5_before else "?", brk5.group(1) if brk5 else "?", brk5.group(4) if brk5 else "?",
        len(whole_a), len(runs_a), sha_a, run_count_a))

# Contrast.
add('<section id="contrast"><h2>6 · Contrast, measured</h2><p>WCAG 2.2 asks %s for text (1.4.3) and %s for what '
    "shows a control's state and its focus (1.4.11). A and B are computed from the packs' own colours, as the row "
    "draws them; C is read from the pictures' pixels, since Windows draws it. <span class=\"bad\">Under the "
    "threshold</span> is marked.</p>" % (need(4.5), need(3)))


def table(title, rows_, cols):
    add("<h3>%s</h3><div class=\"wide\"><table><thead><tr><th>Pair</th>%s<th>Needs</th></tr></thead><tbody>" % (
        title, "".join("<th>%s</th>" % c for c in cols)))
    for label, cells, n in rows_:
        add("<tr><td>%s</td>%s<td>%s</td></tr>" % (label, "".join(cells), need(n)))
    add("</tbody></table></div>")


def cell(r):
    return '<td class="%s">%s</td>' % ("ok" if r["passes"] else "bad", ratio(r["ratio"]))


A_PAIRS = ["a choice at rest: words on the ground", "the chosen choice: words (background) on its fill (foreground)",
           "a choice under the pointer: words (foreground) on accent", "the group's edge (input) against the ground",
           "the chosen state: its fill against the ground", "the chosen state: its fill against a choice under the pointer",
           "the focus ring (ring) against the chosen fill it sits on", "the focus ring (ring) against its band (background)",
           "the focus band (background) against the chosen fill inside it", "the error glyph's circle on the chosen fill",
           "the error glyph's circle on the ground"]
B_PAIRS = ["a choice at rest: words on the track (muted)", "a choice under the pointer: words (foreground) on the track",
           "the chosen choice: words (foreground) on the raised choice (card)", "the track against the ground",
           "the chosen state: the raised choice (card) against the track",
           "the chosen state: its edge (border-control-hover) against the track",
           "the focus ring (ring) against the track it sits on", "the focus ring (ring) against its band (background)",
           "the focus band (background) against the raised choice inside it",
           "the error glyph's circle on the raised choice", "the error glyph's circle on the track"]
LINE = "label, note and line (muted-foreground) on the ground"
for look, pairs in (("A", [LINE] + A_PAIRS), ("B", [LINE] + B_PAIRS)):
    table("Look %s, from the packs' colours" % look,
          [(p, [cell(tok(pid, look, p)) for pid, _, _ in CL], tok(CL[0][0], look, p)["needs"]) for p in pairs], names)
add("<p>B's ring is drawn on the choice's outer %s, where the track lies; the raised choice starts %s inside it, under "
    "the band, which lies over its edge. B's marked rows are the ones its option names (section 1): the track and the "
    "raised choice are close to the page and to each other, so the raised choice's edge carries the chosen state and "
    "the ring, with the page colour inside it, carries the focus; the band is close to the raised choice's own colour, "
    "as the page and the choice are.</p>" % (dip("(ring)"), dip("Inset")))
C_PAIRS = [("the chosen button's words on its fill", "chosen words on chosen fill", 4.5),
           ("an unchosen button's words on its face", "unchosen words on unchosen face", 4.5),
           ("the chosen state: its fill against an unchosen face", "chosen fill vs unchosen face", 3.0),
           ("the chosen state: its edge against an unchosen edge", "chosen edge vs unchosen edge", 3.0),
           ("the chosen fill against the page", "chosen fill vs ground", 3.0),
           ("the chosen edge against the page", "chosen edge vs ground", 3.0),
           ("the chosen edge against its fill", "chosen edge vs chosen fill", 3.0),
           ("an unchosen face against the page", "unchosen face vs ground", 3.0),
           ("an unchosen edge against the page", "unchosen edge vs ground", 3.0)]


def ccell(theme, key, n):
    v = cpix[theme]["pairs"].get(key)
    if v is None:
        fail("look C: no %r in %s" % (key, theme))
        return "<td>?</td>"
    note = " (the face is the page)" if key == "unchosen face vs ground" and cpix[theme].get("unchosen face is the ground") else ""
    return '<td class="%s">%s%s</td>' % ("ok" if v >= n else "bad", ratio(v), note)


table("Look C, read from the pictures", [(label, [ccell(t, k, n) for _, t, _ in CL], n) for label, k, n in C_PAIRS], names)
COLOURS = [("the page", "ground"), ("the chosen button's fill", "chosen fill"), ("its edge", "chosen edge"),
           ("its words", "chosen words"), ("an unchosen button's face", "unchosen face"), ("its edge", "unchosen edge"),
           ("its words", "unchosen words")]
add("<h3>Look C's colours, as Windows draws them</h3><div class=\"wide\"><table><thead><tr><th>Part</th>%s</tr></thead>"
    "<tbody>" % "".join("<th>%s</th>" % n for n in names))
for label, key in COLOURS:
    add("<tr><td>%s</td>%s</tr>" % (label, "".join("<td><code>%s</code></td>" % cpix[t]["colours"].get(key, "?") for _, t, _ in CL)))
add("</tbody></table></div>")
add("<p>C's focus cue is Windows' own dotted rectangle, read where the focused picture differs from the unfocused one "
    "inside the chosen button: %s on the chosen fill in Clay light, %s in Clay dark. The focused state is drawn in Clay "
    "only.</p>" % (C_focus["clay-light"], C_focus["clay-dark"]))
tip = tok(TOOLTIP, "A", "the tooltip's words on its face")
add("<p>The tooltip is Windows' own, the same in every pack: its words <code>%s</code> on <code>%s</code>, %s (read from "
    "the long-mark pictures).</p>" % (tip["fg"], tip["bg"], ratio(tip["ratio"])))
ct = [r for r in tokens if r["theme"] == CONTRAST]
table("A Windows contrast theme (simulated with this machine's system colours)",
      [(r["pair"], [cell(r)], r["needs"]) for r in ct], ["This machine"])
hl = tok(CONTRAST, "A", "the chosen choice: HighlightText on Highlight")
hl_exact = "%.3f:1" % exact(hl["fg"], hl["bg"])
shown.add(hl_exact)
add("<p>In the simulated contrast theme, this machine's own highlight pair, white on blue, comes to %s, just under %s; "
    "a real contrast theme brings its own pair. The error mark there is %s on the highlight, so the line's words carry "
    "the error.</p></section>" % (hl_exact, need(4.5), tr(CONTRAST, "A", "the error glyph's circle on Highlight")))

# Cost.
cost_sha = re.search(r"at ([0-9a-f]{7,})", cost_text)
add('<section id="cost"><h2>7 · What a choice costs</h2><p>Timed in a Release build at <code>%s</code>: the middle of 9 '
    "runs, and under it the fastest and the slowest. A press on a choice filters the three tables again and writes the "
    "line. When the tables change, the row asks only which types the drawings leave out "
    "(<code>PileDrawings.LeftOutOf</code>, which the Drawing tab's own drawing uses too); before stage 5's first round "
    "it had every drawing made to learn that. With the Drawing tab open, the row takes the list the tab has built. "
    "The line's mass per pile adds, on a change, the sheet's split of the new schedule (<code>BbsSchedule.Of</code>), "
    "made once for each schedule, and the type's mass (<code>BbsMasses.KgPerPile</code>); a choice's time includes "
    "the type's mass, as the schedule and its split are already made.</p>"
    "<div class=\"wide\"><table><thead><tr><th>Types</th>" % (cost_sha.group(1) if cost_sha else "?"))
add("<th>Piles</th><th>A choice</th><th>A change, Drawing tab shut</th><th>A change, as before round 1</th>"
    "<th>A change, the line's mass</th></tr></thead><tbody>")


def timed(med, lo, hi):
    return "%s<br><small>%s to %s</small>" % (ms(med), ms(lo), ms(hi))


for types, piles, drawn, left, cm, clo, chi, lm, llo, lhi, dm, dlo, dhi, mm, mlo, mhi, kg in cost:
    add("<tr><td>%s</td><td>%s</td><td>%s</td><td>%s</td><td>%s</td><td>%s</td></tr>" % (
        types, "{:,}".format(int(piles)), timed(cm, clo, chi), timed(lm, llo, lhi), timed(dm, dlo, dhi),
        timed(mm, mlo, mhi)))
add("</tbody></table></div>")

# A choice with the line's mass and without it: the same probe, run alternately, so both sides meet the same load.
AB = re.compile(r"^(with|without) (\d) \| types=(\d+) [^:]*: choice median ([\d.]+) ms, .*?"
                r"change, as before \(Draw\) median ([\d.]+) ms", re.M)
ab_text = pathlib.Path(a.cost_ab).read_text(encoding="utf-8")
if not cost_sha or cost_sha.group(1) not in ab_text:
    fail("cost, with and without: the file does not name the cost's commit")
if "Release build, median of 9 runs each" not in ab_text:
    fail("cost, with and without: the file does not say it was a Release build, median of 9 runs each")
ab = {}
for side, run, types, choice_ms, draw_ms in AB.findall(ab_text):
    ab.setdefault((side, int(run)), {})[int(types)] = (choice_ms, draw_ms)
cost_types = sorted(int(c[0]) for c in cost)
if sorted(ab) != [(s, r) for s in ("with", "without") for r in (1, 2, 3)] or any(sorted(v) != cost_types for v in ab.values()):
    fail("cost, with and without: three runs each side, each at the cost's sizes, expected")
add("<p>A run's times vary with this machine's load, which other work shares. So the same probe ran six times more, "
    "alternately with the "
    "line's mass and without it (<code>RebarXContent.cs</code> and <code>RebarXDrawingTab.cs</code> as at "
    "<code>82757ba3</code>, the commit before it), so that both sides met the same load. A choice's middle time in "
    "each run:</p><div class=\"wide\"><table><thead><tr><th>Types</th><th>Without the mass, three runs</th>"
    "<th>With the mass, three runs</th></tr></thead><tbody>")
for n in cost_types:
    add("<tr><td>%d</td>%s</tr>" % (n, "".join(
        "<td>%s</td>" % ", ".join(ms(ab[(side, r)][n][0]) for r in (1, 2, 3)) for side in ("without", "with"))))
add("</tbody></table></div>")


def median(values):
    values = sorted(values)
    return (values[len(values) // 2] + values[(len(values) - 1) // 2]) / 2


# The run that met the most load: its Draw times (the same code on both sides) against the other five runs' middle.
load = {}
for key in ab:
    load[key] = max(float(ab[key][n][1]) / median([float(ab[o][n][1]) for o in ab if o != key]) for n in cost_types)
busiest = max(load, key=load.get)
ORDINAL = {1: "first", 2: "second", 3: "third"}
largest = cost_types[-1]
with_ms = [float(ab[("with", r)][largest][0]) for r in (1, 2, 3)]
without_ms = [float(ab[("without", r)][largest][0]) for r in (1, 2, 3)]
shut = [c for c in cost if int(c[0]) == largest][0][7]
text = ""
if load[busiest] >= 2:
    text += ("The %s run %s the mass met the most load: its Draw times, the same code on both sides, were up to %d times the "
             "other runs'. " % (ORDINAL[busiest[1]], busiest[0], int(load[busiest])))
add("<p>%sAt %d types, a choice takes %s to %s with the mass and %s to %s without it. A choice reads the schedule the "
    "change already built; had it built it again, each choice would add most of the time a change takes with the "
    "Drawing tab shut, %s at %d types.</p>" % (
        text, largest, ms("%.1f" % min(with_ms)), ms("%.1f" % max(with_ms)), ms("%.1f" % min(without_ms)),
        ms("%.1f" % max(without_ms)), ms(shut), largest))
add("<p>These sizes are this study's own; the largest real list is not on record.</p></section>")

add('<section id="not"><h2>8 · What this page does not show</h2><ul>'
    "<li>200 %: the gallery captures at this machine's scale only. The edges are tested at 100 % (section 5).</li>")
add(
    "<li>Office's themes: no record says which the window follows.</li>"
    "<li>Excel itself: the keys ran through the window's key route, pumped as Excel pumps them (section 5), not in Excel.</li>"
    "<li>A real Windows contrast theme: it is simulated (section 6). There a choice shows no change under the pointer; "
    "that waits for the chosen look, since in C Windows draws it.</li>"
    "<li>Screen readers heard: section 5 tests what the row hands Windows; what Narrator says waits for Excel.</li>"
    "<li>Touch: the size is tested (section 5), not tried with a finger.</li>"
    "<li>Right-to-left and Arabic marks: Arabic work in Xadd-in waits until the owner asks for it (#1265 and #1325 are "
    "deferred), so neither is drawn.</li>"
    "<li>Four states drawn by no picture: the screen's scale changed while the window is open; Pile types itself refused "
    "while a cell in it is being edited (Busy), where the pictures show only a missing Pile types and a refused Pile "
    "caps; the chosen type deleted from "
    "Pile types, so the first type is chosen (map row 21); and the keyboard's focus kept on the chosen choice through a "
    "re-read (row 21).</li>"
    "<li>In the dark pictures the page's scrollbar and the «Add zone» buttons stay light. They are not this row's: "
    "#1483.</li></ul></section>")

# The review: round 1's findings, and where this page answers each.
ROUND1 = [
    ("Must fix 1", "Look C was drawn without the window's dark seam.", "The row takes the seam: in a dark pack C's "
     "buttons and the row's scrollbar ask Windows for its dark look. C was captured again, and its reason restated "
     "from the new pixels.", "1, 2, 6"),
    ("Must fix 2", "A's and B's edges fall under 3:1 at 100 %.", "The shapes are drawn with "
     "<code>PixelOffsetMode.Half</code>: each edge is one whole pixel of its colour, tested at 100 %.", "5"),
    ("Must fix 3", "Many types: no picture wraps, and the row's height has no limit.", "At most two lines, then the "
     "choices scroll inside the row with the chosen one in view; forty types drawn at both sizes.", "3"),
    ("Should fix", "The question must say that A and B need the owner's exception.", "Said in the question and in "
     "each option.", "1"),
    ("Should fix", "Classes, part by part.", "Row 10's parts classed.", "4"),
    ("Should fix", "Rows 5, 11 and 18.", "Row 5 re-cited; rows 11 and 18 reclassed G (round 2 found both reclasses "
     "wrong: below).", "4"),
    ("Should fix", "Values the study set itself.", "<code>Inset</code> and <code>LabelGap</code> named as this study's "
     "own.", "4"),
    ("Should fix", "Five statements the pictures contradict.", "Twelve types keep one line; A and B have no space "
     "between choices; one type and Recognize again are drawn in every look; Mint light's C cells are measured; A's "
     "option listed its ring-alone ratios (gone with question 2, in round 3).", "1, 3, 4, 6"),
    ("Should fix", "C's focus cue.", "Measured again after the seam.", "3, 6"),
    ("Should fix", "Screen readers.", "The note is the group's description; a choice says the new line.", "5"),
    ("Should fix", "States to draw, and the keyboard walk.", "A type in error not chosen, hover, pressed, filtered to "
     "nothing, nothing drawn, one type and kept in every look; the keys run as tests.", "3, 5"),
    ("Should fix", "A silent failure when nothing can be drawn.", "Every type is marked «Not drawn», and the log says "
     "why (round 2 found this wrong: below).", "3"),
    ("Should fix", "Cost: the row had every drawing made.", "It asks only the left-out list; a choice timed at 100 "
     "types in a Release build.", "7"),
    ("Should fix", "The words of a left-out reason are an enum's name.", "Filed as #1464, for the Drawing tab and the "
     "row together.", "3"),
    ("Should fix", "Numbers in the line differ from the tables'.", "«Ø1200 mm», «18000 mm».", "4"),
    ("Should fix", "The Drawing tab's own picker.", "Stated, with #1379.", "4"),
    ("Should fix", "Collision with PR #1448.", "Stated: whichever merges second rebases (#1448 has since merged, and "
     "is merged into the branch).", "4"),
    ("Optional", "«cage», the tooltip's place, the error glyph's colour, C's ellipsis, <code>SetNote</code>'s focus, "
     "B's ring pair and the tooltip's.", "Each fixed or stated.", "3, 4, 6"),
    ("Optional", "No change under the pointer in a contrast theme.", "Left for stage 7, after the look is chosen.", "8"),
]
add('<section id="review"><h2>9 · The independent review</h2><p><strong>Round 1</strong> (#1299, the stage 5 comment): '
    "two reviewers, given only the page, its sheet, the design skill and the profile, found 3 must-fix and 14 "
    "should-fix points. Each, and where this page answers it:</p>")
add('<div class="wide"><table><thead><tr><th>Kind</th><th>Finding</th><th>What changed</th><th>Section</th></tr></thead><tbody>')
for kind, finding, change, where in ROUND1:
    add("<tr><td>%s</td><td>%s</td><td>%s</td><td>%s</td></tr>" % (kind, finding, change, where))
add("</tbody></table></div>")
must = sum(1 for k, _, _, _ in ROUND1 if k.startswith("Must"))
should = sum(1 for k, _, _, _ in ROUND1 if k == "Should fix")
if (must, should) != (3, 14):
    fail("round 1: %d must and %d should listed, 3 and 14 found" % (must, should))
ROUND2 = [
    ("Must fix", "A type retyped in another case in Pile types (P2 made p2) made the row throw on Excel's thread at the "
     "next change of the tables.", "The chosen type is kept as the table spells it now; a test retypes it and changes the "
     "tables twice.", "4"),
    ("Should fix", "Rows 11 and 18 are not G.", "Row 11 was made S, as Supabase's <code>focus-inset</code>, with its "
     "band asked as question 2 (round 3 found that wrong: below). Row 18's glyph on a choice is a gap with a source, "
     "Windows Forms' row error glyph.", "1, 3, 4"),
    ("Should fix", "Row 9 gives every look accent under the pointer and pressed; only A fills.", "B's hover cited as "
     "Supabase's tabs, where only the words change; C's are Windows'.", "3, 4"),
    ("Should fix", "Nothing drawn marked every type, said a bare «Not drawn», and named a log line that is never "
     "written.", "No type is marked; the line says the cause once; the page quotes the log line that is written.", "3"),
    ("Should fix", "#1448 and #1475 merged on main since, and #1484 was open, on the same file.", "Main, with all "
     "three, is merged into the branch; the line's «cover» is the Cover column, and Bottom cover is not on it.", "4"),
    ("Should fix", "The tooltip's closing was not stated, and it went after 5 seconds.", "It goes on leaving, a press "
     "or Escape, else after 32767 ms; stated, with the keyboard's way to the same words.", "4"),
    ("Should fix", "A one-letter mark gave a choice under 24 wide (WCAG 2.2 2.5.8).", "Each choice is at least as "
     "wide as it is high; tested in A, B and C.", "4, 5"),
    ("Should fix", "Screen readers were claimed, not tested.", "A test reads the names, roles, states, descriptions "
     "and the announcement; what Narrator says waits for Excel, and the section says so.", "5, 8"),
    ("Optional", "Rows 13, 16 and 17 are classed R but cite code.", "Each row's rule or source named.", "4"),
    ("Optional", "B's citations: the track is <code>:61</code>, not <code>:66</code>; Supabase draws separate cards; "
     "B's raised fill has no class; A's touching choices depart from Supabase's spaced group.", "Corrected in options A "
     "and B and in row 10.", "1, 4"),
    ("Optional", "<code>GlyphGap</code> and <code>LineGap</code> not named as the study's own.", "Named.", "4"),
    ("Optional", "Section 5 said «tested» of screen readers, and the break run was not on record.", "Retitled; the "
     "break run kept, its result stated.", "5"),
    ("Optional", "The line copies the tables' number format; no host sets one of its own yet.", "Left, and recorded "
     "on #1299: when a host sets the tables' format, the line follows it.", "—"),
    ("Optional", "Four states drawn by no picture.", "Named.", "8"),
    ("Optional", "«Marks are Latin» is not true.", "The reason that holds: Arabic work waits for the owner.", "8"),
]
add("<p><strong>Round 2</strong> (#1299, the stage 5 round 2 comment): two reviewers, given only the page, its sheet, "
    "the design skill and the profile, found 1 must-fix, 7 should-fix and 7 optional points. Each, and where this page "
    "answers it:</p>")
add('<div class="wide"><table><thead><tr><th>Kind</th><th>Finding</th><th>What changed</th><th>Section</th></tr></thead><tbody>')
for kind, finding, change, where in ROUND2:
    add("<tr><td>%s</td><td>%s</td><td>%s</td><td>%s</td></tr>" % (kind, finding, change, where))
add("</tbody></table></div>")
counts2 = tuple(sum(1 for k, _, _, _ in ROUND2 if k == kind) for kind in ("Must fix", "Should fix", "Optional"))
if counts2 != (1, 7, 7):
    fail("round 2: %d must, %d should and %d optional listed; 1, 7 and 7 found" % counts2)
ROUND3 = [
    ("Should fix", "Row 11's ring is not Supabase's <code>focus-inset</code>, which is for flush table rows and rounds "
     "every corner; the square corners were this study's own.", "Row 11 cites the toggle's own ring, "
     "<code>focus-ring</code>; its corners are the choice's own, as that ring takes its toggle's.", "3, 4"),
    ("Should fix", "Supabase's toggle already has the band: <code>focus-ring</code> puts the page colour between the "
     "ring and the toggle (<code>ring-offset-2</code>), so «Supabase's ring alone» was not Supabase's toggle.",
     "The band is %s, Supabase's offset and as wide as the canvas's halo (#149), and no longer a departure: question 2 "
     "is gone. Its test came first, and a break run." % dip("(band)"), "1, 3, 4, 5"),
    ("Optional", "Section 5 said each run lost at <code>19274b51</code> showed GDI+'s error; one also lost the wrap test.",
     "Said.", "5"),
    ("Optional", "The record's draft said the key class alone passed 18 runs of 18.", "Corrected on #1299 and #1514: "
     "15 of 15 kept, 3 more not kept.", "—"),
    ("Optional", "The held-key test checks the tests' reset of the key state, not the row.", "Said in its row.", "5"),
    ("Optional", "Question 2 did not say whether the band changes the window's one ring rule.", "The band is as wide "
     "as the canvas's halo. This page then said the window kept one rule for a ring over a fill; round 4 found that "
     "false (below).", "4"),
    ("Optional", "Escape puts the tooltip away only while a choice has the keyboard's focus, and the time-out is not "
     "«stays while the pointer rests».", "Said as it is; the window's hover tooltips filed as #1517.", "4"),
    ("Optional", "The glyph's lock names no bound at its line.", "Named in the code: in Excel every row is made on "
     "Excel's own thread, so the lock never waits there.", "—"),
]
add("<p><strong>Round 3</strong> (#1299 -7958306746): two reviewers, given the page, its sheet, the design skill, the "
    "profile and every measured file, found 0 must-fix, 2 should-fix and 6 optional points. Each, and where this page "
    "answers it:</p>")
add('<div class="wide"><table><thead><tr><th>Kind</th><th>Finding</th><th>What changed</th><th>Section</th></tr></thead><tbody>')
for kind, finding, change, where in ROUND3:
    add("<tr><td>%s</td><td>%s</td><td>%s</td><td>%s</td></tr>" % (kind, finding, change, where))
add("</tbody></table></div>")
counts3 = tuple(sum(1 for k, _, _, _ in ROUND3 if k == kind) for kind in ("Must fix", "Should fix", "Optional"))
if counts3 != (0, 2, 6):
    fail("round 3: %d must, %d should and %d optional listed; 0, 2 and 6 found" % counts3)
ROUND4 = [
    ("Should fix", "The page said the band keeps the window one rule for a ring over a fill. The window's tree, strips "
     "and close button draw a bare ring with no band, the canvas's halo is #149's, and #1515 adds Claude's ring for the "
     "dialog family.", "Sections 3 and 4 say the row takes the canvas's form, not the bare ring, and why: a bare ring "
     "on A's chosen fill is under the threshold in three packs. The window's three forms are filed as #1542.",
     "3, 4, 9"),
    ("Should fix", "Twin values: the row typed its ring and band, and the test typed them too, while the page said "
     "they are the canvas's.", "The tests read the canvas's values first, then the row did; the twin runs show the "
     "row follows the canvas.", "5"),
    ("Optional", "Clay's band cited Supabase only.", "Row 11's note cites Claude's measured ring (#887) for the Clay "
     "packs: the same offset; the width is #149's.", "4"),
    ("Optional", "The sheet's intro said stage 5's two rounds.", "It says four.", "4"),
    ("Optional", "#1515 and #1534 touch this study's other files.", "Named, with #1378's part 2, among the other work "
     "on the same files.", "4"),
    ("Optional", "The canvas rounds a half pixel to even, the row away from zero, so at the scales where the ring lands "
     "on a half pixel the two differ by one.", "The page gives the ring and the band in DIP only; the canvas's "
     "rounding is filed as #1543.", "—"),
]
add("<p><strong>Round 4</strong> (#1299 -7961007533): two reviewers, given the page, its sheet, the design skill, the "
    "profile and every measured file, found 0 must-fix, 2 should-fix and 4 optional points. Each, and where this page "
    "answers it:</p>")
add('<div class="wide"><table><thead><tr><th>Kind</th><th>Finding</th><th>What changed</th><th>Section</th></tr></thead><tbody>')
for kind, finding, change, where in ROUND4:
    add("<tr><td>%s</td><td>%s</td><td>%s</td><td>%s</td></tr>" % (kind, finding, change, where))
add("</tbody></table></div>")
counts4 = tuple(sum(1 for k, _, _, _ in ROUND4 if k == kind) for kind in ("Must fix", "Should fix", "Optional"))
if counts4 != (0, 2, 4):
    fail("round 4: %d must, %d should and %d optional listed; 0, 2 and 4 found" % counts4)
review = pathlib.Path(a.review).read_text(encoding="utf-8").strip() if a.review else None
add("<p><strong>Round 5:</strong></p>%s</section>" % (
    "\n".join("<p>%s</p>" % md(p) for p in review.split("\n\n")) if review else "<p>Pending.</p>"))
add("</main>")

# ---- checks -----------------------------------------------------------------------------------------------------
missing = sorted(set(shots) - used)
if missing:
    fail("pictures not on the page: %s" % ", ".join(missing))
body = "\n".join(P)
# Quotes are checked word for word against the study above, so their numbers are the study's.
visible = re.sub(r"<(code|a|blockquote)\b[^>]*>.*?</\1>", " ", body, flags=re.S)
visible = re.sub(r"<td class=\"q\">.*?</td>", " ", visible, flags=re.S)
visible = html.unescape(re.sub(r"<[^>]+>", " ", visible))
for m in re.finditer(r"\d+(?:\.\d+)?:1\b", visible):
    if m.group(0) not in shown:
        fail("a ratio on the page put from no value: " + m.group(0))
for m in re.finditer(r"\d+(?:\.\d+)? (?:ms|DIP|px|%)", visible):
    if m.group(0) not in shown:
        fail("a size or time on the page put from no value: " + m.group(0))
if errors:
    print("NOT WRITTEN:\n  " + "\n  ".join(errors))
    sys.exit(1)

template = (pathlib.Path(__file__).parent / "page.html").read_text(encoding="utf-8")
page = template.replace("{{BODY}}", body).replace("{{CHECK}}", (pathlib.Path(__file__).parent / "check.js").read_text(encoding="utf-8"))
(out / "index.html").write_text(page, encoding="utf-8")


def plain(text):
    return html.unescape(re.sub(r"<[^>]+>", "", text))


question = [{"question": QUESTION, "header": "Type row",
             "options": [{"label": label + (" (Recommended)" if rec else ""),
                          "description": plain(text + (" Why: " + why if why else "")) + " Page section 1, and every state in section 3."}
                         for label, rec, text, why in OPTIONS]}]
for q in question:
    if len(q["header"]) > 12:
        fail("the question tool takes a header of 12 characters at most: " + q["header"])
(out / "question.json").write_text(json.dumps(question, ensure_ascii=False, indent=1), encoding="utf-8")
print("written: %d pictures, %d numbers checked, %d map rows quoted" % (len(used), len(shown), sum(len(r) for _, _, r in markers)))
