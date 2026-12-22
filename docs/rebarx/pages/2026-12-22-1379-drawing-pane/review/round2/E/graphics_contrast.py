# Contrast of the elevation's graphics against what they are drawn on, per pack, from colours read by scan_packs.py
# (types-p1 at 1100x640: y=340 across the cage, x=1435 down it).
from contrast_lib import ratio
packs = {
    'clay-light': dict(bg=(250,249,245), outline=(147,142,129), concrete=(214,212,204), band=(194,24,91), bar=(180,68,27), ring=(14,124,134), lap=(150,171,200)),
    'clay-dark':  dict(bg=(38,38,36),    outline=(168,163,152), concrete=(84,82,76),    band=(217,27,102), bar=(195,74,29), ring=(14,125,135), lap=(68,91,126)),
    'mint-light': dict(bg=(253,253,253), outline=(147,142,129), concrete=(216,215,210), band=(194,24,91), bar=(180,68,27), ring=(14,124,134), lap=(152,173,204)),
    'mint-dark':  dict(bg=(19,20,19),    outline=(168,163,152), concrete=(71,70,65),    band=(217,27,102), bar=(195,74,29), ring=(14,125,135), lap=(59,84,119)),
    'contrast':   dict(bg=(255,255,255), outline=(0,0,0),       concrete=(166,166,166), band=(0,0,0),      bar=(0,0,0),     ring=(0,0,0),      lap=(108,108,108)),
}
pairs = [('bar','concrete'),('band','concrete'),('ring','concrete'),('bar','lap'),('ring','lap'),('outline','bg'),('outline','concrete'),('concrete','bg'),('lap','concrete')]
print('pack'.ljust(11), ' '.join(f'{a}/{b}'.rjust(17) for a,b in pairs))
for name,p in packs.items():
    print(name.ljust(11), ' '.join(f'{ratio(p[a],p[b]):17.2f}' for a,b in pairs))
