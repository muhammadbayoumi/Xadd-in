import glob
for k in '01':
    n=on=tu=sl=lap=0; ca=set()
    for f in glob.glob(f'log/??.{k}'):
        for l in open(f,encoding='utf-8'):
            p=l.split('|'); n+=1; ring=float(p[3][5:]); turn=float(p[4][5:])
            if p[0] in 'ML' and ring<1: on+=1; ca.add(f[4:6])
            if p[0] in 'ML' and turn<1: tu+=1
            if p[0]=='M' and 'in a lap' in l: lap+=1
            sl+='SLOPES' in l
    print(k,'callouts',n,'on a ring',on,sorted(ca),'main/lap dot under 1 mm of a turn',tu,'main in lap',lap,'slopes',sl)
