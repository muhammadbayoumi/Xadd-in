"""model.json from the four prints' schedules. usage: python -P measure.py <out folder of the prints>"""
import json,pathlib,sys
sys.path.insert(0,'.')
from rev1652 import marks
O=pathlib.Path(sys.argv[1])
def rows(k):
    b=json.loads((O/f'rev-{k}/facts.json').read_text(encoding='utf-8'))['bbs']; return [dict(zip(b['headers'],r)) for r in b['rows']]
three=[('0',rows('a')),('1',rows('b')),('2',rows('c'))]; revs=marks(three); shift=marks(three+[('3',rows('d'))])[-1]
m={'issues':[{'rev':r,'rows':x,'marks':k} for (r,x),k in zip(three,revs)],'shift':{'rows':rows('d'),'marks':shift}}
n=lambda k,r: sum(1 for x in k.values() if x==r)
r0,r1,r2=(x for _,x in three)
m['counts']={'right':n(revs[2],'2'),                                     # issue 2's changed lines
             'wrong_file':n(marks([('0',r0),('2',r2)])[-1],'2'),          # B, issue 0's workbook chosen in place of issue 1's
             'older_lost':n(revs[2],'1'),                                 # B, lines whose older Rev one workbook cannot give
             'typed':n(shift,'3'),                                        # C, cells typed for the issue that renumbers
             'overwritten':n(marks([('0',r0),('1',r2),('2',r2)])[-1],'2')} # E, a trial export kept over issue 1's rows
print(m['counts'])
json.dump(m,open('model.json','w',encoding='utf-8'),indent=1)
for i in m['issues']: print(i['rev'],i['marks'])
print('shift',shift)
