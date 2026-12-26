import subprocess,sys,os,pymupdf,base64
from PIL import Image,ImageChops
W,H=2523,1782   # 841x594 at 3 px/mm
for name,d in (("a","out/01-simple-pile/P1 - Sheet 2"),("b","out/21-pairs-change-size/TP1 - Sheet 2")):
    svg=open(d+".exact.svg",encoding="utf-8").read()
    open(name+".html","w",encoding="utf-8").write('<!doctype html><meta charset=utf-8><style>body{margin:0;background:#fff}svg{display:block;width:%dpx;height:%dpx}</style>%s'%(W,H,svg))
    subprocess.run([sys.argv[1],"--headless=new","--disable-gpu","--hide-scrollbars","--user-data-dir="+os.path.abspath("edgeprof"),"--force-device-scale-factor=1","--window-size=%d,%d"%(W,H),"--screenshot="+os.path.abspath(name+"-svg.png"),"file:///"+os.path.abspath(name+".html").replace("\\","/")],check=True,capture_output=True)
    p=pymupdf.open(d+".pdf")[0].get_pixmap(matrix=pymupdf.Matrix(3*25.4/72,3*25.4/72)); p.save(name+"-pdf.png")
    a=Image.open(name+"-svg.png").convert("L");b=Image.open(name+"-pdf.png").convert("L");print(a.size,b.size)
    b=b.crop((0,0)+a.size);df=ImageChops.difference(a,b);h=df.histogram();n=a.size[0]*a.size[1]
    print(name,"pixels differing >64: %.3f%%, >128: %.3f%%"%(100*sum(h[65:])/n,100*sum(h[129:])/n)); 
    bb=df.point(lambda v:255 if v>128 else 0).getbbox();print(bb)
    if name=="a": 
        x=(700,1000,1700,1440); i=Image.new("L",(1000,890),0); i.paste(a.crop(x),(0,0)); i.paste(b.crop(x),(0,450)); i.save("pair.png")
