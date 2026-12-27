import sys,pymupdf
pdf,out,x0,y0,x1,y1,w=sys.argv[1],sys.argv[2],*map(float,sys.argv[3:8])   # fractions of the sheet, width px
d=pymupdf.open(pdf)[0]; R=d.rect; c=pymupdf.Rect(R.width*x0,R.height*y0,R.width*x1,R.height*y1); z=w/c.width
d.get_pixmap(matrix=pymupdf.Matrix(z,z),clip=c).save(out)
