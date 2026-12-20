"""The icon options, on a 24-unit grid (Lucide/Tabler style: round caps and joins, no fill).

Each shape is a list of polylines; a polyline is (points, closed).
Drawn by the session from the owner's concept picture (an isometric cube with its x, y and z axes);
nothing traced from the stock picture: every point below is computed from a hexagon.
"""
import math


def hexagon(cx, cy, r):
    # pointy-top hexagon: top, upper-right, lower-right, bottom, lower-left, upper-left
    pts = []
    for k in range(6):
        a = math.radians(-90 + 60 * k)
        pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return pts


def ray(o, p, length):
    dx, dy = p[0] - o[0], p[1] - o[1]
    n = math.hypot(dx, dy)
    return (o[0] + dx / n * length, o[1] + dy / n * length)


def chevron(tip, frm, size=2.1):
    # an open arrowhead at tip, pointing away from frm
    dx, dy = tip[0] - frm[0], tip[1] - frm[1]
    n = math.hypot(dx, dy)
    ux, uy = dx / n, dy / n
    px, py = -uy, ux
    b = (tip[0] - ux * size, tip[1] - uy * size)
    return ([(b[0] + px * size * 0.8, b[1] + py * size * 0.8), tip, (b[0] - px * size * 0.8, b[1] - py * size * 0.8)], False)


def option_a():
    """A: the origin corner. A cube's outline; its three edges from the near corner run on past the cube as z, x, y."""
    o = (12, 13)
    h = hexagon(12, 13, 7.5)
    top, ll, lr = h[0], h[4], h[2]
    return [
        (h, True),
        ([o, ray(o, top, 11)], False),
        ([o, ray(o, ll, 10.4)], False),
        ([o, ray(o, lr, 10.4)], False),
    ]


def option_b():
    """B: the axes first. A smaller cube at the origin, the three axes long, each with an arrowhead."""
    o = (12, 13.5)
    h = hexagon(12, 13.5, 5.5)
    top, ll, lr = h[0], h[4], h[2]
    z, x, y = ray(o, top, 11.5), ray(o, ll, 10.6), ray(o, lr, 10.6)
    return [
        (h, True),
        ([o, z], False), ([o, x], False), ([o, y], False),
        chevron(z, o), chevron(x, o), chevron(y, o),
    ]


def option_c():
    """C: the wireframe, as the concept picture has it. The cube's outline, all six inner edges, and the axes on past it."""
    o = (12, 13)
    h = hexagon(12, 13, 7.5)
    lines = [(h, True)]
    for k in (1, 3, 5):
        lines.append(([o, h[k]], False))
    lines.append(([o, ray(o, h[0], 11)], False))
    lines.append(([o, ray(o, h[4], 10.4)], False))
    lines.append(([o, ray(o, h[2], 10.4)], False))
    return lines


def quad(p0, c, p1, n=12):
    return [((1 - t) ** 2 * p0[0] + 2 * (1 - t) * t * c[0] + t * t * p1[0],
             (1 - t) ** 2 * p0[1] + 2 * (1 - t) * t * c[1] + t * t * p1[1]) for t in (i / n for i in range(1, n + 1))]


def rebarx():
    """RebarX's approved mark, B mesh outline (#1027 -7883642283), the paths of LucideIcons.cs unchanged."""
    mass = [(3, 16)]
    for c, p in [((5.4, 13.8), (7.6, 14.8)), ((9, 12), (11.6, 12.6)), ((12, 9.4), (14.4, 9)),
                 ((14.6, 6), (17.2, 5.8)), ((17, 4), (18, 3))]:
        mass += quad(mass[-1], c, p)
    mass += [(21, 3), (21, 21), (3, 21)]
    return [
        ([(2, 6.5), (16.6, 6.5)], False),
        ([(2, 10.5), (13.6, 10.5)], False),
        ([(6.5, 2), (6.5, 14.4)], False),
        ([(11, 2), (11, 12.6)], False),
        (mass, True),
    ]


def to_svg(shape, size, stroke, colour):
    parts = []
    for pts, closed in shape:
        d = "M" + " L".join(f"{x:.2f} {y:.2f}" for x, y in pts) + (" Z" if closed else "")
        parts.append(f'<path d="{d}"/>')
    return (f'<svg xmlns="http://www.w3.org/2000/svg" width="{size}" height="{size}" viewBox="0 0 24 24" fill="none" '
            f'stroke="{colour}" stroke-width="{stroke}" stroke-linecap="round" stroke-linejoin="round">' + "".join(parts) + "</svg>")


OPTIONS = {"A": option_a, "B": option_b, "C": option_c}
