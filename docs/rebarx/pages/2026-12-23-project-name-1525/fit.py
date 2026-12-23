"""How each option sizes and breaks a project name: the text's width is Segoe UI's own (the sheets' font). Sizes are the em, mm."""
import pymupdf
FONT=pymupdf.Font(fontfile='C:/Windows/Fonts/segoeui.ttf'); ROOM=144.0; FULL=4.2; LEAST=1.8*2048/1434   # 1.8 mm capitals, ISO 3098's smallest
wide=lambda t,s:FONT.text_length(t,s)
def lines(t,s,most):
    """The fewest lines of at most ROOM, broken at spaces, as even as they go; None where `most` do not hold it."""
    words=t.split()
    def greedy(room):
        out=[]
        for w in words:
            if out and wide(out[-1]+' '+w,s)<=room: out[-1]+=' '+w
            else: out.append(w)
        return out if all(wide(x,s)<=room for x in out) else None
    g=greedy(ROOM)
    if g is None or len(g)>most: return None
    lo,hi=0.0,ROOM
    for _ in range(40):
        mid=(lo+hi)/2; h=greedy(mid)
        if h and len(h)<=len(g): hi=mid
        else: lo=mid
    return greedy(hi)
def fit(t,most):
    """(size, lines, fits): today's size first, then smaller by 0.1 mm down to LEAST."""
    s=FULL
    while True:
        r=lines(t,s,most)
        if r: return s,r,True
        if s<=LEAST: return s,[t],False
        s=max(LEAST,round(s-0.1,2))
def form(t,most):
    s,r,ok=fit(t,most); return f'{s:g}|'+'|'.join(r),ok
def chars(t,most,s):
    """How many characters of text like t fit."""
    return int(most*ROOM/(wide(t,s)/len(t)))
