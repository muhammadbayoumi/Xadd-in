"""Puts the pictures' sections into index.html: python -X utf8 build.py. Edit the words here, and the frame of the page in index.html."""
import pathlib, re
HERE = pathlib.Path(__file__).resolve().parent.parent
SECTIONS = [
    ("cap-types", "1. الـ Cap: الأبعاد", "تكتب أبعاد كل نوع مرة واحدة. عدد الـ caps بيتحسب من جدول <bdi>Pile caps</bdi>، والرسم على الجنب بيبيّن الخوازيق المربوطة."),
    ("cap-bars", "2. الـ Cap: التسليح", "تختار النوع، وتكتب السيخ والتباعد لكل طبقة. أي طبقة تسيبها فاضية ما بتترسمش."),
    ("cap-alone", "3. Cap من غير خوازيق", "مفيش أي خازوق مربوط. بتكتب العدد بإيدك في <bdi>Cap count</bdi>، والرسم بيطلع كامل من غير تحذير."),
    ("piles", "4. الخازوق، والربط اختياري", "الربط هو خانة <bdi>Cap</bdi> في آخر الجدول. أول 8 خوازيق مربوطين، والباقي فاضي من غير تحذير."),
    ("pile-caps", "5. جدول Pile caps", "كل cap ونوعه ودورانه. التخانة بتيجي من النوع."),
    ("cap-starters", "6. أشاير العمود", "صف لكل عمود فوق الـ cap."),
]
body = "\n".join(f'<h2>{title}</h2>\n<p>{words}</p>\n<figure><img class="light" src="sheets/{name}-clay-light.png" alt="{title}"><img class="dark" src="sheets/{name}-clay-dark.png" alt="{title}"></figure>' for name, title, words in SECTIONS)
page = HERE / "index.html"
text = page.read_text(encoding="utf-8")
new = f"<!-- pictures -->\n{body}\n<!-- end -->"
text = text.replace("@@", new) if "@@" in text else re.sub(r"<!-- pictures -->.*?<!-- end -->", lambda _: new, text, flags=re.S)
for name, *_ in SECTIONS:
    for look in ("light", "dark"): assert (HERE / "sheets" / f"{name}-clay-{look}.png").exists(), name
page.write_text(text, encoding="utf-8", newline="\n")
