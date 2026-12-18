# How RateX's tables build a rate analysis (2026-12-18)

Put to the owner on Xadd-in #679 after «اريد ARTIFACT يوضح كل جدول هيككون دوره اى فى تحليل السعر وايضا لو طلب المستخدم تحليل سعر لخرسانة او تحليل سعر لبند طرق».

- Live page: https://claude.ai/artifact/EKZAQRyeot37EYjJa8V6FE
- `build.py` holds the example rows and computes every figure with asserts; `template.html` is the page; `index.html` is the built page.
- Rebuild: `python -I -X utf8 build.py`.
- The prices and productivities are examples to show the computation, not market prices.
