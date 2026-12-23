"""Makes the published form of the page: out/ (build.py's page and its pictures) becomes pub/, one page and one file of
pictures for each theme, so that a publish names seven files and not a hundred and sixty.

  python -I -X utf8 pack.py <out folder> <pub folder>

The page shows its words at once, then loads the packs in ORDER, Clay light first. The layout check runs when they are
all in, not at load. A pack that does not load leaves its pictures named by the check, in the bar at the page's top.
"""
import base64, json, pathlib, re, sys
src, dst = map(pathlib.Path, sys.argv[1:3])
ORDER = ["clay-light", "extra", "clay-dark", "mint-light", "mint-dark", "contrast"]
page = (src / "index.html").read_text(encoding="utf-8")
packs = {k: {} for k in ORDER}
MIME = {".webp": "image/webp", ".png": "image/png"}
def swap(m):
    u = m[1]
    t = re.match(r"shots/(clay-light|clay-dark|mint-light|mint-dark|contrast)-", u)
    p = src / u
    packs[t[1] if t else "extra"][u] = "data:%s;base64,%s" % (MIME[p.suffix], base64.b64encode(p.read_bytes()).decode())
    return ' data-pic="%s"' % u
page = re.sub(r' src="((?:shots|extra)/[^"]+)"', swap, page)
old = '''window.addEventListener("load", () => {
  (document.fonts ? document.fonts.ready : Promise.resolve()).then(checkLayout);
});'''
if page.count(old) != 1 or re.search(r'src="(shots|extra)/', page):
    raise SystemExit("the page is not the one this script knows")
page = page.replace(old, '''// The pictures come in one file a theme (pack.py). The check waits for all of them.
(async () => {
  for (const name of %s) {
    try {
      const pack = await (await fetch(`pics/${name}.json`)).json();
      const pics = [...document.querySelectorAll("img[data-pic]")].filter((i) => pack[i.dataset.pic]);
      for (const i of pics) { i.loading = "eager"; i.src = pack[i.dataset.pic]; }
      await Promise.all(pics.map((i) => i.decode().catch(() => 0)));
    } catch (e) { console.warn(name, e); }
  }
  checkLayout();
})();''' % json.dumps(ORDER))
(dst / "pics").mkdir(parents=True, exist_ok=True)
(dst / "index.html").write_text(page, encoding="utf-8", newline="\n")
for k, v in packs.items():
    (dst / "pics" / (k + ".json")).write_text(json.dumps(v), encoding="utf-8")
    print(k, len(v), (dst / "pics" / (k + ".json")).stat().st_size)
