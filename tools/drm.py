import struct
def parse(d):
    ver,nameSize,padSize,u0c,u10,cnt=struct.unpack_from('<6I',d,0)
    secs=[]
    p=24
    for i in range(cnt):
        size,typ,u5,u6,flags,sid,spec=struct.unpack_from('<IBBHIII',d,p); p+=20
        secs.append(dict(i=i,size=size,type=typ,u5=u5,u6=u6,reloc=flags>>8,flags=flags&0xff,id=sid,spec=spec))
    hdrend=p
    p+=nameSize+padSize
    for s in secs:
        s['roff']=p; p+=s['reloc']
        s['off']=p; p+=s['size']
    return dict(ver=ver,nameSize=nameSize,padSize=padSize,u0c=u0c,u10=u10,secs=secs,end=p,hdrend=hdrend)
