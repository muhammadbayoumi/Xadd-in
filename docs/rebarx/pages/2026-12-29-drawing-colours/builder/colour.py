"""The colour arithmetic of the study: WCAG 2.2 contrast, CIEDE2000, and simulated colour blindness.

Contrast: WCAG 2.2, "relative luminance" and "contrast ratio" (https://www.w3.org/TR/WCAG22/#dfn-contrast-ratio).
Difference: CIEDE2000, by Sharma, Wu and Dalal, "The CIEDE2000 Color-Difference Formula", Color Research and Application 30(1),
2005; D65, 2 degree observer. Three of their published test pairs are asserted below.
Colour blindness: Machado, Oliveira and Fernandes, "A Physiologically-based Model for Simulation of Color Vision Deficiency",
IEEE TVCG 15(6), 2009, their matrices at severity 1.0, applied to linear RGB.
"""
import math

BLIND = {
    "protanopia": ((0.152286, 1.052583, -0.204868), (0.114503, 0.786281, 0.099216), (-0.003882, -0.048116, 1.051998)),
    "deuteranopia": ((0.367322, 0.860646, -0.227968), (0.280085, 0.672501, 0.047413), (-0.011820, 0.042940, 0.968881)),
    "tritanopia": ((1.255528, -0.076749, -0.178779), (-0.078411, 0.930809, 0.147602), (0.004733, 0.691367, 0.303900)),
}


def rgb(text):
    text = text.lstrip("#")
    return tuple(int(text[i:i + 2], 16) for i in (0, 2, 4)), (int(text[6:8], 16) / 255 if len(text) == 8 else 1.0)


def hexed(c):
    return "#%02x%02x%02x" % tuple(int(math.floor(v + .5)) for v in c)


def over(top, under, alpha=1.0):
    """top laid over the opaque under, its own alpha times alpha."""
    c, a = rgb(top)
    a *= alpha
    return hexed([t * a + u * (1 - a) for t, u in zip(c, rgb(under)[0])])


def linear(c):
    return [v / 255 / 12.92 if v / 255 <= .04045 else ((v / 255 + .055) / 1.055) ** 2.4 for v in c]


def contrast(a, b):
    la, lb = (sum(w * v for w, v in zip((.2126, .7152, .0722), linear(rgb(x)[0]))) + .05 for x in (a, b))
    return max(la, lb) / min(la, lb)


def blind(text, kind):
    lin = linear(rgb(text)[0])
    out = [min(1, max(0, sum(m * v for m, v in zip(row, lin)))) for row in BLIND[kind]]
    return hexed([255 * (12.92 * v if v <= .0031308 else 1.055 * v ** (1 / 2.4) - .055) for v in out])


def lab(text):
    r, g, b = linear(rgb(text)[0])
    xyz = (.4124564 * r + .3575761 * g + .1804375 * b, .2126729 * r + .7151522 * g + .0721750 * b, .0193339 * r + .1191920 * g + .9503041 * b)
    f = [t ** (1 / 3) if t > (6 / 29) ** 3 else t / (3 * (6 / 29) ** 2) + 4 / 29 for t in (v / n for v, n in zip(xyz, (.95047, 1, 1.08883)))]
    return 116 * f[1] - 16, 500 * (f[0] - f[1]), 200 * (f[1] - f[2])


def ciede(one, two):
    (l1, a1, b1), (l2, a2, b2) = one, two
    cm = (math.hypot(a1, b1) + math.hypot(a2, b2)) / 2
    g = .5 * (1 - math.sqrt(cm ** 7 / (cm ** 7 + 25 ** 7)))
    a1, a2 = a1 * (1 + g), a2 * (1 + g)
    c1, c2 = math.hypot(a1, b1), math.hypot(a2, b2)
    h1, h2 = (math.degrees(math.atan2(b, a)) % 360 if a or b else 0 for a, b in ((a1, b1), (a2, b2)))
    dh = 0 if c1 * c2 == 0 else (h2 - h1 + 180) % 360 - 180
    dl, dc, dhh = l2 - l1, c2 - c1, 2 * math.sqrt(c1 * c2) * math.sin(math.radians(dh / 2))
    lm, cm = (l1 + l2) / 2, (c1 + c2) / 2
    hm = h1 + h2 if c1 * c2 == 0 else (h1 + h2) / 2 if abs(h1 - h2) <= 180 else (h1 + h2 + (360 if h1 + h2 < 360 else -360)) / 2
    t = (1 - .17 * math.cos(math.radians(hm - 30)) + .24 * math.cos(math.radians(2 * hm))
         + .32 * math.cos(math.radians(3 * hm + 6)) - .20 * math.cos(math.radians(4 * hm - 63)))
    sl, sc, sh = 1 + .015 * (lm - 50) ** 2 / math.sqrt(20 + (lm - 50) ** 2), 1 + .045 * cm, 1 + .015 * cm * t
    rt = -2 * math.sqrt(cm ** 7 / (cm ** 7 + 25 ** 7)) * math.sin(math.radians(60 * math.exp(-((hm - 275) / 25) ** 2)))
    return math.sqrt((dl / sl) ** 2 + (dc / sc) ** 2 + (dhh / sh) ** 2 + rt * dc / sc * dhh / sh)


def difference(a, b, kind=None):
    if kind:
        a, b = blind(a, kind), blind(b, kind)
    return ciede(lab(a), lab(b))


for _one, _two, _want in (((50, 2.6772, -79.7751), (50, 0, -82.7485), 2.0425), ((50, 2.5, 0), (73, 25, -18), 27.1492),
                          ((2.0776, .0795, -1.1350), (.9033, -.0636, -.5514), .9082)):
    assert abs(ciede(_one, _two) - _want) < 1e-4
assert abs(contrast("#ffffff", "#000000") - 21) < 1e-9
