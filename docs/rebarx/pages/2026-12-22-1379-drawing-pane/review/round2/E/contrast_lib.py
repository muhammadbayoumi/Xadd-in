# WCAG 2.x relative luminance and contrast ratio, for colours read from the captures.
def lum(c):
    def ch(v):
        v = v / 255.0
        return v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4
    r, g, b = c[:3]
    return 0.2126 * ch(r) + 0.7152 * ch(g) + 0.0722 * ch(b)

def ratio(a, b):
    la, lb = lum(a), lum(b)
    hi, lo = max(la, lb), min(la, lb)
    return (hi + 0.05) / (lo + 0.05)

def runs(im, xs, ys):
    """Colour runs along a line: xs and ys are ranges or ints."""
    out = []
    prev = None
    if isinstance(ys, int):
        for x in xs:
            c = im.getpixel((x, ys))
            if c != prev:
                out.append((x, c)); prev = c
    else:
        for y in ys:
            c = im.getpixel((xs, y))
            if c != prev:
                out.append((y, c)); prev = c
    return out
