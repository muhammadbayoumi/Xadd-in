"""python -I -X utf8 build.py <folder with SRC_Diesel.tsv, mbiLab_GPP_ENERGY.tsv, mbiLab_SA_Aramco.tsv>"""
import csv, json, sys, pathlib, datetime as dt
src = pathlib.Path(sys.argv[1]); here = pathlib.Path(__file__).resolve().parent
rd = lambda n: list(csv.DictReader(open(src / n, encoding='utf-8'), delimiter='\t', quoting=csv.QUOTE_NONE))
D, G, A = rd('SRC_Diesel.tsv'), rd('mbiLab_GPP_ENERGY.tsv'), rd('mbiLab_SA_Aramco.tsv')
READ_ON = dt.date(2027, 1, 2)
day = lambda s: dt.date.fromisoformat(s).strftime('%d %b %Y')
def row(f, p, c, d, s, s2=None): return dict(f=f, p=p, c=c, d=day(d), s=s, old=s2 and (READ_ON - dt.date.fromisoformat(s2)).days > 120)
def diesel(k): return max((r for r in D if r['CountryKey'] == k and r['IsActive'] == 'TRUE'), key=lambda r: r['effective_date'])
def gpp(a2, p): return next((r for r in G if r['region'] == a2 and r['product_name'] == p), None)
out = []
for k, a2, en, ar in [('SAU', 'SA', 'Saudi Arabia', 'السعودية'), ('EGY', 'EG', 'Egypt', 'مصر'), ('ARE', 'AE', 'United Arab Emirates', 'الإمارات')]:
    rows = []
    if k == 'SAU':
        names = dict(GASOLINE_91='Petrol 91', GASOLINE_95='Petrol 95', GASOLINE_98='Petrol 98', KEROSENE='Kerosene')
        for pid in names:
            r = next(x for x in A if x['product_id'] == pid)
            rows.append(row(names[pid], r['price'], r['currency'], r['price_changed_on'], 'Saudi Aramco', r['last_confirmed_on']))
    else:
        r = gpp(a2, 'GASOLINE'); rows.append(row('Petrol (grade not stated)', r['effective_price'], r['currency'], r['price_changed_on'], 'Global Petrol Prices', r['last_confirmed_on']))
    r = gpp(a2, 'LPG')
    if r: rows.append(row('LPG', r['effective_price'], r['currency'], r['price_changed_on'], 'Global Petrol Prices', r['last_confirmed_on']))
    r = diesel(k); rows.append(row('Diesel', r['current_price'], r['CurrencyCode'], r['effective_date'], r['data_source']))
    rows.sort(key=lambda x: (not x['f'].startswith('Petrol'), x['f'] != 'Diesel', x['f']))
    note = f'{len(rows)} صفوف.' if len(rows) > 2 else 'صفّين بس: القايمة الحالية مش بتقول نوع البنزين، فمحتاجين الأنواع (زي 80 و92 و95) من mbi-lab.' if k == 'EGY' else 'صفّين بس: القايمة الحالية مش بتقول نوع البنزين، فمحتاجين الأنواع من mbi-lab.'
    out.append(dict(k=k, en=en, ar=ar, rows=rows, note=note))
sau = diesel('SAU')['current_price']; old = {gpp('SA', 'DIESEL')['effective_price'], next(x for x in A if x['product_id'] == 'DIESEL')['price']}
assert len(old) == 1 and old != {sau}, (sau, old)
n = len(out[0]['rows']); assert n == 6, n
views = ['Fuel - History', '-', 'Petrol - Latest', 'Petrol - History', '-', 'Diesel - Latest', 'Diesel - History']
k = lambda a, b, c: [['ضغطات لسعر بنزين 95', a], ['ضغطات لسعر الديزل', b], ['زراير في الشريط', c]]
shapes = [
 dict(t='(أ) Fuel جنب Diesel', rec=1, d=1, split=1, m=views, p=f'ضغطة على Fuel تفتح كل المحروقات، {n} صفوف للسعودية، والديزل منهم. وزر Diesel يفضل مكانه لأنه الأكتر استخدامًا.', k=k(1, 1, 2)),
 dict(t='(ب) Fuel لوحده', d=0, split=1, m=views, p=f'نفس زر Fuel، وزر Diesel يتشال. سعر الديزل يبقى صف من {n} في السعودية، أو من جوه القايمة.', k=k(1, 1, 1)),
 dict(t='(ج) Fuel قايمة', d=1, split=0, m=['Fuel - Latest'] + views, p='الضغطة تفتح قايمة بس، وتختار منها الوقود. زر Diesel يفضل مكانه. أبطأ بضغطة، ومختلف عن طريقة Diesel.', k=k(2, 1, 2))]
h = (here / 'template.html').read_text(encoding='utf-8')
for a, b in dict(DATA=json.dumps(out, ensure_ascii=False), SHAPES=json.dumps(shapes, ensure_ascii=False), SAUD=sau, SAUO=old.pop()).items(): h = h.replace(f'%%{a}%%', b)
assert '%%' not in h
(here / 'index.html').write_text(h, encoding='utf-8', newline='\n')
for c in out: print(c['k'], [(r['f'], r['p'], r['d'], r['old']) for r in c['rows']])
