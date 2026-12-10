"""Offline package verification; does not compile C# or run Renga/Lua."""
from pathlib import Path
from collections import Counter
from zipfile import ZipFile
import json

folder = Path(__file__).resolve().parents[1] / 'src' / 'STDL_Library'
files = list(folder.glob('*.rst'))
assert sorted(int(p.stem.split('_')[0]) for p in files) == [i for i in range(1,106) if i != 7]
assert len(list(folder.glob('*.json'))) == len(list(folder.glob('*.lua'))) == 104
counts = Counter()
for file in files:
    with ZipFile(file) as archive:
        assert archive.testzip() is None, file
        assert archive.read('version') == b'1.0' and archive.read('checksum'), file
        for inner, ext in [('parameters.json','.json'),('main.lua','.lua')]:
            assert archive.read(inner) == file.with_suffix(ext).read_bytes(), (file,inner)
        data = json.loads(archive.read('parameters.json'))
    seen = set()
    for group in data['styleParameters']:
        for field in group['params']:
            key = group['name'] + '.' + field['name']
            assert key not in seen, (file,key)
            seen.add(key)
            kind = field['type']
            counts[kind] += 1
            assert kind in {'Id','Length','Real','Integer','Boolean','String','UserEnum'}, (file,key)
            if kind == 'Id': continue
            default = field['default']
            if kind in {'Length','Real','Integer'}:
                assert field['min'] <= default <= field['max'], (file,key)
                if kind == 'Integer': assert isinstance(default,int), (file,key)
            elif kind == 'UserEnum':
                keys = [item['key'] for item in field['items']]
                assert len(keys) == len(set(keys)) and default in keys, (file,key)
            elif kind == 'Boolean': assert isinstance(default,bool), (file,key)
            elif kind == 'String': assert isinstance(default,str), (file,key)
print('PASS: 104 RST / 104 JSON / 104 Lua; ZIP CRC; extracted source equality; version field; default schema constraints.')
print('Fields:', dict(sorted(counts.items())))
print('Not verified: official RST checksum algorithm, C# compilation, COM parameter behaviour, actual Renga geometry or IFC.')
