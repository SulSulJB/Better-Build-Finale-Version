import struct, sys, os, zlib
def refpack(d):
    # RefPack/QFS decompress
    pos=0
    flags=d[0]
    if d[1]!=0xFB: raise ValueError("not refpack")
    pos=2
    if flags&0x80: n=4
    else: n=3
    if flags&0x01: pos+=n
    size=int.from_bytes(d[pos:pos+n],'big'); pos+=n
    out=bytearray()
    while pos<len(d):
        b0=d[pos]; pos+=1
        if b0<0x80:
            b1=d[pos]; pos+=1
            lit=b0&3; cnt=((b0&0x1C)>>2)+3; off=((b0&0x60)<<3)+b1+1
        elif b0<0xC0:
            b1=d[pos]; b2=d[pos+1]; pos+=2
            lit=b1>>6; cnt=(b0&0x3F)+4; off=((b1&0x3F)<<8)+b2+1
        elif b0<0xE0:
            b1,b2,b3=d[pos],d[pos+1],d[pos+2]; pos+=3
            lit=b0&3; cnt=((b0&0x0C)<<6)+b3+5; off=((b0&0x10)<<12)+(b1<<8)+b2+1
        elif b0<0xFC:
            lit=((b0&0x1F)<<2)+4; cnt=0; off=0
        else:
            lit=b0&3; cnt=0; off=0
        out+=d[pos:pos+lit]; pos+=lit
        for _ in range(cnt): out.append(out[-off])
        if b0>=0xFC: break
    return bytes(out)
def read(path):
    f=open(path,'rb').read()
    assert f[:4]==b'DBPF'
    cnt=struct.unpack_from('<I',f,36)[0]
    isz=struct.unpack_from('<I',f,44)[0]
    ipos=struct.unpack_from('<I',f,64)[0]
    p=ipos
    itype=struct.unpack_from('<I',f,p)[0]; p+=4
    hdr=[]
    for i in range(7):
        if itype&(1<<i):
            hdr.append(struct.unpack_from('<I',f,p)[0]); p+=4
        else: hdr.append(None)
    res=[]
    for _ in range(cnt):
        e=[]
        for i in range(7):
            if hdr[i] is None:
                e.append(struct.unpack_from('<I',f,p)[0]); p+=4
            else: e.append(hdr[i])
        # extra: compressed(2) unknown(2)
        comp,unk=struct.unpack_from('<HH',f,p); p+=4
        t,g,ih,il,off,fsz,msz=e[0],e[1],e[2],e[3],e[4],e[5]&0x7FFFFFFF,e[6]
        data=f[off:off+fsz]
        if comp==0xFFFF: data=refpack(data)
        res.append((t,g,(ih<<32)|il,data))
    return res
if __name__=='__main__':
    out=sys.argv[2]; os.makedirs(out,exist_ok=True)
    for t,g,i,d in read(sys.argv[1]):
        print("%08X %08X %016X %7d %r"%(t,g,i,len(d),d[:24]))
        open(os.path.join(out,"%08X_%08X_%016X.bin"%(t,g,i)),'wb').write(d)
