import sys
A=sys.argv[1]
for f in ("c01","c9A","c9B","c9C"):
  for e in ("dwg","dxf"):
    n=f+"_"+e
    s=f'''(setq fh (open "{A}/acad/{n}.txt" "w"))
(defun wr (x) (write-line (vl-prin1-to-string x) fh))
(foreach v '("ACADVER" "INSUNITS" "MEASUREMENT" "EXTMIN" "EXTMAX" "LTSCALE" "DIMSCALE" "DIMLFAC" "LWDISPLAY" "CTAB") (wr (list "VAR" v (getvar v))))
(foreach tb '("LAYER" "STYLE" "LTYPE" "DIMSTYLE") (setq r (tblnext tb T)) (while r (wr (list "TBL" tb (entget (tblobjname tb (cdr (assoc 2 r)))))) (setq r (tblnext tb))))
(setq en (entnext)) (while en (wr (list "ENT" (entget en))) (setq en (entnext en)))
(setq r (tblnext "BLOCK" T)) (while r (setq en (cdr (assoc -2 r))) (while en (wr (list "BLK" (cdr (assoc 2 r)) (entget en))) (setq en (entnext en))) (setq r (tblnext "BLOCK")))
(close fh)
_.AUDIT
_N
'''
    def plot(o): return f'''_.-PLOT
_Y
Model
DWG To PDF.pc3
ISO_full_bleed_A1_(841.00_x_594.00_MM)
_M
_L
_N
_W
0,0
841,594
1:1
0,0
_Y
monochrome.ctb
_Y
_A
{A}/acad/{o}.pdf
_N
_Y
'''
    s+=plot(n+"_asopened")+'''_.DIMREGEN
(progn (setq ss (ssget "_X" '((0 . "*DIMENSION")))) (if ss (command "_.-DIMSTYLE" "_Restore" "Standard")) (princ))
(progn (setq ss (ssget "_X" '((0 . "*DIMENSION"))) i 0) (if ss (repeat (sslength ss) (setq el (entget (ssname ss i)) i (1+ i)) (entmod el) (entupd (cdr (assoc -1 el))))) (princ "MODDED") (princ))
'''+plot(n+"_regen")+f'''(progn (setq fh (open "{A}/acad/{n}_after.txt" "w")) (setq ss (ssget "_X" '((0 . "*DIMENSION"))) i 0) (if ss (repeat (sslength ss) (wr (list "ENT" (entget (ssname ss i)))) (setq i (1+ i)))) (close fh) (princ))
_.QUIT
_Y
'''
    open(n+".scr","w").write(s)
