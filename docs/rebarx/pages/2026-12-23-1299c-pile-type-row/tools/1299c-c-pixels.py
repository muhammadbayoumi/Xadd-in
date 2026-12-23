"""Look C (FlatStyle.System): read its colours from the captured pixels and compute the WCAG pairs.

Scans a horizontal line through the choices' middle, prints the colour runs, then takes: the ground, the chosen fill,
the chosen edge, the unchosen face, the unchosen edge, and the words on each (the pixel farthest in contrast from the
face it sits on, so light words on a dark face are found as well as dark words on a light one). Contrast is WCAG 2.2's
relative-luminance ratio.

Round 2 (stage 5's fixes): where the unchosen face is the page's own colour (Mint light), the face is the ground, not
null. The chosen edge is also set against the unchosen edge. The focus cue is read by setting the focused picture
against the unfocused one inside the chosen choice: every pixel that differs, its colour, and the colour it replaced."""
import json
import pathlib
import sys
from collections import Counter

from PIL import Image


def lum(c):
    def ch(v):
        v /= 255
        return v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4
    r, g, b = c
    return 0.2126 * ch(r) + 0.7152 * ch(g) + 0.0722 * ch(b)


def ratio(a, b):
    la, lb = sorted((lum(a), lum(b)), reverse=True)
    return (la + 0.05) / (lb + 0.05)


def hexc(c):
    return "#%02X%02X%02X" % c


def runs(px):
    out = []
    for c in px:
        if out and out[-1][0] == c:
            out[-1][1] += 1
        else:
            out.append([c, 1])
    return out


# The row's choices sit at y 122..160 in the 1100x640 picture (found from the crop); x from the label's end.
X0, X1, Y_MID = 620, 800, 141


def words_on(im, face, x_from, x_to):
    """The pixel inside [x_from, x_to) x [130, 154) farthest in contrast from the face: the words' ink."""
    box = [im.getpixel((x, y)) for x in range(x_from, x_to) for y in range(130, 154)]
    return max(box, key=lambda c: ratio(c, face))


def measure(im):
    line = [im.getpixel((x, Y_MID)) for x in range(X0, X1)]
    ground = im.getpixel((610, Y_MID))
    r = runs(line)
    longs = [(c, n) for c, n in r if n >= 6]
    fills = [c for c, n in longs if c != ground]
    chosen_fill = fills[0]
    # The unchosen face: the first long run after the line has left the ground twice. On Mint light the face is the
    # page's own colour, so the run is the ground itself: then the face is the ground.
    seen_ground = 0
    unchosen_face = None
    for c, n in r:
        if c == ground and n >= 4:
            seen_ground += 1
        elif seen_ground >= 2 and n >= 6:
            unchosen_face = c
            break
    face_is_ground = unchosen_face is None
    if face_is_ground:
        unchosen_face = ground
    starts = [i for i in range(1, len(line)) if line[i - 1] == ground and line[i] != ground]
    chosen_edge = line[starts[0]]
    unchosen_edge = line[starts[1]] if len(starts) > 1 else None
    first = next(i for i in range(len(line)) if line[i] == chosen_fill)
    last = max(i for i in range(len(line)) if line[i] == chosen_fill)
    chosen_words = words_on(im, chosen_fill, X0 + first, X0 + last)
    # The unchosen choice's box: from its left edge to its right edge (the next pixel in the edge's colour). Where the
    # face is the ground, the ground cannot end the box, so the edge does in every theme.
    unchosen_words = None
    if len(starts) > 1:
        u0 = starts[1]
        u1 = next((i for i in range(u0 + 1, len(line)) if line[i] == unchosen_edge), len(line))
        unchosen_words = words_on(im, unchosen_face, X0 + u0 + 2, X0 + u1 - 2)
    colours = {"ground": ground, "chosen fill": chosen_fill, "chosen edge": chosen_edge,
               "chosen words": chosen_words, "unchosen face": unchosen_face, "unchosen edge": unchosen_edge,
               "unchosen words": unchosen_words}
    return colours, face_is_ground, r, (X0 + first, X0 + last)


def focus_cue(focused, unfocused, box):
    """Pixels inside the chosen choice that differ between the focused and the unfocused picture."""
    x0, x1 = box
    changed = Counter()
    for x in range(x0 - 3, x1 + 4):
        for y in range(114, 168):
            a, b = focused.getpixel((x, y)), unfocused.getpixel((x, y))
            if a != b:
                changed[(a, b)] += 1
    return changed


folder = pathlib.Path(sys.argv[1])
results = {}
for theme in ["clay-light", "clay-dark", "mint-light", "mint-dark", "contrast"]:
    path = folder / f"RebarX-{theme}-row-c-three-types-1100x640.png"
    if not path.exists():
        continue
    im = Image.open(path).convert("RGB")
    try:
        c, face_is_ground, r, box = measure(im)
    except (StopIteration, IndexError) as e:
        print(theme, "could not be read:", repr(e))
        print("    runs:", [(hexc(k), n) for k, n in runs([im.getpixel((x, Y_MID)) for x in range(X0, X1)])][:24])
        continue
    pairs = {
        "chosen words on chosen fill": ratio(c["chosen words"], c["chosen fill"]),
        "unchosen words on unchosen face": ratio(c["unchosen words"], c["unchosen face"]) if c["unchosen words"] else None,
        "chosen fill vs ground": ratio(c["chosen fill"], c["ground"]),
        "chosen edge vs ground": ratio(c["chosen edge"], c["ground"]),
        "chosen edge vs chosen fill": ratio(c["chosen edge"], c["chosen fill"]),
        "chosen edge vs unchosen edge": ratio(c["chosen edge"], c["unchosen edge"]) if c["unchosen edge"] else None,
        "chosen fill vs unchosen face": ratio(c["chosen fill"], c["unchosen face"]),
        "unchosen face vs ground": ratio(c["unchosen face"], c["ground"]),
        "unchosen edge vs ground": ratio(c["unchosen edge"], c["ground"]) if c["unchosen edge"] else None,
    }
    entry = {"colours": {k: (hexc(v) if v else None) for k, v in c.items()},
             "unchosen face is the ground": face_is_ground,
             "pairs": {k: (round(v, 2) if v else None) for k, v in pairs.items()}}
    fpath = folder / f"RebarX-{theme}-row-c-focused-1100x640.png"
    if fpath.exists():
        changed = focus_cue(Image.open(fpath).convert("RGB"), im, box)
        cue = []
        for (now, before), n in changed.most_common(6):
            cue.append({"focused": hexc(now), "unfocused": hexc(before), "pixels": n,
                        "focused vs unfocused": round(ratio(now, before), 2),
                        "focused vs chosen fill": round(ratio(now, c["chosen fill"]), 2)})
        entry["focus cue"] = cue
    results[theme] = entry
    print(theme, json.dumps(entry["colours"]), "(face is the ground)" if face_is_ground else "")
    for k, v in pairs.items():
        print(f"    {k:34s} {v:6.2f}" if v else f"    {k:34s} -")
    for f in entry.get("focus cue", []):
        print("    focus:", f)
    print("    runs:", [(hexc(k), n) for k, n in r][:24])
(pathlib.Path(sys.argv[2])).write_text(json.dumps(results, indent=1), encoding="utf-8")
