# RebarX sheet 2: text sizes, three options (2026-12-22)

This is the owner's page for #1469: https://claude.ai/artifact/1rmdsdtSFTVyLyzCAnpybr (slug
`06f2f3d5-f2da-4ad3-a825-d045f09e64cd`).

The owner asked: «الان اريد التاكد من هل حجم الخط مناسب للوحة ؟». He then asked for a comparison with ISO or another
reference: «قارنه بمعايير دولية متفق عليها iso او اعطنى refe». He answered the page's question with «نفذ».

**The owner chose option A on 2026-12-22: «A · ISO حسب الدور (موصى به)».** The sizes are recorded on #1469.

- A text's size is its capital height. ISO 3098-0:1997 §5.1 defines it that way, and so did the owner on #1200.
- The sizes are ISO 3098's nominal series (§5.3). Its smallest size is 1.8 mm.

## What is here

- `sheet.pdf` is the model. It is sheet 2 as `RebarXSheet2.Of` composes it and `SheetPdf.Write` writes it, from main
  `6d89f8ea`. The sample pile type is P1: 1200 mm, an 18 m cage, 24 piles.
- `build.py` reads every text, cell, key plan dot and bar mark circle from that PDF. It measures each text with Segoe
  UI's own metrics, at each option's sizes. It then places each text the way the tool does:
  - a label at the top left of its cell;
  - a table cell's text centred in its row;
  - a block's other lines stacked and centred under its label.

  It reports every text that leaves its cell or touches another. It asserts that A and B have none, and that C has
  some.
- `page.html` and `overlap.js` are the mbi-ask skeleton's template and layout check. On the sheet's drawings, the check
  measures each text by its ink band, from the capitals to the descenders. A text that the builder found outside its
  cell (option C) is marked in red and left out of the check.
- `index.html` is the page.

## Rebuild

```
python build.py sheet.pdf index.html
```

It needs PyMuPDF and Windows' `segoeui.ttf`.
