"""Puts the gallery's four captures of the open list on one sheet: python compose.py <capture folder>."""
import sys
from pathlib import Path

from PIL import Image

folder = Path(sys.argv[1])


def shot(theme, size):
    return Image.open(folder / f"RebarX-clay-{theme}-mock1721-open-{size}.png").convert("RGB")


wide = [shot(t, "1100x640") for t in ("light", "dark")]
small = [shot(t, "600x400") for t in ("light", "dark")]
w, h = wide[0].size
sheet = Image.new("RGB", (2 * w + 10, h + 10 + small[0].size[1]), "white")
for i in (0, 1):
    sheet.paste(wide[i], (i * (w + 10), 0))
    sheet.paste(small[i], (i * (w + 10), h + 10))
sheet.save(Path(__file__).parent / "list-open.png")
