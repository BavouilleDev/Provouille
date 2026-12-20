"""Rebrand the exact previously delivered TemporalGrid.aex; no native code edits."""
from hashlib import sha256
from pathlib import Path
import struct
import sys

ORIGINAL = "cdbb7b6661e61901f9914b75aa55b2c451039c6f0db12d1fd207dd7514949d34"
def apply(raw):
    if sha256(raw).hexdigest() != ORIGINAL:
        raise ValueError("This is not the verified original TemporalGrid.aex")
    data = bytearray(raw)
    poff = struct.unpack_from('<I', data, 0x3c)[0]
    assert data[poff:poff+4] == b'PE\x00\x00'
    assert struct.unpack_from('<H', data, poff+4)[0] == 0x8664
    section_count = struct.unpack_from('<H', data, poff+6)[0]
    size = struct.unpack_from('<H', data, poff+20)[0]
    opt = poff+24
    assert struct.unpack_from('<H', data, opt)[0] == 0x20b
    assert struct.unpack_from('<II', data, opt+112+4*8) == (0,0), "signed PE"
    first = opt+size
    sections={}
    for i in range(section_count):
        t=first+40*i
        name=bytes(data[t:t+8]).split(b'\0')[0]
        virtual_size, virtual_address, raw_size, file_offset=struct.unpack_from('<IIII',data,t+8)
        sections[name]=(virtual_size,virtual_address,raw_size,file_offset)
    virtlen, addr, _, root=sections[b'.rsrc']
    rsrc_rva,rsrc_size=struct.unpack_from('<II',data,opt+112+2*8)
    assert (rsrc_rva,rsrc_size)==(addr,virtlen)
    def entries(offset):
        n1,n2=struct.unpack_from('<HH',data,root+offset+12)
        return [struct.unpack_from('<II',data,root+offset+16+8*i) for i in range(n1+n2)]
    (name,l1),=entries(0)
    assert name>>31 and l1>>31
    off=root+(name&0x7fffffff)
    count=struct.unpack_from('<H',data,off)[0]
    assert data[off+2:off+2+2*count].decode('utf-16le')=='PIPL'
    (res,l2),=entries(l1&0x7fffffff)
    assert res==16000 and l2>>31
    (lang,l3),=entries(l2&0x7fffffff)
    assert lang==1033 and not l3>>31
    rva,length,_,_=struct.unpack_from('<IIII',data,root+l3)
    start=root+rva-addr
    assert start>=root and start+length <= root+virtlen
    count=struct.unpack_from('<I',data,start+6)[0]
    assert count==12
    offset=start+10
    replacements={b'eman': (b'Temporal Grid',b'Gridvouille'),
                  b'gtac': (b'Bavouille',b'Provouille')}
    changed=[]
    for i in range(count):
        assert data[offset:offset+4]==b'MIB8'
        prop=bytes(data[offset+4:offset+8])
        n=struct.unpack_from('<I',data,offset+12)[0]
        at=offset+16
        end=at+n
        if prop==b'ANMe':
            assert bytes(data[at+1:at+1+data[at]])==b'BAV Temporal Grid'
        if prop in replacements:
            old,new=replacements.pop(prop)
            assert bytes(data[at:end])==bytes([len(old)])+old+b'\0'*(n-len(old)-1)
            assert len(new)+1<=n
            data[at:end]=bytes([len(new)])+new+b'\0'*(n-len(new)-1)
            changed.append(range(at,end))
        offset=end
    assert offset==start+length and not replacements
    assert len(data)==len(raw)
    for i,(before,after) in enumerate(zip(raw,data)):
        if before!=after:
            assert any(i in area for area in changed)
    return bytes(data)

if __name__=="__main__":
    if len(sys.argv)!=3:
        raise SystemExit("usage: python rebrand.py input/TemporalGrid.aex output/Gridvouille.aex")
    original, new = map(Path, sys.argv[1:])
    if original.resolve()==new.resolve():
        raise SystemExit("refusing to overwrite original")
    new.write_bytes(apply(original.read_bytes()))
    print(f"{new.name}: {sha256(new.read_bytes()).hexdigest()}")
