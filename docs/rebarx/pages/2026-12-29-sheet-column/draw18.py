import pymupdf as F, sys
S=sys.argv[1]; o=F.open(); p=o.new_page(width=900,height=1150)
reg='C:/Windows/Fonts/segoeui.ttf'; bold='C:/Windows/Fonts/segoeuib.ttf'
blue=(.05,.35,.75); grey=(.45,.45,.45); ink=(.1,.1,.1); lg=(.75,.75,.75); FR=F.Font(fontfile=reg); FB=F.Font(fontfile=bold)
def t(x,y,s,fs=17,b=0,c=ink,room=None):
    w=(FB if b else FR).text_length(s,fs); assert room is None or w<=room,(s,w,room)
    p.insert_text(F.Point(x,y),s,fontsize=fs,fontname='sb' if b else 'sr',fontfile=bold if b else reg,color=c)
G=[('Parties','Add party','New party','No parties yet.',[('Role','Which party this is. Each has its own block on the sheet.'),('Name',"The party's name, as its block prints it."),('Arabic name','Optional. Printed beside the name.'),('Address','Optional. Printed under the name.')]),
('Revisions','Add revision','New revision','No revisions yet.',[('Rev',"The revision's number or letter."),('Date',"The revision's date, as a date or as text."),('Description','What this revision changed.'),('By','Who drew it.'),('Checked','Who checked it.'),('Approved','Who approved it.')]),
('References','Add reference','New reference','No references yet.',[('Type','What kind of document it is, such as GENERAL ARRANGEMENT.'),('Document no.','Its number, as the sheet prints it.')])]
t(20,42,'Title block',30,1); y=62
for n,a,w,e,cols in G:
    y+=32; t(20,y,n,22,1); fs=16; bw=FR.text_length(a,fs)+28
    p.draw_rect(F.Rect(880-bw,y-23,880,y+8),color=blue,width=1.5); t(880-bw+14,y-2,a,fs,0,blue)
    y+=16; top=y
    for i,(c,h) in enumerate(cols):
        t(34,y+25,c,17,1,ink,150); t(200,y+25,h,17,0,ink,665); y+=37; p.draw_line(F.Point(20,y),F.Point(880,y),color=lg,width=1)
    t(34,y+25,'Empty table',16,0,grey); t(200,y+25,e,17,0,blue); y+=37; p.draw_line(F.Point(20,y),F.Point(880,y),color=lg,width=1)
    t(34,y+25,'New line',16,0,grey); t(200,y+25,w,17,0,blue); y+=37
    p.draw_rect(F.Rect(20,top,880,y),color=lg,width=1.2); y+=18
q=S+'/18-input-page-words.png'; p.get_pixmap(dpi=100,clip=F.Rect(0,0,900,y)).save(q); print(y)
