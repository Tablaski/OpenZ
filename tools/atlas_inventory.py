"""Read authored roster deltas and optional actual engine snapshots."""
import csv
from collections import Counter,defaultdict


def inventories(grid):
    result=[]
    for team in ('red','blue'):
        owned=[o for o in grid['objects'] if o['owner']==team and o['health_percent']>0]
        forts=[o for o in owned if o['kind'].startswith('building:fort_')]
        guns=Counter(o['kind'].split(':')[1] for o in owned if o['ot']==3 and
                     any((o['x']-f['x'],o['y']-f['y']) in ((1,0),(7,0),(1,3),(7,3)) for f in forts))
        mobile=Counter(o['kind'].split(':')[1] for o in owned if o['ot'] in (4,5))
        result.append((guns,mobile))
    return [[list((result[1-i][j]-result[i][j]).elements()) for i in range(2)] for j in range(2)]


def read_layout(path):
    layouts=defaultdict(lambda:[{},{}])
    with open(path,encoding='utf-8-sig',newline='') as source:
        for row in csv.DictReader(source):
            name=row['map'].removesuffix('_grid')
            if row['enabled'] not in ('0','1') or row['owner'] not in ('Red','Blue','Neutral'):
                raise ValueError('Invalid snapshot')
            team=row['owner']
            frame=layouts[name][int(row['enabled'])]
            uid=int(row['id'])
            if uid in frame or not row['model'].replace('_','').isalnum():
                raise ValueError('Invalid object or duplicate ID')
            frame[uid]=dict(k=row['model'],x=int(row['x'])/16,y=int(row['y'])/16,
                            r=int(row['radius'])/16,owner=team,tower=int(row['tower']),hp=int(row['hp']))
    for name,(before,after) in layouts.items():
        if not before or not after or not before.keys() <= after.keys():
            raise ValueError('Incomplete frames or lost original on '+name)
        for uid,o in before.items():
            n=after[uid]
            if any(n[k]!=o[k] for k in ('owner','k','hp','tower')):raise ValueError('Changed original '+name)
            d=(n['x']-o['x'])**2+(n['y']-o['y'])**2
            if d>16 or (d and o['owner']!='Neutral'):raise ValueError('Invalid displacement '+name)
            if d:n['old']=[o['x'],o['y']]
        for uid in after.keys()-before.keys():after[uid]['new']=True
    return {key:[list(frame.values()) for frame in frames] for key,frames in layouts.items()}
