import pymupdf
K=72/25.4
def slopes(pdf,least=5):
    """sloping leaders of the elevation: straight lines that fall 5 mm or more on paper and are neither level nor plumb"""
    r=[]
    with pymupdf.open(pdf) as d:
        for g in d[0].get_drawings():
            for it in g["items"]:
                if it[0]!="l": continue
                a,b=it[1],it[2]; dx=abs(a.x-b.x)/K; dy=abs(a.y-b.y)/K
                if dy>=least and dx>.3 and min(a.x,b.x)/K<258 and max(a.x,b.x)/K<258 and (g.get("width") or 0)/K<.4: r.append((round(dx,1),round(dy,1)))
    return sorted(set(r),key=lambda v:-v[1])
