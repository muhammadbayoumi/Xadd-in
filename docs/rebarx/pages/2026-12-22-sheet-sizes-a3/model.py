"""#1429's model side, in Python: what the C# harness wrote (facts.json, and the PDFs that main's own code wrote), and
what PyMuPDF reads back from those PDFs. Nothing here places or sizes a drawing: sheet 2 is main's, the trial sheets
are placed by the harness (harness/Program.cs), and this file only reads them, plus the reduced copy, which is the A1
PDF itself put on an A3 page at one half, the way a print at 50 % makes one.

    facts(work)                            the harness's facts.json, as a dict
    reduced_copy(a1, out, factor, w, h)    the A1 PDF on a w x h mm page, scaled by factor, its centre on the page's
    copy_point(x, y, factor, a1, w, h)     where an A1 point (mm from the top left) lands on that copy
    measured(pdf, margin)                  texts, sizes, line widths, overlaps, texts across the frame line, in mm
    cap_ratio(ttf)                         a font's capital height over its em (OS/2 sCapHeight / head unitsPerEm)
    picture(pdf, out, dpi, clip)           a PNG of the page or of a part of it (clip in mm from the top left)
"""
from __future__ import annotations

import collections
import json
import pathlib
import struct

import pymupdf

MM = 72 / 25.4          # PDF points in a millimetre


def facts(work) -> dict:
    return json.loads((pathlib.Path(work) / "facts.json").read_text(encoding="utf-8"))


def reduced_copy(a1, out, factor: float, w_mm: float, h_mm: float) -> None:
    """The A1 sheet, as SheetPdf wrote it, drawn on a w x h mm page at `factor`, its centre on the page's centre.
    Nothing in it is laid out again."""
    src = pymupdf.open(str(a1))
    sw, sh = src[0].rect.width, src[0].rect.height
    doc = pymupdf.open()
    page = doc.new_page(width=w_mm * MM, height=h_mm * MM)
    cw, ch = sw * factor, sh * factor
    x0, y0 = (page.rect.width - cw) / 2, (page.rect.height - ch) / 2
    page.show_pdf_page(pymupdf.Rect(x0, y0, x0 + cw, y0 + ch), src, 0, keep_proportion=True)
    doc.save(str(out), garbage=3, deflate=True)


def copy_point(x: float, y: float, factor: float, a1_w: float, a1_h: float, w: float, h: float) -> tuple[float, float]:
    return (x * factor + (w - a1_w * factor) / 2, y * factor + (h - a1_h * factor) / 2)


def _spans(page) -> list[dict]:
    found = []
    for block in page.get_text("dict")["blocks"]:
        for line in block.get("lines", []):
            for span in line["spans"]:
                text = span["text"].strip()
                if not text:
                    continue
                x0, y0, x1, y1 = span["bbox"]
                found.append({"text": text, "size": span["size"] / MM,
                              "box": (x0 / MM, y0 / MM, x1 / MM, y1 / MM)})
    return found


def measured(pdf, margin: float) -> dict:
    """What the PDF holds, in mm: its page; each text's em (PyMuPDF's span size) and box; each stroke's width; the
    pairs of texts whose boxes overlap by more than 0.2 mm both ways; and the texts whose box crosses the frame's
    inside line, `margin` mm in from the page's edge (the grid's references stand wholly outside it, by design)."""
    page = pymupdf.open(str(pdf))[0]
    w, h = page.rect.width / MM, page.rect.height / MM
    spans = _spans(page)
    sizes = collections.Counter(round(s["size"], 2) for s in spans)
    strokes = collections.Counter()
    for d in page.get_drawings():
        if d.get("width") is not None and d.get("type") in ("s", "fs"):
            strokes[round(d["width"] / MM, 3)] += 1
    overlaps = []
    for i, a in enumerate(spans):
        for b in spans[i + 1:]:
            across = min(a["box"][2], b["box"][2]) - max(a["box"][0], b["box"][0])
            down = min(a["box"][3], b["box"][3]) - max(a["box"][1], b["box"][1])
            if across > 0.2 and down > 0.2:
                overlaps.append({"a": a["text"], "b": b["text"], "box": (
                    max(a["box"][0], b["box"][0]), max(a["box"][1], b["box"][1]),
                    min(a["box"][2], b["box"][2]), min(a["box"][3], b["box"][3]))})
    eps = 0.01

    def crosses(x0, y0, x1, y1):
        return any(lo + eps < line < hi - eps for lo, hi, line in (
            (x0, x1, margin), (x0, x1, w - margin), (y0, y1, margin), (y0, y1, h - margin)))
    crossing = [s["text"] for s in spans if crosses(*s["box"])]
    return {"w": w, "h": h, "pages": page.parent.page_count, "spans": spans, "sizes": dict(sorted(sizes.items())),
            "strokes": dict(sorted(strokes.items())), "overlaps": overlaps, "crossing": crossing}


def cap_ratio(ttf) -> float:
    """sCapHeight over unitsPerEm, read from the font file's own OS/2 and head tables."""
    data = pathlib.Path(ttf).read_bytes()
    tables = {}
    for i in range(struct.unpack(">H", data[4:6])[0]):
        tag, _, offset, _ = struct.unpack(">4sIII", data[12 + 16 * i: 28 + 16 * i])
        tables[tag.decode("latin-1")] = offset
    units = struct.unpack(">H", data[tables["head"] + 18: tables["head"] + 20])[0]
    os2 = tables["OS/2"]
    if struct.unpack(">H", data[os2: os2 + 2])[0] < 2:
        raise ValueError("the font's OS/2 table has no sCapHeight")
    return struct.unpack(">h", data[os2 + 88: os2 + 90])[0] / units


def picture(pdf, out, dpi: int, clip=None) -> tuple[int, int]:
    page = pymupdf.open(str(pdf))[0]
    rect = None if clip is None else pymupdf.Rect(*(c * MM for c in clip))
    pix = page.get_pixmap(dpi=dpi, clip=rect)
    pix.save(str(out))
    return pix.width, pix.height
