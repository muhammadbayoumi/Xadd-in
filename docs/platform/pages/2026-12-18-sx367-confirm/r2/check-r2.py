"""SX-367 round 2 (#778): checks the captured pictures by script, so no claim on the sheet rests on an eye.

For every ModernDialog confirm picture: the action's fill is the colour its state draws; the action sits at the end of
the row inside the dialog (the start in right to left), with its label clear of both edges; Cancel is beside it at the
family's spacing; the focus is where the state puts it. Then the contrast of every pair the pictures show.
Run with the capture folder (the gallery's --capture output) as the argument:

    python -I check-r2.py <capture folder>
"""
import json
import sys
from pathlib import Path

from PIL import Image

SCALE = 1.5                     # 144 DPI, the only scale the machine gives (capture.json "systemDpi")
MARGIN = 40                     # CaptureRun.Margin
PAD = round(24 * SCALE)         # ModernDialog.ContentPad
SPACING = round(8 * SCALE)      # DialogTheme.ButtonSpacing
LABEL_PAD = round(10 * SCALE)   # Supabase tiny px-2.5 (constants.ts@86c813ec:54)

BLUE = (0, 120, 212)            # DialogTheme.AccentQuestion
BLUE_HOVER = (25, 133, 216)     # DialogTheme.Lighten(BLUE, 0.1), integer truncation
DANGER = (255, 240, 238)        # destructive-300
DANGER_HOVER = (253, 216, 211)  # destructive-400
GREY_BORDER = (204, 204, 204)   # DialogTheme.ButtonSecondaryBorder
WHITE, BLACK = (255, 255, 255), (0, 0, 0)

CASES = {
    "A1 no icon": (BLUE, "ltr", "cancel"),
    "A2 family icon": (BLUE, "ltr", "cancel"),
    "A1 32-character label": (BLUE, "ltr", "cancel"),
    "bound, 32 widest glyphs": (BLUE, "ltr", "cancel"),
    "A1 hover on action": (BLUE_HOVER, "ltr", "cancel"),
    "A1 focus on action": (BLUE, "ltr", "action"),
    "A1 Arabic message, today's mirror": (BLUE, "rtl", "cancel"),
    "A1 Arabic message, proposed": (BLUE, "ltr", "cancel"),
    "C1 destructive primary": (BLUE, "ltr", "cancel"),
    "C2 destructive danger": (DANGER, "ltr", "cancel"),
    "C2 danger hover": (DANGER_HOVER, "ltr", "cancel"),
}


def lum(c):
    f = [v / 255 for v in c]
    f = [v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4 for v in f]
    return 0.2126 * f[0] + 0.7152 * f[1] + 0.0722 * f[2]


def contrast(a, b):
    hi, lo = sorted((lum(a), lum(b)), reverse=True)
    return (hi + 0.05) / (lo + 0.05)


def check(folder):
    data = json.loads((folder / "capture.json").read_text(encoding="utf-8"))
    rows = {s["state"].replace("Confirm r2, ", ""): s for s in data["scenarios"] if s["state"].startswith("Confirm r2")}
    failures = []

    def expect(ok, what):
        print(("ok    " if ok else "FAIL  ") + what)
        if not ok:
            failures.append(what)

    for name, (fill, direction, focus) in CASES.items():
        s = rows[name]
        expect(s["result"] == "captured" and s["settled"], f"{name}: captured and settled")
        img = Image.open(folder / s["file"]).convert("RGB")
        px = img.load()
        w, h = s["bounds"]["width"], s["bounds"]["height"]
        left, right, bottom = MARGIN, MARGIN + w, MARGIN + h

        # The action is the longest run of its fill on a row near the bottom of the button, below the label and above the
        # focus ring. (The pictures carry the gallery's magenta marker outlines and numbered discs, which sit on each
        # control's top-left corner, and Cancel's focus border is the same blue as the primary's fill, so the button is
        # read from a row, not from a colour's bounding box.)
        def runs(y):
            out, start = [], None
            for x in range(left + 4, right - 4):
                if px[x, y] == fill and start is None:
                    start = x
                elif px[x, y] != fill and start is not None:
                    out.append((start, x)); start = None
            return out

        filled = [y for y in range(bottom - round(70 * SCALE), bottom) if any(e - b0 > 60 for b0, e in runs(y))]
        expect(bool(filled), f"{name}: the action's fill is {fill}")
        if not filled:
            continue
        # The widest row (the lowest of equals) lies below the label and above the focus ring's bottom edge.
        widest = lambda yy: max(e - b0 for b0, e in runs(yy))
        y = max(filled, key=lambda yy: (widest(yy), yy))
        top = y - round(28 * SCALE) + 8
        ax0, ax1 = max(runs(y), key=lambda r: r[1] - r[0])
        ax0, ax1 = ax0 - 1, ax1 + 1        # the anti-aliased edge of the rounded rectangle
        if direction == "ltr":
            expect(abs(right - PAD - ax1) <= 2, f"{name}: the action ends the row, {PAD} px from the right edge ({right - ax1})")
        else:
            expect(abs(ax0 - (left + PAD)) <= 2, f"{name}: the action starts the row, {PAD} px from the left edge ({ax0 - left})")
        expect(left + PAD - 2 <= ax0 and ax1 <= right - PAD + 2, f"{name}: the action is inside the dialog's padding")

        # Cancel: its border is the first blue or grey pixel across the gap (magenta marker dashes are skipped).
        step = -1 if direction == "ltr" else 1
        x = ax0 - 1 if direction == "ltr" else ax1
        found = None
        for _ in range(SPACING + 5):
            c = px[x, y]
            if (c[2] - c[0] > 60 and min(c) < 200) or (max(c) - min(c) < 12 and min(c) < 235):
                found = c
                break
            x += step
        gap = abs(x - (ax0 - 1 if direction == "ltr" else ax1))
        expect(found is not None and SPACING - 4 <= gap <= SPACING + 1,
               f"{name}: Cancel's border sits {SPACING} px beside the action (found {found} at {gap} px)")
        cancel_focused = found is not None and found[2] - found[0] > 60
        expect(cancel_focused == (focus == "cancel"),
               f"{name}: Cancel {'holds' if focus == 'cancel' else 'gave up'} the focus ({found})")

        label = WHITE if fill in (BLUE, BLUE_HOVER) else BLACK
        mid = top + round(28 * SCALE) // 2
        ink = [x for x in range(ax0 + 6, ax1 - 6) for yy in range(mid - 5, mid + 6)
               if sum(abs(px[x, yy][i] - label[i]) for i in range(3)) < 60]
        # Two-sided: the measure has no GDI padding (NoPadding), so the ink sits LABEL_PAD from the edges on average, give
        # or take the glyphs' side bearings (3 px), and is centred (the anti-aliased edge and the bearings skew it by up to
        # 6 px). Round 2's measure with GDI's padding (22.5 px on average here) and round 1's 16 px a side both fail this.
        wide = ax1 - ax0 > round(84 * SCALE) + 2      # a button at its 84 px floor centres a short label instead
        clear = (min(ink) - ax0, ax1 - max(ink)) if ink else None
        expect(bool(ink) and (not wide or abs(sum(clear) / 2 - LABEL_PAD) <= 3) and abs(clear[0] - clear[1]) <= 6,
               f"{name}: the label is {LABEL_PAD} px (+/-3) from the edges on average, centred "
               f"({clear}{'' if wide else ', at the 84 px floor'})")
        if name.startswith("A1 Arabic message"):
            # The title is the accent blue; the message is dark text. Both sit at the content padding, give or take GDI's
            # own text margin and the glyphs' bearings (12 px at 150 %).
            title = [x for yy in range(MARGIN + 30, MARGIN + 70) for x in range(left + 6, right - 6)
                     if px[x, yy][2] > 150 and px[x, yy][0] < 120]
            body = [x for yy in range(MARGIN + 90, MARGIN + 125) for x in range(left + 6, right - 6) if max(px[x, yy]) < 120]
            proposed = name.endswith("proposed")
            at_left = bool(title) and abs(min(title) - (left + PAD)) <= 12
            at_right = bool(title) and abs(right - PAD - max(title)) <= 12
            expect(at_left == proposed and at_right != proposed,
                   f"{name}: the English title is set {'left' if proposed else 'right'} "
                   f"({(min(title) - left, right - max(title)) if title else None} px from the left, right)")
            expect(bool(body) and abs(right - PAD - max(body)) <= 12,
                   f"{name}: the Arabic message is set right ({right - max(body) if body else None} px from the right)")

        if fill in (BLUE, BLUE_HOVER):
            # The primary's focus ring is a white dotted line 3 px inside its bottom edge: a row below `y` where the fill
            # is broken by dots (some fill, not most); rows past the button's edge have none. It must be there when the
            # action holds the focus, and absent when Cancel does.
            span = range(ax0 + 20, ax1 - 20)
            share = lambda d: sum(1 for x in span if px[x, y + d] == fill) / len(span)
            ring = any(0.1 < share(d) < 0.6 for d in range(1, 9))
            expect(ring == (focus == "action"), f"{name}: the action {'draws' if focus == 'action' else 'draws no'} focus ring")

    for name in ("B level 2, TaskDialog", "B level 3, MessageBox", "today Yes-No"):
        s = rows[name]
        expect(s["result"] == "captured" and s["settled"], f"{name}: captured and settled")

    # The native levels: Windows marks the default button with its accent border. Cancel must hold it, and the action's
    # label must be to its left (Windows' own order, action then Cancel).
    for name in ("B level 2, TaskDialog", "B level 3, MessageBox"):
        s = rows[name]
        img = Image.open(folder / s["file"]).convert("RGB")
        px = img.load()
        w, h = s["bounds"]["width"], s["bounds"]["height"]
        band = range(MARGIN + h - round(45 * SCALE), MARGIN + h - 4)
        accent = [x for y in band for x in range(MARGIN + 4, MARGIN + w - 4)
                  if px[x, y][2] > 180 and px[x, y][0] < 60]       # Windows' accent blue; the marker magenta has red
        dark = [x for y in band for x in range(MARGIN + 4, MARGIN + w - 4) if max(px[x, y]) < 90]
        if not accent:
            expect(False, f"{name}: a default button is marked")
            continue
        default_left, default_right = min(accent), max(accent)
        inside = [x for x in dark if default_left < x < default_right]
        before = [x for x in dark if x < default_left - 10]
        expect(bool(inside), f"{name}: the default button holds a label (Cancel)")
        expect(bool(before) and default_right > max(before), f"{name}: the other button's label is left of the default")

    print()
    print("Contrast (WCAG 2.2: text 4.5:1, a control's boundary 3:1)")
    for what, a, b, need in [
        ("white label on the action at rest #0078D4", WHITE, BLUE, 4.5),
        ("white label on the action, hover #1985D8 (#786)", WHITE, BLUE_HOVER, 4.5),
        ("black label on Cancel", BLACK, WHITE, 4.5),
        ("Cancel's border at rest #CCCCCC on white (#786)", GREY_BORDER, WHITE, 3.0),
        ("Cancel's focus border #0078D4 on white", BLUE, WHITE, 3.0),
        ("C2: black label on destructive-300", BLACK, DANGER, 4.5),
        ("C2: black label on destructive-400 (hover)", BLACK, DANGER_HOVER, 4.5),
        ("C2: border-destructive at rest #F7BFB4 on white", (247, 191, 180), WHITE, 3.0),
        ("C2: destructive border on hover/focus #E54D2E on white", (229, 77, 46), WHITE, 3.0),
    ]:
        r = contrast(a, b)
        print(f"{'pass' if r >= need else 'FAIL'}  {r:5.2f}:1  {what}")
    print()
    print("Contrast pairs are reported from the tokens, not pass/fail of the pictures (#786 holds the failures).")
    print("Not checked here: the native title text, the refusals (empty, null, over 32 characters): the build's tests.")
    print("picture checks failed: " + str(len(failures)) if failures else "every picture check passed")
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(check(Path(sys.argv[1])))
