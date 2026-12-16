def over(u,o):
    a=((o>>24)&255)/255; r=lambda s:(o>>s)&255; ur=lambda s:(u>>s)&255
    return tuple(round(ur(s)+(r(s)-ur(s))*a) for s in (16,8,0))
def rgb(c): return ((c>>16)&255,(c>>8)&255,c&255)
def L(c):
    def f(v):
        v/=255; return v/12.92 if v<=0.04045 else ((v+0.055)/1.055)**2.4
    r,g,b=c; return 0.2126*f(r)+0.7152*f(g)+0.0722*f(b)
def cr(a,b):
    la,lb=sorted([L(a),L(b)],reverse=True); return (la+0.05)/(lb+0.05)
packs={
 'light':dict(bg=0xFFFAF9F5,fg=0xFF141413,muted=0xFF3D3D3A,ter=0xFF73726C,warn=0xFF5A4815,dest=0xFF7F2C28,destfg=0xFFFFFFFF,accent=0x0D1F1E1D,tertiary=0x141F1E1D,border=0x261F1E1D,pop=0xFFFFFFFF),
 'dark':dict(bg=0xFF262624,fg=0xFFFAF9F5,muted=0xFFC2C0B6,ter=0xFF9C9A92,warn=0xFFD1A041,dest=0xFFEE8884,destfg=0xFF141413,accent=0x0FFAF9F5,tertiary=0x1CFAF9F5,border=0x26DEDCD1,pop=0xFF30302E),
}
for n,p in packs.items():
    bg=rgb(p['bg']); hov=over(p['bg'],p['accent']); prs=over(p['bg'],p['tertiary']); pop=rgb(p['pop']); pophov=over(p['pop'],p['accent'])
    rows=[('foreground on background (title, icons, words)',rgb(p['fg']),bg,4.5),
     ('foreground on hover (accent over bg)',rgb(p['fg']),hov,4.5),
     ('foreground on pressed / Activity on (tertiary over bg)',rgb(p['fg']),prs,4.5),
     ('foreground-muted on background (E1, E2 words)',rgb(p['muted']),bg,4.5),
     ('warning on background (3 issues)',rgb(p['warn']),bg,4.5),
     ('tertiary-foreground on background (inactive button, inactive title)',rgb(p['ter']),bg,4.5),
     ('foreground on popover (More menu item)',rgb(p['fg']),pop,4.5),
     ('foreground on popover hover',rgb(p['fg']),pophov,4.5),
     ('destructive-foreground on destructive (Close under the pointer)',rgb(p['destfg']),rgb(p['dest']),3.0),
     ('border over bg vs bg (line under A, over E; edge)',over(p['bg'],p['border']),bg,None),
    ]
    print('##',n, 'bg #%02X%02X%02X'%bg, 'edge #%02X%02X%02X'%over(p['bg'],p['border']))
    for name,a,b,need in rows:
        r=cr(a,b); print(f"| {name} | #{a[0]:02X}{a[1]:02X}{a[2]:02X} on #{b[0]:02X}{b[1]:02X}{b[2]:02X} | {r:.2f}:1 | {'' if need is None else ('pass' if r>=need else 'FAIL')} (needs {need}) |")
