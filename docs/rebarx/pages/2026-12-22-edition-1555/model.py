"""#1555's edition question, the model: what #1513's case harness wrote from main's own C# code, twice.

out-y2005 is main (36195a5f) as it is. out-y2020 is the same tree exported, with patch2020.py's three edits made on the
copy only: shape 75 gains BS 8666:2020 Table 5's + 25 mm, the reference's name reads BS 8666:2020, and the H note
follows 2020's Table 1. Nothing here computes a length or a weight: every one is the harness's, read back."""
import json
import pathlib

PT = 72.0 / 25.4          # PDF points in a millimetre
EDITIONS = ("y2005", "y2020")


def facts(work, edition: str) -> dict:
    return json.loads((pathlib.Path(work) / f"out-{edition}" / "facts.json").read_text(encoding="utf-8"))


def bars(work, edition: str) -> dict:
    """Every bar of every case, by (case, type, mark): its shape, size, length, count and weight."""
    found = {}
    for c in facts(work, edition)["cases"]:
        for t in c["types"]:
            for b in t.get("bars") or []:
                found[(c["id"], t["mark"], b["mark"])] = b
    return found


def totals(work, edition: str) -> dict:
    """Each case's whole weight, kg, as the harness gave it."""
    return {c["id"]: c["kg_total"] for c in facts(work, edition)["cases"]}


def notes(work, edition: str, cid: str, mark: str) -> list:
    """The notes a type's sheet prints, as SheetNotes.Lines gave them to the harness."""
    c = next(c for c in facts(work, edition)["cases"] if c["id"] == cid)
    t = next(t for t in c["types"] if t["mark"] == mark)
    return (t.get("export") or {}).get("notes") or []


def spans(pdf) -> list:
    """Every text span of a sheet's first page, its box in sheet mm with the origin at the lower left."""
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
    return found


def picture(pdf, png, dpi: int, box=None) -> None:
    """A sheet, or the part of it inside `box` (sheet mm, origin at the lower left), as a PNG of few colours."""
    import pymupdf
    from PIL import Image
    page = pymupdf.open(str(pdf))[0]
    h = page.rect.height / PT
    clip = None if box is None else pymupdf.Rect(box[0] * PT, (h - box[3]) * PT, box[2] * PT, (h - box[1]) * PT)
    pix = page.get_pixmap(dpi=int(dpi), clip=clip, alpha=False)
    Image.frombytes("RGB", (pix.width, pix.height), pix.samples).quantize(colors=32).save(str(png), optimize=True)
