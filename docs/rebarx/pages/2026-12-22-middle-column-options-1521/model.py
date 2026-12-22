"""#1521's model: what the options harness (harness/Program.cs) wrote from main's own code, read back for the page, and
the sheets it wrote, drawn as pictures. Nothing here computes a layout: every number is main's, or the harness's from
main's constants and scenes, and the harness stops when its column differs from main's."""
import json
import pathlib

PT = 72.0 / 25.4          # PDF points in a millimetre


def facts(work) -> dict:
    return json.loads((pathlib.Path(work) / "facts.json").read_text(encoding="utf-8"))


def case(work, cid: str) -> dict:
    return next(c for c in facts(work)["cases"] if c["id"] == cid)


def picture(pdf, png, dpi: int, box=None) -> None:
    """A sheet, or the part of it inside `box` (sheet mm, origin at the lower left), as a PNG of few colours."""
    import pymupdf
    from PIL import Image
    page = pymupdf.open(str(pdf))[0]
    h = page.rect.height / PT
    clip = None if box is None else pymupdf.Rect(box[0] * PT, (h - box[3]) * PT, box[2] * PT, (h - box[1]) * PT)
    pix = page.get_pixmap(dpi=int(dpi), clip=clip, alpha=False)
    Image.frombytes("RGB", (pix.width, pix.height), pix.samples).quantize(colors=32).save(str(png), optimize=True)
