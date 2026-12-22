"""#1521's four points, the model: what the harness (harness/Program.cs) wrote from main's own code, read back for the
page, and what its sheets hold, measured from the PDFs main's SheetPdf wrote. Nothing here places a view: every box is
the harness's from main's constants and scenes, and the harness stops when its column differs from main's."""
import json
import pathlib

PT = 72.0 / 25.4          # PDF points in a millimetre


def facts(work) -> dict:
    return json.loads((pathlib.Path(work) / "facts.json").read_text(encoding="utf-8"))


def case(work, cid: str) -> dict:
    return next(c for c in facts(work)["cases"] if c["id"] == cid)


def _spans(pdf) -> tuple[float, list[dict]]:
    """Every text span of a sheet, its box in sheet mm with the origin at the lower left, as the harness's boxes are."""
    import pymupdf
    page = pymupdf.open(str(pdf))[0]
    h = page.rect.height / PT
    found = []
    for block in page.get_text("dict")["blocks"]:
        for line in block.get("lines", []):
            for span in line["spans"]:
                text = span["text"].strip()
                if text:
                    x0, y0, x1, y1 = (v / PT for v in span["bbox"])
                    found.append({"text": text, "box": (x0, h - y1, x1, h - y0)})
    return h, found


def _inside(box, area, slack=0.5) -> bool:
    cx, cy = (box[0] + box[2]) / 2, (box[1] + box[3]) / 2
    return area[0] - slack <= cx <= area[2] + slack and area[1] - slack <= cy <= area[3] + slack


def details_texts(pdf, areas) -> dict:
    """In the details boxes `areas` of a sheet: how many texts, the pairs of texts whose boxes overlap by more than 0.2 mm
    both ways (the A3 page's measure, #1429), the texts that stand past their box, and the titles that print 1:10."""
    _, spans = _spans(pdf)
    mine = [s for s in spans if any(_inside(s["box"], a) for a in areas)]
    pairs = []
    for i, a in enumerate(mine):
        for b in mine[i + 1:]:
            across = min(a["box"][2], b["box"][2]) - max(a["box"][0], b["box"][0])
            down = min(a["box"][3], b["box"][3]) - max(a["box"][1], b["box"][1])
            if across > 0.2 and down > 0.2:
                pairs.append((a["text"], b["text"]))
    past = [s["text"] for s in mine
            if not any(a[0] - 0.01 <= s["box"][0] and s["box"][2] <= a[2] + 0.01 for a in areas)]
    return {"texts": len(mine), "overlaps": len(pairs), "pairs": pairs, "past_box": len(past),
            "scale_1_10": sum("1:10" in s["text"] for s in mine), "scale_1_20": sum("1:20" in s["text"] for s in mine)}


def picture(pdf, png, dpi: int, box=None) -> None:
    """A sheet, or the part of it inside `box` (sheet mm, origin at the lower left), as a PNG of few colours."""
    import pymupdf
    from PIL import Image
    page = pymupdf.open(str(pdf))[0]
    h = page.rect.height / PT
    clip = None if box is None else pymupdf.Rect(box[0] * PT, (h - box[3]) * PT, box[2] * PT, (h - box[1]) * PT)
    pix = page.get_pixmap(dpi=int(dpi), clip=clip, alpha=False)
    Image.frombytes("RGB", (pix.width, pix.height), pix.samples).quantize(colors=32).save(str(png), optimize=True)
