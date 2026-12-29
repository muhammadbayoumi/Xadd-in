"""Puts the pictures' sections into index.html: python -X utf8 build.py. Edit the words here, and the frame of the page in index.html."""
import pathlib, re
HERE = pathlib.Path(__file__).resolve().parent.parent
SECTIONS = [
    ("bridge-piles", "1. Pile: الخوازيق", "16 خازوق، كل 4 تحت pile cap. الربط هو خانة <bdi>Pile cap</bdi> في آخر الجدول، وتقدر تسيبها فاضية."),
    ("bridge-pile-caps", "2. Pile cap: الأبعاد", "4 من نوع واحد. الأبعاد مكتوبة مرة واحدة في <bdi>Cap types</bdi>، والرسم بيبيّن الخوازيق والـ pier فوقها."),
    ("bridge-cap-bars", "3. Pile cap: التسليح", "سيخ وتباعد لكل طبقة. الطبقة الفاضية ما بتترسمش."),
    ("bridge-starters", "4. Pile cap: الأشاير جاية من الـ Pier", "العدد والقطر والبروز جايين من نوع الـ pier، فمش هتكتبهم مرتين. السهم الصغير معناه إن القيمة جاية من مكان تاني. لو كتبت رقم مختلف، يترسم زي ما كتبته ومعاه تحذير."),
    ("bridge-piers", "5. Pier: كل محور في صف", "تختار الـ pile cap، فالمنسوب السفلي ييجي منها. وتكتب المنسوب العلوي، فالارتفاع يتحسب."),
    ("bridge-vertical-bars", "6. Pier: الأسياخ الرأسية", "عدد الأسياخ وقطرها، ووصلتها على الأشاير. نفس طول الوصلة هو بروز الأشاير في الـ pile cap."),
    ("bridge-hoops", "7. Pier: الكانات", "التكثيف تحت وفوق بطول ثابت، والجزء اللي في النص بياخد الباقي. كده نوع واحد يكفي ارتفاع 8 متر و9.5 متر."),
    ("pile-cap-alone", "8. Pile cap لوحدها", "نفس المشروع من غير خوازيق ولا pier: القايمة فيها عنصر واحد، والرسم بيطلع كامل من غير تحذير."),
]
def pictures(name, title): return f'<img class="light" src="sheets/{name}-clay-light.png" alt="{title}"><img class="dark" src="sheets/{name}-clay-dark.png" alt="{title}">'
body = "\n".join(f'<h2>{title}</h2>\n<p>{words}</p>\n<figure>{pictures(name, title)}</figure>' for name, title, words in SECTIONS)
page = HERE / "index.html"
text = page.read_text(encoding="utf-8")
text = re.sub(r"<!-- pictures -->.*?<!-- end -->", lambda _: f"<!-- pictures -->\n{body}\n<!-- end -->", text, flags=re.S)
for name, *_ in SECTIONS:
    for look in ("light", "dark"): assert (HERE / "sheets" / f"{name}-clay-{look}.png").exists(), name
page.write_text(text, encoding="utf-8", newline="\n")
