"""Offline check of declarative formulas. Does not invoke Renga or verify its mesh."""
import json, math
from pathlib import Path
from collections import Counter
catalog=Path(__file__).resolve().parents[1]/'src/ConnectionCatalog/catalog.json'
rows=json.loads(catalog.read_text(encoding='utf-8'))
keys=['W','H','T','R','G','WT','SU','SV']
assert len(rows)==58 and len({r['Code'] for r in rows})==58
for r in rows:
    assert 0<len(r['Parts'])<=30
    for variant in (0,1):
        v={k:0 for k in keys};v.update({p['Key']:p['Default'] for p in r['Parameters']});v['WT']=3
        if variant:v[r['Parameters'][0]['Key']]+=5
        boxes=[];patterns=[]
        for p in r['Parts']:
            assert len(p['Dimensions'])==7 and all(len(a)==9 for a in p['Dimensions'])
            x,y,z,w,h,t,b=[a[0]+sum(c*v[k] for c,k in zip(a[1:],keys)) for a in p['Dimensions']];lo=0;hi=t;pat=p['Pattern'];axis=p['Axis'];assert axis in (0,1,2)
            if pat=='plate':assert w>v['SU']+24 and h>v['SV']+24 and min(v['SU'],v['SV'])>24
            if pat=='bolt':w=h=37;L=math.ceil((t+6+18+6)/5)*5;lo=-12.5;hi=L
            elif pat.startswith('anchor'):w=h=70 if pat=='anchor_plate' else 37;hi=70;lo=-230
            else:
                assert min(w,h,t)>0
                if p['Kind']==2:assert 0<b<min(w,h)
            box=[(x+lo,x+hi),(y-w/2,y+w/2),(z-h/2,z+h/2)] if axis==0 else [(x-w/2,x+w/2),(y+lo,y+hi),(z-h/2,z+h/2)] if axis==1 else [(x-w/2,x+w/2),(y-h/2,y+h/2),(z+lo,z+hi)]
            for old,q in boxes:
                if all(min(a[1],b[1])-max(a[0],b[0])>.2 for a,b in zip(box,old)):
                    assert (pat=='plate' and q.startswith(('anchor','bolt'))) or (q=='plate' and pat.startswith(('anchor','bolt'))),(r['Code'],p['Name'],q)
            boxes.append((box,pat));patterns.append(pat)
        assert sum(pat in ('bolt','anchor','anchor_plate','anchor_double') for pat in patterns) in (0,4)
print('PASS: 58 recipes x 2 parameter sets; formula shapes, positive dimensions, nominal M20 hole/bolt geometry and conservative internal AABB compatibility.')
print('Families:',dict(Counter(r['Category'] for r in rows)))
print('Default component slots:',sum(len(r['Parts']) for r in rows))
print('Not checked: compilation, Renga geometry/host compatibility, structural suitability, Windows UI.')
