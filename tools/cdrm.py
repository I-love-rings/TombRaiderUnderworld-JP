import struct,zlib
def decompress(d):
    if d[:4]!=b'CDRM': return d
    out=b''; pos=0
    while True:
        assert d[pos:pos+4]==b'CDRM', hex(pos)
        ver,cnt,pad=struct.unpack_from('<III',d,pos+4)
        ents=[struct.unpack_from('<II',d,pos+16+8*i) for i in range(cnt)]
        p=pos+16+8*cnt; p=(p+15)&~15
        for tsz,csz in ents:
            typ=tsz&0xff; usz=tsz>>8
            blk=d[p:p+csz]
            if typ==1: out+=blk[:usz]
            elif typ==2: out+=zlib.decompress(blk)
            else: raise Exception('type %d'%typ)
            p+=csz; p=(p+15)&~15
        pos=p
        if pos>=len(d) or d[pos:pos+4]!=b'CDRM': break
    return out
