"""Enumerate the Unity resources, including restored level packs when installed."""
from pathlib import Path
import json,re,struct,zlib

def terrain(a):
    colors=[bytes.fromhex(c) for c in ('846b51','bea17b','337da5','353941')]
    w,h=a['width'],a['height']
    def chunk(t,b):
        return struct.pack('>I',len(b))+t+b+struct.pack('>I',zlib.crc32(t+b))
    pixels=b''.join(b'\0'+b''.join(colors[min(3,c)] for c in a['classes'][i:i+w]) for i in range(0,w*h,w))
    return (b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>IIBBBBB',w,h,8,2,0,0,0))
            +chunk(b'IDAT',zlib.compress(pixels))+chunk(b'IEND',b''))

def discover():
    repo=Path('source/Assets/OpenZ')
    tables='\n'.join(p.read_text(encoding='utf-8-sig') for p in (repo/'Scripts/Multiplayer').glob('OzAiMapCatalog*.cs'))
    meta=dict(re.findall(r'(?:new OzAiMap|Official)\(\s*"(\w+)",\s*"([^"]+)"',tables))
    if not any(re.fullmatch('L[0-9]+',i) for i in meta):
        raise ValueError('Missing official map catalogue. Run from repository root.')
    entries={}
    for root,arch in [(Path('aimaps'),False),(repo,False),(Path('aimaps/Archive~/superseded'),True)]:
        catalog=root/'catalog.json'
        if catalog.exists():
            for m in json.loads(catalog.read_text(encoding='utf-8-sig'))['maps']:meta[m['id']]=m.get('name') or meta.get(m['id']+'F',m['id'])
        for p in sorted((root/'Resources/OpenZ/Maps').glob('*_grid.json')):
            id=p.name.removesuffix('_grid.json')
            if id in entries:raise ValueError('Duplicate grid '+id)
            entries[id]=dict(id=id,name=meta.get(id,id),grid=p,archive=arch,
                preview=root/'Resources/OpenZ/AiMaps/Previews'/(id+'.png'))
    absent=set(meta)-entries.keys()
    missing=sorted(i for i in absent if re.fullmatch('L[0-9]+',i))
    if absent-set(missing):raise ValueError('Missing maps '+str(absent-set(missing)))
    if not entries:raise ValueError('No Unity maps found')
    return list(entries.values()),missing
