"""Measurement probe for the approval-sheet study (#310 phase 2): writes the owner-arranged RebarX sheets (#660 step 11,
answer Q1 B: three A1 sheets for P1) as a vector PDF and as DXF files, to measure what the product's writers would
produce. It reads the sheets' SVG from step 11's builder; it is a probe, not the product's writer: the product writes
from the scene (mbi.platform.drawing), not from SVG.

    python -I probe.py <repo> <outdir>        (alone: writes the files and prints their sizes)
    import probe; probe.measure(svgs, outdir)  (from build.py: the same, returned as numbers)

PDF: PDF 1.7, one page per sheet at 841 x 594 mm, the standard Helvetica font (not embedded), content streams
Flate-compressed. DXF: R12 ASCII (LINE, POLYLINE, CIRCLE, TEXT), 1 unit = 1 mm of paper, one file per sheet, a
layer per drawing class.
"""
import importlib.util
import math
import os
import re
import sys
import tempfile
import xml.etree.ElementTree as ET
import zlib

COLOUR = False


def load_sheets(repo):
    argv, stdout = sys.argv, sys.stdout
    with tempfile.TemporaryDirectory() as scratch:
        sys.argv = [argv[0], repo, os.path.join(scratch, "s11-probe.html")]
        sys.stdout = open(os.devnull, "w", encoding="utf-8")
        p = os.path.join(repo, "docs/rebarx/pages/2026-12-18-drawing-sheet-arranged/build.py")
        spec = importlib.util.spec_from_file_location("s11probe", p)
        m = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(m)
        sys.stdout.close()
        sys.argv, sys.stdout = argv, stdout
    sheets, _ = m.BUILT[("Q1", "B")]
    return [s.svg(f"sheet {s.no}") for s in sheets]


# ISO 128-20 line group 0.5: thick 0.5, thin 0.25 (mm). Which class is a visible outline is the probe's own reading.
THICK = {"frame", "sblk", "conc", "pile", "cut", "bar", "brk", "tbl", "cellb"}
DASH = {"spb": (3, 2), "dbox": (3, 1.5), "own": (3, 2), "room": (6, 4), "free": (4, 3)}
SKIP = {"paper", "blk", "free", "freet", "room", "over"}          # screen-only aids on the study pages
RGB = {"sp": (0.76, 0.09, 0.36), "spb": (0.76, 0.09, 0.36), "ring": (0.1, 0.4, 0.7), "dim": (0.75, 0.35, 0.0),
       "dimt": (0.75, 0.35, 0.0), "lap": (0.2, 0.5, 0.3)}


def mat_mul(a, b):
    return (a[0] * b[0] + a[2] * b[1], a[1] * b[0] + a[3] * b[1], a[0] * b[2] + a[2] * b[3], a[1] * b[2] + a[3] * b[3],
            a[0] * b[4] + a[2] * b[5] + a[4], a[1] * b[4] + a[3] * b[5] + a[5])


def apply(m, x, y):
    return m[0] * x + m[2] * y + m[4], m[1] * x + m[3] * y + m[5]


def parse_transform(t):
    m = (1, 0, 0, 1, 0, 0)
    for kind, args in re.findall(r"(\w+)\(([^)]*)\)", t or ""):
        a = [float(v) for v in re.split(r"[ ,]+", args.strip())]
        if kind == "translate":
            m = mat_mul(m, (1, 0, 0, 1, a[0], a[1] if len(a) > 1 else 0))
        elif kind == "rotate":
            r = math.radians(a[0])
            c, s = math.cos(r), math.sin(r)
            cx, cy = (a[1], a[2]) if len(a) == 3 else (0, 0)
            m = mat_mul(m, (1, 0, 0, 1, cx, cy))
            m = mat_mul(m, (c, s, -s, c, 0, 0))
            m = mat_mul(m, (1, 0, 0, 1, -cx, -cy))
        elif kind == "scale":
            m = mat_mul(m, (a[0], 0, 0, a[1] if len(a) > 1 else a[0], 0, 0))
    return m


def path_points(d):
    """Polylines from M/L/H/V/Z and their relative forms (the only commands step 11 writes)."""
    out, cur, x, y, sx, sy = [], [], 0.0, 0.0, 0.0, 0.0
    for cmd, args in re.findall(r"([MLHVZmlhvz])([^MLHVZmlhvz]*)", d):
        v = [float(n) for n in re.findall(r"-?[\d.]+(?:e-?\d+)?", args)]
        if cmd in "Mm":
            if len(cur) > 1:
                out.append((cur, False))
            x, y = (v[0], v[1]) if cmd == "M" else (x + v[0], y + v[1])
            sx, sy, cur = x, y, [(x, y)]
            for i in range(2, len(v), 2):
                x, y = (v[i], v[i + 1]) if cmd == "M" else (x + v[i], y + v[i + 1])
                cur.append((x, y))
        elif cmd in "Ll":
            for i in range(0, len(v), 2):
                x, y = (v[i], v[i + 1]) if cmd == "L" else (x + v[i], y + v[i + 1])
                cur.append((x, y))
        elif cmd in "Hh":
            for n in v:
                x = n if cmd == "H" else x + n
                cur.append((x, y))
        elif cmd in "Vv":
            for n in v:
                y = n if cmd == "V" else y + n
                cur.append((x, y))
        else:
            out.append((cur, True))
            cur, x, y = [(sx, sy)], sx, sy
    if len(cur) > 1:
        out.append((cur, False))
    return out


def walk(svg_text):
    """Flattens a sheet into primitives in sheet mm: ('poly', pts, closed, cls, sw), ('circle', c, r, cls, sw),
    ('text', (x, y), size, angle, anchor, text, cls)."""
    root = ET.fromstring(svg_text)
    prims = []

    def rec(el, m, cls_in):
        tag = el.tag.split("}")[-1]
        cls = el.get("class") or cls_in
        if el.get("transform"):
            m = mat_mul(m, parse_transform(el.get("transform")))
        if tag == "svg" and el is not root:
            vb = [float(v) for v in el.get("viewBox").split()]
            w, h = float(el.get("width")), float(el.get("height"))
            sx, sy = w / vb[2], h / vb[3]
            m = mat_mul(m, (sx, 0, 0, sy, float(el.get("x", 0)) - vb[0] * sx, float(el.get("y", 0)) - vb[1] * sy))
        sk = (cls or "").split()
        if any(c in SKIP for c in sk) and tag != "svg" and tag != "g":
            return
        sw = el.get("stroke-width")
        scale = math.hypot(m[0], m[1])
        if tag == "line":
            p = [apply(m, float(el.get(a)), float(el.get(b))) for a, b in (("x1", "y1"), ("x2", "y2"))]
            prims.append(("poly", p, False, cls, sw and float(sw) * scale))
        elif tag == "rect":
            x, y, w, h = (float(el.get(k, 0)) for k in ("x", "y", "width", "height"))
            p = [apply(m, *q) for q in ((x, y), (x + w, y), (x + w, y + h), (x, y + h))]
            prims.append(("poly", p, True, cls, sw and float(sw) * scale))
        elif tag == "circle":
            c = apply(m, float(el.get("cx")), float(el.get("cy")))
            prims.append(("circle", c, float(el.get("r")) * scale, cls, sw and float(sw) * scale))
        elif tag == "path":
            for pts, closed in path_points(el.get("d")):
                prims.append(("poly", [apply(m, *q) for q in pts], closed, cls, sw and float(sw) * scale))
        elif tag == "text":
            txt = "".join(el.itertext()).strip()
            if txt:
                size = float(el.get("font-size", 3.5)) * scale
                ang = math.degrees(math.atan2(m[1], m[0]))
                prims.append(("text", apply(m, float(el.get("x", 0)), float(el.get("y", 0))), size, ang,
                              el.get("text-anchor", "start"), txt, cls))
            return
        for ch in el:
            rec(ch, m, cls if tag in ("g",) else (cls if tag != "svg" else None))

    for ch in root:
        rec(ch, (1, 0, 0, 1, 0, 0), None)
    return prims


# ---------------- PDF ----------------
PT = 72 / 25.4
W_MM, H_MM = 841.0, 594.0


def pdf_str(s):
    s = s.encode("cp1252", "replace").decode("latin-1")
    return "(" + s.replace("\\", "\\\\").replace("(", "\\(").replace(")", "\\)") + ")"


def weight(cls, sw):
    c = (cls or "").split()
    return 0.5 if any(k in THICK for k in c) else 0.25


def colour_of(cls):
    if not COLOUR:
        return (0, 0, 0)
    for k in (cls or "").split():
        if k in RGB:
            return RGB[k]
    return (0, 0, 0)


def page_stream(prims):
    o = [f"{PT:.6f} 0 0 {-PT:.6f} 0 {H_MM * PT:.4f} cm", "1 J 1 j"]
    for p in prims:
        if p[0] in ("poly", "circle"):
            cls = p[3]
            r, g, b = colour_of(cls)
            dash = next((DASH[k] for k in (cls or "").split() if k in DASH), None)
            o.append(f"{r:g} {g:g} {b:g} RG {weight(cls, p[4]):g} w " + (f"[{dash[0]:g} {dash[1]:g}] 0 d" if dash else "[] 0 d"))
            if p[0] == "poly":
                pts = p[1]
                o.append(f"{pts[0][0]:.2f} {pts[0][1]:.2f} m " + " ".join(f"{x:.2f} {y:.2f} l" for x, y in pts[1:])
                         + (" h S" if p[2] else " S"))
            else:
                (cx, cy), rr = p[1], p[2]
                k = 0.5523 * rr
                o.append(f"{cx + rr:.2f} {cy:.2f} m {cx + rr:.2f} {cy + k:.2f} {cx + k:.2f} {cy + rr:.2f} {cx:.2f} {cy + rr:.2f} c "
                         f"{cx - k:.2f} {cy + rr:.2f} {cx - rr:.2f} {cy + k:.2f} {cx - rr:.2f} {cy:.2f} c "
                         f"{cx - rr:.2f} {cy - k:.2f} {cx - k:.2f} {cy - rr:.2f} {cx:.2f} {cy - rr:.2f} c "
                         f"{cx + k:.2f} {cy - rr:.2f} {cx + rr:.2f} {cy - k:.2f} {cx + rr:.2f} {cy:.2f} c S")
        else:
            _, (x, y), size, ang, anchor, txt, cls = p
            wdt = len(txt) * 0.55 * size                       # Helvetica's mean advance, the probe's own estimate
            dx = {"start": 0, "middle": -wdt / 2, "end": -wdt}.get(anchor, 0)
            r = math.radians(ang)
            c, s = math.cos(r), math.sin(r)
            r_, g_, b_ = colour_of(cls)
            # the page is y-down; text is drawn y-up, so flip y in the text matrix
            o.append(f"BT {r_:g} {g_:g} {b_:g} rg /F1 {size:.2f} Tf {c:.4f} {s:.4f} {s:.4f} {-c:.4f} "
                     f"{x + dx * c:.2f} {y + dx * s:.2f} Tm {pdf_str(txt)} Tj ET")
    return "\n".join(o).encode("latin-1")


def write_pdf(sheets_prims, path):
    objs = []

    def add(b):
        objs.append(b)
        return len(objs)

    font = add(b"<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>")
    pages_id = len(objs) + 1 + 2 * len(sheets_prims)
    kids = []
    for prims in sheets_prims:
        raw = page_stream(prims)
        z = zlib.compress(raw, 9)
        cs = add(b"<< /Length %d /Filter /FlateDecode >>\nstream\n" % len(z) + z + b"\nendstream")
        kids.append(add(("<< /Type /Page /Parent %d 0 R /MediaBox [0 0 %.2f %.2f] /Resources << /Font << /F1 %d 0 R >> >> "
                         "/Contents %d 0 R >>" % (pages_id, W_MM * PT, H_MM * PT, font, cs)).encode()))
    assert add(("<< /Type /Pages /Kids [%s] /Count %d >>" % (" ".join(f"{k} 0 R" for k in kids), len(kids))).encode()) == pages_id
    cat = add(b"<< /Type /Catalog /Pages %d 0 R >>" % pages_id)
    out, offs = bytearray(b"%PDF-1.7\n%\xe2\xe3\xcf\xd3\n"), []
    for i, b in enumerate(objs, 1):
        offs.append(len(out))
        out += b"%d 0 obj\n" % i + b + b"\nendobj\n"
    x = len(out)
    out += b"xref\n0 %d\n0000000000 65535 f \n" % (len(objs) + 1) + b"".join(b"%010d 00000 n \n" % o for o in offs)
    out += b"trailer\n<< /Size %d /Root %d 0 R >>\nstartxref\n%d\n%%%%EOF\n" % (len(objs) + 1, cat, x)
    open(path, "wb").write(out)
    return len(out)


# ---------------- DXF R12 ----------------
def layer_of(cls):
    c = (cls or "x").split()[0]
    return "RX-" + re.sub(r"[^A-Z0-9]", "", c.upper())[:20]


def write_dxf(prims, path):
    L = []

    def g(code, v):
        L.append(f"{code}\n{v}")
    layers = sorted({layer_of(p[3] if p[0] != "text" else p[6]) for p in prims})
    g(0, "SECTION"); g(2, "HEADER"); g(9, "$ACADVER"); g(1, "AC1009"); g(9, "$INSUNITS"); g(70, 4)
    g(9, "$EXTMIN"); g(10, 0); g(20, 0); g(9, "$EXTMAX"); g(10, W_MM); g(20, H_MM); g(0, "ENDSEC")
    g(0, "SECTION"); g(2, "TABLES"); g(0, "TABLE"); g(2, "LAYER"); g(70, len(layers))
    for n in layers:
        g(0, "LAYER"); g(2, n); g(70, 0); g(62, 7); g(6, "CONTINUOUS")
    g(0, "ENDTAB"); g(0, "ENDSEC"); g(0, "SECTION"); g(2, "ENTITIES")
    for p in prims:
        if p[0] == "poly":
            pts, closed, ly = p[1], p[2], layer_of(p[3])
            if len(pts) == 2 and not closed:
                (x1, y1), (x2, y2) = pts
                g(0, "LINE"); g(8, ly); g(10, f"{x1:.3f}"); g(20, f"{H_MM - y1:.3f}"); g(11, f"{x2:.3f}"); g(21, f"{H_MM - y2:.3f}")
            else:
                g(0, "POLYLINE"); g(8, ly); g(66, 1); g(70, 1 if closed else 0)
                for x, y in pts:
                    g(0, "VERTEX"); g(8, ly); g(10, f"{x:.3f}"); g(20, f"{H_MM - y:.3f}")
                g(0, "SEQEND"); g(8, ly)
        elif p[0] == "circle":
            (cx, cy), r, ly = p[1], p[2], layer_of(p[3])
            g(0, "CIRCLE"); g(8, ly); g(10, f"{cx:.3f}"); g(20, f"{H_MM - cy:.3f}"); g(40, f"{r:.3f}")
        else:
            _, (x, y), size, ang, anchor, txt, cls = p
            ha = {"start": 0, "middle": 1, "end": 2}.get(anchor, 0)
            g(0, "TEXT"); g(8, layer_of(cls)); g(10, f"{x:.3f}"); g(20, f"{H_MM - y:.3f}"); g(40, f"{size * 0.7:.3f}")
            g(1, txt.encode("ascii", "replace").decode()); g(50, f"{-ang:.3f}"); g(72, ha)
            if ha:
                g(11, f"{x:.3f}"); g(21, f"{H_MM - y:.3f}")
    g(0, "ENDSEC"); g(0, "EOF")
    data = ("\n".join(L) + "\n").encode("ascii")
    open(path, "wb").write(data)
    return len(data), len(layers)


# ---------------- the font: what embedding Segoe UI costs ----------------
import struct


def _tables(d):
    n = struct.unpack(">H", d[4:6])[0]
    return {d[12 + 16 * i:16 + 16 * i].decode("latin-1"): struct.unpack(">II", d[20 + 16 * i:28 + 16 * i]) for i in range(n)}


def _cmap4(d, t):
    off, _ = t["cmap"]
    n = struct.unpack(">H", d[off + 2:off + 4])[0]
    for i in range(n):
        pid, eid, so = struct.unpack(">HHI", d[off + 4 + 8 * i:off + 12 + 8 * i])
        sub = off + so
        if pid == 3 and eid == 1 and struct.unpack(">H", d[sub:sub + 2])[0] == 4:
            segx2 = struct.unpack(">H", d[sub + 6:sub + 8])[0]
            ends = struct.unpack(f">{segx2 // 2}H", d[sub + 14:sub + 14 + segx2])
            starts = struct.unpack(f">{segx2 // 2}H", d[sub + 16 + segx2:sub + 16 + 2 * segx2])
            deltas = struct.unpack(f">{segx2 // 2}h", d[sub + 16 + 2 * segx2:sub + 16 + 3 * segx2])
            ro_at = sub + 16 + 3 * segx2
            ros = struct.unpack(f">{segx2 // 2}H", d[ro_at:ro_at + segx2])

            def glyph(c):
                for k, end in enumerate(ends):
                    if c <= end:
                        if c < starts[k]:
                            return 0
                        if ros[k] == 0:
                            return (c + deltas[k]) & 0xFFFF
                        a = ro_at + 2 * k + ros[k] + 2 * (c - starts[k])
                        g = struct.unpack(">H", d[a:a + 2])[0]
                        return (g + deltas[k]) & 0xFFFF if g else 0
                return 0
            return glyph
    raise ValueError("no Windows Unicode BMP cmap")


def font_cost(path, chars):
    """Embedding a TrueType font in a PDF: the whole file, Flate-compressed, against a subset of the glyphs `chars`
    needs (composite glyphs' parts included). The subset's tables other than glyf/loca/hmtx/cmap are counted whole;
    a real subsetter writes them smaller, so the subset figure is an upper bound."""
    d = open(path, "rb").read()
    t = _tables(d)
    head = t["head"][0]
    long_loca = struct.unpack(">h", d[head + 50:head + 52])[0] == 1
    lo, _ = t["loca"]
    gl, _ = t["glyf"]

    def span(g):
        if long_loca:
            a, b = struct.unpack(">II", d[lo + 4 * g:lo + 4 * g + 8])
        else:
            a, b = (2 * x for x in struct.unpack(">HH", d[lo + 2 * g:lo + 2 * g + 4]))
        return a, b
    glyph = _cmap4(d, t)
    todo, seen = {0} | {glyph(ord(c)) for c in chars}, set()
    missing = sorted(c for c in chars if glyph(ord(c)) == 0)
    while todo:
        g = todo.pop()
        if g in seen:
            continue
        seen.add(g)
        a, b = span(g)
        if b > a and struct.unpack(">h", d[gl + a:gl + a + 2])[0] < 0:      # composite: walk its components
            p = gl + a + 10
            while True:
                flags, comp = struct.unpack(">HH", d[p:p + 4])
                todo.add(comp)
                p += 4 + (4 if flags & 1 else 2)
                p += 8 if flags & 0x80 else 4 if flags & 0x40 else 2 if flags & 8 else 0
                if not flags & 0x20:
                    break
    glyf = b"".join(d[gl + span(g)[0]:gl + span(g)[1]] for g in sorted(seen))
    keep = [k for k in ("head", "hhea", "maxp", "OS/2", "post", "cvt ", "fpgm", "prep", "name") if k in t]
    rest = b"".join(d[t[k][0]:t[k][0] + t[k][1]] for k in keep)
    small = glyf + rest + bytes(4 * len(seen) + 4 * len(seen) + 16 * len(seen))   # loca, hmtx, cmap: 4 + 4 + 16 per glyph
    return dict(whole=len(d), whole_z=len(zlib.compress(d, 9)), glyphs=len(seen), subset_z=len(zlib.compress(small, 9)),
                missing=missing)


def measure(svgs, outdir):
    """Writes the sheets as one PDF (black, and in colour) and one DXF per sheet; returns what was measured."""
    global COLOUR
    os.makedirs(outdir, exist_ok=True)
    prims = [walk(s) for s in svgs]
    out = dict(sheets=len(prims))
    for colour in (False, True):
        COLOUR = colour
        out["pdf_colour" if colour else "pdf"] = write_pdf(prims, os.path.join(outdir, f"approval-{'colour' if colour else 'black'}.pdf"))
    COLOUR = False
    out["dxf"], out["dxf_z"], out["layers"] = [], [], []
    for i, ps in enumerate(prims, 1):
        p = os.path.join(outdir, f"sheet{i}.dxf")
        n, nl = write_dxf(ps, p)
        out["dxf"].append(n)
        out["dxf_z"].append(len(zlib.compress(open(p, "rb").read(), 9)))
        out["layers"].append(nl)
    out["texts"] = sum(1 for ps in prims for p in ps if p[0] == "text")
    out["lines"] = sum(1 for ps in prims for p in ps if p[0] != "text")
    chars = sorted({c for ps in prims for p in ps if p[0] == "text" for c in p[5]})
    out["chars"] = "".join(chars)
    out["not_winansi"] = [c for c in chars if c.encode("cp1252", "replace") == b"?" and c != "?"]
    out["font"] = font_cost(os.path.join(os.environ.get("WINDIR", "C:/Windows"), "Fonts", "segoeui.ttf"), chars)
    return out


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
    print(measure(load_sheets(sys.argv[1]), sys.argv[2]))
