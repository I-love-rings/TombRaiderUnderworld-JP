import struct,io
from PIL import Image
def dds(fmt,w,h,data,mips=1):
    if fmt==21:
        hdr=struct.pack('<4sIIIIIII44sIIIIIIIII','DDS '.encode(),124,0x1007|0x20000,h,w,w*4,0,mips,b'\0'*44,32,0x41,0,32,0xff0000,0xff00,0xff,0xff000000,0x1000)+b'\0'*16
    else:
        fourcc=struct.pack('<I',fmt)
        hdr=struct.pack('<4sIIIIIII44sII4sIIIIII','DDS '.encode(),124,0x1007|0x80000,h,w,len(data),0,mips,b'\0'*44,32,4,fourcc,0,0,0,0,0,0x1000)+b'\0'*16
    return hdr+data
def topng(sec, path):
    mg,fmt,sz,u,w,h=struct.unpack_from('<4sIIIHH',sec,0)
    data=sec[24:]
    if fmt==21: need=w*h*4
    elif fmt==0x31545844: need=max(1,w//4)*max(1,h//4)*8
    else: need=max(1,w//4)*max(1,h//4)*16
    im=Image.open(io.BytesIO(dds(fmt,w,h,data[:need])))
    im.save(path); return im
