# Trials behind the web window plan

Small programs that measured what the plan states. Not product code, and never merged.

- `drawing/IPaperPage.cs`, `drawing/SvgPage.cs`: the PDF writer's walk, opened up so that it also writes SVG. The PDFs stayed byte for byte the same. `cmp.py` compares the SVG in Edge with the PDF.
- `drawing/drawing.js`, `compare.py`, `measure.py`, `speed.py`: a sheet drawn as a page, compared with its PDF, and timed in headless Edge while it is drawn, panned and zoomed.
- `scaling/`: a WebView2 inside a "Per Monitor v2" window, in a program with Excel's own scaling manifest. This is the program for the quick look on two monitors.
