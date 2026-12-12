import struct,re
def blocks(d):
    p=0x800
    while p+16<=len(d):
        t,sz,a,b=struct.unpack_from('<4I',d,p)
        yield p,t,sz
        p+=16+sz
def texts(d):
    """yield (blockpos, textpos, L) for subtitle chunks"""
    for p,t,sz in blocks(d):
        if t!=1: continue
        body=d[p+16:p+16+sz]
        for m in re.finditer(rb'\d{1,2}\r',body):
            q=m.start()
            if q<4: continue
            L=struct.unpack_from('<I',body,q-4)[0]
            if 4<L<=len(body)-q and body[q+L-1]==13 and (q+L==len(body) or body[q+L]==0):
                yield p,p+16+q,L
                break
def parse_text(s):
    parts=s.split(b'\r')
    assert parts[-1]==b''
    parts=parts[:-1]
    return [(int(parts[i]),parts[i+1]) for i in range(0,len(parts),2)]

def frame_pos(d, bp, tp):
    """字幕チャンクを含むフレームの innerSize フィールドの位置（ファイル内の絶対位置）"""
    t,sz=struct.unpack_from('<II',d,bp)
    body0=bp+16; q=tp-body0
    c=[f for f in range(0,q-4,4) if struct.unpack_from('<I',d,body0+f)[0]==sz-f-4]
    return [body0+f for f in c]
