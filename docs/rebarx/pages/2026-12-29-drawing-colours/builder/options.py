"""The options' values. A string is an Oxygen token of the look's pack; a colour is a gap, a value Oxygen has no role for."""
import colorsys

from colour import BLIND, contrast, difference, hexed, over, rgb

LOOKS = ("clay.light", "clay.dark", "supabase.light", "supabase.dark")
NAMES = {"clay.light": "Clay light", "clay.dark": "Clay dark", "supabase.light": "Mint light", "supabase.dark": "Mint dark"}
WASH = .35      # Polygon.FillOpacity; build.py asserts it.
MARGIN = 3.10   # The owner's least ratio, #623 Q2.
BAND = ("brand-default", .18)      # The zone's band of #2898, still being built: this study's stand-in.
V26_LINE = .9   # v26's spiral, CSS px (v26.html: stroke="var(--accent)" stroke-width=".9"); build.py asserts it.


def shade(colour, good, darker):
    """The colour with its hue and saturation kept, moved to the first lightness, in steps of 1/255, that is good."""
    h, l, s = colorsys.rgb_to_hls(*(v / 255 for v in rgb(colour)[0]))
    for step in range(256):
        c = hexed([255 * v for v in colorsys.hls_to_rgb(h, l + (-step if darker else step) / 255, s)])
        if good(c):
            return c
    raise ValueError(colour)


def clear(a, b, least=10):
    """Whether two colours stay apart in normal sight and in each kind of colour blindness; build.py's NEAR is the same limit."""
    return all(difference(a, b, k) >= least for k in (None, *BLIND))


def roles(look, pack):
    """Each option's drawing roles for a look: {option: {role: (value, where it is from)}}. today is what the pack gives."""
    dark = look.endswith("dark")
    v = {k[len("--drawing-"):]: c for k, c in pack.items() if k.startswith("--drawing-")}
    paper = v["paper"]
    token = lambda name: (pack["--color-" + name], "Oxygen `" + name + "`")
    today = {k: (c, "today") for k, c in v.items()}
    # The web window fills the concrete with drawing.concrete, not with drawing.concrete.area (#1273): today's picture is that.
    today["concrete-area"] = (v["concrete"], "today: the outline's colour (#1273)")

    recessed = (v["concrete-area"], "the owner's, #149 stage 6")
    ground = over(recessed[0], paper, WASH)
    lapped = over(v["lap"], ground, WASH)
    if dark:
        # Quiet enough for the ink to stand 3.8 times over it, as in light: tertiary-foreground is 2.7.
        spiral = (shade(pack["--color-tertiary-foreground"], lambda c: contrast(pack["--color-foreground"], c) >= 3.8, True),
                  "gap: `tertiary-foreground` darkened until the bars are 3.8:1 on it")
        size = lambda n: (shade(v["bar-%d" % n], lambda c: contrast(c, spiral[0]) >= 2 and clear(c, v["selection"]), False),
                          "gap: today's hue, lightened to 2:1 on the spiral, and clear of what is picked")
    else:
        spiral = token("tertiary-foreground")
        size = lambda n: (shade(v["bar-%d" % n], lambda c: contrast(c, lapped) >= MARGIN and clear(c, v["selection"]), True),
                          "gap: today's hue, darkened to 3.10:1 on a lap, and clear of what is picked")
    ink = token("foreground")
    bars = {"bar": ink, "bar-1": ink, "bar-2": size(2), "bar-3": size(3), "bar-4": size(4)}

    ring = (shade(v["ring"], lambda c: contrast(c, lapped) >= MARGIN and clear(c, spiral[0]), not dark),
            "gap: today's teal, %s to 3.10:1 on a lap" % ("lightened" if dark else "darkened"))
    a = dict(today, **bars, spiral=spiral, ring=ring)
    a["concrete-area"] = recessed
    c = dict(today, spiral=spiral)
    c["concrete-area"] = recessed
    orange = "#d97757"      # v26's --accent in Clay, Oxygen's brand-default there.
    b = dict(today, **bars)
    b["spiral"] = (orange if contrast(orange, paper) >= MARGIN else shade(orange, lambda x: contrast(x, paper) >= MARGIN, True),
                   "gap: v26's orange (Clay's `brand-default`)" + ("" if contrast(orange, paper) >= MARGIN else ", darkened to 3.10:1"))
    b["ring"] = token("info")
    b["lap"] = (v["ring"], "today's ring colour, since the rings are blue")
    b["concrete-area"] = ("transparent", "v26 fills no concrete")
    b["concrete"] = token("tertiary-foreground")
    return {"today": today, "A": a, "B": b, "C": c}
