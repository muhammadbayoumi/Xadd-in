"""Before and after close-ups of sheet 2's main bars, 200 dpi: python closeups.py <folder of before/ and after/ prints> <out folder>.

Each of before/ and after/ holds a folder per case (docs/rebarx/cases) with its printed PDFs."""
import glob, os, sys
import pymupdf

K, DPI = 72 / 25.4, 200
CROPS = {"03": (10, 40, 100, 330), "04": (10, 40, 100, 594 - 14), "11": (10, 40, 100, 330), "16": (10, 330, 100, 594 - 14)}   # mm from the sheet's top left


def main(root, out):
    for case, box in CROPS.items():
        clip = pymupdf.Rect(*[v * K for v in box])
        doc = pymupdf.open()
        page = doc.new_page(width=2 * clip.width + 20, height=clip.height + 24)
        for i, side in enumerate(("before", "after")):
            pdf = glob.glob(os.path.join(root, side, case + "*", "*Sheet 2.pdf"))[0]
            x = i * (clip.width + 20)
            page.insert_text((x + 4, 16), "case %s, %s" % (case, side), fontsize=12, color=(.8, 0, 0))
            page.show_pdf_page(pymupdf.Rect(x, 24, x + clip.width, 24 + clip.height), pymupdf.open(pdf), 0, clip=clip)
        page.get_pixmap(dpi=DPI).save(os.path.join(out, "main-bars-%s.png" % case))


main(*sys.argv[1:])
