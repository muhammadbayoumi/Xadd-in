"""Builds RebarX's progress page from its state.

    python -I build.py state.json index.html

The page reads only state.json, which is edited by hand after each step of RebarX (plan #310), until RebarX is
complete. template.html beside this file holds the page's look; this file fills it. Every text from the state is
escaped, and every link must point at the repository's GitHub pages.
"""
import html
import json
import os
import sys

STATE, OUT = sys.argv[1], sys.argv[2]
HERE = os.path.dirname(os.path.abspath(__file__))
LABEL = {"done": "تم", "doing": "قيد العمل", "waiting": "ينتظر", "todo": "لم يبدأ"}
SHARE = {"done": 1.0, "doing": 0.5, "waiting": 0.0, "todo": 0.0}
GITHUB = "https://github.com/muhammadbayoumi/"


def e(text):
    return html.escape(str(text), quote=True)


def link(item):
    if not item.get("url"):
        return ""
    if not item["url"].startswith(GITHUB):
        raise SystemExit("a link outside the repository's GitHub pages: " + item["url"])
    return '<a dir="ltr" href="%s">%s</a>' % (e(item["url"]), e(item["ref"]))


def chip(state):
    if state not in LABEL:
        raise SystemExit("an unknown state: " + state)
    return '<span class="chip %s">%s</span>' % (state, LABEL[state])


def step(item):
    share = item.get("share", SHARE[item["state"]])
    return ('<li class="step %s"><span class="id">%s</span><span class="nm">%s</span>%s'
            '<span class="bar" aria-hidden="true"><i style="width:%d%%"></i></span>'
            '<span class="small">%s %s</span></li>') % (
        item["state"], e(item["id"]), e(item["name"]), chip(item["state"]), round(share * 100),
        e(item.get("note", "")), link(item))


def line(item):
    state = item.get("state")
    return '<li>%s<span class="t">%s</span>%s</li>' % (chip(state) if state else "", e(item["text"]), link(item))


def main():
    with open(STATE, encoding="utf-8") as f:
        state = json.load(f)
    with open(os.path.join(HERE, "template.html"), encoding="utf-8") as f:
        page = f.read()

    parts = state["parts"]
    done = sum(1 for p in parts if p["state"] == "done")
    r2_done = sum(1 for t in state["r2"] if t["state"] == "done")
    summary = "اكتمل %d من %d أجزاء، وفي R2 اكتملت %d من %d مهام." % (done, len(parts), r2_done, len(state["r2"]))
    waits = "".join(
        '<div><h3>%s: %s</h3><ul class="dep">%s</ul></div>' % (
            e(w["part"]), e(w["title"]), "".join(line(i) for i in w["items"]))
        for w in state["waits"])

    for key, value in (
            ("{{UPDATED}}", e(state["updated"])),
            ("{{SUMMARY}}", e(summary)),
            ("{{FINISH}}", e(state["finish"])),
            ("{{ORDER}}", e(state["order"])),
            ("{{TRACK}}", "".join(step(p) for p in parts)),
            ("{{YOU}}", e(state["you"])),
            ("{{NOW}}", "".join(line(n) for n in state["now"])),
            ("{{R2}}", "".join(step(t) for t in state["r2"])),
            ("{{WAITS}}", waits)):
        if key not in page:
            raise SystemExit("the template lost " + key)
        page = page.replace(key, value)

    with open(OUT, "w", encoding="utf-8", newline="\n") as f:
        f.write(page)


main()
