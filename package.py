#!/usr/bin/env python3
"""Build standalone and combined Windows distributions from staged modules."""
from pathlib import Path
import argparse, io, json, zipfile, hashlib

ROOT = Path(__file__).resolve().parent
RELEASE = ROOT / "release"
DATE = (2026, 12, 20, 0, 0, 0)

def pack(files, target):
    with zipfile.ZipFile(target,'w',compression=zipfile.ZIP_DEFLATED,compresslevel=9) as z:
        for name,value in sorted(files.items()):
            assert not name.startswith('/') and '..' not in Path(name).parts, name
            info = zipfile.ZipInfo(name,DATE)
            info.compress_type=zipfile.ZIP_DEFLATED
            z.writestr(info,value)
    with zipfile.ZipFile(target) as z:
        assert z.testzip() is None

def ccx(folder,central=False):
    include = {p.relative_to(folder).as_posix():p.read_bytes() for p in folder.rglob('*') if p.is_file()
               and not any(s.startswith('.') or s in ('node_modules','tests') for s in p.relative_to(folder).parts)}
    manifest=json.loads(include['manifest.json'])
    assert manifest.get('host') and manifest.get('entrypoints')
    assert manifest.get('main','index.html') in include
    chosen='provouille' if central else 'searchouille'
    include['product-icon.svg']=(ROOT/'branding'/f'{chosen}.svg').read_bytes()
    manifest['icons']=[{'width':48,'height':48,'path':'product-icon.svg','scale':[1,2], 'theme':['all'], 'species':['pluginList']}]
    if central:
        manifest['name']='Provouille'
        for ep in manifest['entrypoints']:
            if ep.get('type')=='panel':
                raw=ep.get('label','')
                ep['label']={k:'Provouille' for k in raw} if isinstance(raw,dict) else 'Provouille'
        h=include.get('index.html',b'')
        include['index.html']=h.replace(b'<title>Searchouille</title>',b'<title>Provouille</title>')
        assert 'brand.js' in include, 'Missing shared UI brand module'
        include['brand.js']=b"window.PROVOUILLE_BRAND = 'Provouille';\n"
    include['manifest.json']=json.dumps(manifest,ensure_ascii=False,indent=2).encode()
    b=io.BytesIO()
    pack(include,b)
    return b.getvalue(),manifest

def main():
    parser=argparse.ArgumentParser()
    parser.add_argument('--uxp',type=Path,required=True)
    parser.add_argument('--grid',type=Path,required=True)
    parser.add_argument('--launcher',type=Path,action='append',default=[])
    args=parser.parse_args()
    RELEASE.mkdir(exist_ok=True)
    grid = args.grid.read_bytes()
    assert grid.startswith(b'MZ') and b'PE\x00\x00' in grid[:4096], 'Unrecognized Windows PE'
    s,sm=ccx(args.uxp)
    c,cm=ccx(args.uxp,True)
    assert cm['id']==sm['id'], 'The hub must replace the standalone UI, not compete with it'
    docs={name:(ROOT/name).read_bytes() for name in ('INSTALLATION.md','VALIDATION.md')}
    companion={p.name:p.read_bytes() for p in args.launcher}
    for name,value in (('Searchouille.ccx',s),('Gridvouille.aex',grid),('Provouille.ccx',c)):
        (RELEASE/name).write_bytes(value)
    pack({'Searchouille.ccx':s,**companion,**docs},RELEASE/'Searchouille-Windows.zip')
    pack({'Gridvouille.aex':grid,**docs},RELEASE/'Gridvouille-Windows.zip')
    pack({'Provouille.ccx':c,'Gridvouille.aex':grid,**companion,**docs},RELEASE/'Provouille-Windows.zip')
    files=[p for p in sorted(RELEASE.iterdir()) if p.is_file() and p.suffix in ('.ccx','.aex','.zip')]
    (RELEASE/'SHA256SUMS.txt').write_text(''.join(f'{hashlib.sha256(p.read_bytes()).hexdigest()}  {p.name}\n' for p in files))
    for p in files: print(p.name,p.stat().st_size)

if __name__=='__main__': main()
