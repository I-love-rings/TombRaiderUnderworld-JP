import struct,os
GAME=r'D:/GOG Galaxy/Games/Tomb Raider Underworld'
def h(s):
    crc=0xffffffff
    for ch in s.lower().encode():
        crc ^= ch<<24
        for _ in range(8):
            crc = ((crc<<1)^0x04C11DB7)&0xffffffff if crc&0x80000000 else (crc<<1)&0xffffffff
    return crc^0xffffffff
def index(name):
    f=open(os.path.join(GAME,name),'rb');n=struct.unpack('<I',f.read(4))[0]
    hs=struct.unpack('<%dI'%n,f.read(4*n));e=[struct.unpack('<4I',f.read(16)) for i in range(n)]
    return list(zip(hs,e))
