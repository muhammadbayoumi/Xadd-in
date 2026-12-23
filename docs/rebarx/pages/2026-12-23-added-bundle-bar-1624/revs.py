"""Put a page and its older revisions in one folder to publish: index.html is the newest, rev-1.html the oldest,
and every page gets a strip at its top that links them all (the owner, 2026-12-21: «لما تعدل على artifact احتفظ ب
rev القديمة حتى يمكننا الرجوع اليها»).

    python revs.py --out <folder> <newest page> <its note> [<oldest page> <its note> ...]
"""
import argparse
import html
import pathlib
import re

STRIP = ('<nav class="revs" style="max-width:1200px;margin-inline:auto;padding:8px max(4vw,16px) 0;font-size:14px;'
         'color:var(--mute,#56626e)">{links}</nav>')


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--out", type=pathlib.Path, required=True)
    parser.add_argument("newest", type=pathlib.Path)
    parser.add_argument("newest_note")
    parser.add_argument("older", nargs="*", help="older pages and their notes, oldest first")
    args = parser.parse_args()
    if len(args.older) % 2:
        parser.error("each older page needs its note")
    older = [(pathlib.Path(args.older[i]), args.older[i + 1]) for i in range(0, len(args.older), 2)]
    pages = older + [(args.newest, args.newest_note)]
    names = [f"rev-{k + 1}.html" for k in range(len(older))] + ["index.html"]
    args.out.mkdir(parents=True, exist_ok=True)
    for k, (source, _) in enumerate(pages):
        links = []
        for j, (name, (_, note)) in enumerate(zip(names, pages)):
            label = html.escape(f"rev {j + 1}" + (f" · {note}" if note else ""))
            links.append(f"<b>{label}</b>" if j == k else f'<a href="{name}">{label}</a>')
        text = source.read_text(encoding="utf-8")
        text = re.sub(r'<nav class="revs".*?</nav>\n?', "", text, flags=re.S)    # a strip an earlier run put there
        if text.count("<header>") != 1:
            raise SystemExit(f"{source} has no single <header> to put the strip above")
        text = text.replace("<header>", STRIP.format(links=" | ".join(links)) + "\n<header>")
        (args.out / names[k]).write_text(text, encoding="utf-8", newline="\n")
        print(names[k], "from", source)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
