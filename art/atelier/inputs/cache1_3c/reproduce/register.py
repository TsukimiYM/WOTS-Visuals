"""Register unmodified Cache1_2c smoke keys to the advancing flame. Only NFV1 bounds change."""
from pathlib import Path
import struct, json, math, hashlib
O=Path(__file__).resolve().parents[1]
cfg=json.loads((O/'art/registration.json').read_text())
def register(src,dst):
    orig=src.read_bytes()
    buf=bytearray(orig)
    tag,n,count,duration=struct.unpack_from('<4sIIf',buf)
    assert tag==b'NFV1'
    sx,sy,sz,push,k=cfg[src.name.split('_')[1]]
    for j in range(count):
        i=16+36*j
        t,x,y,z,w,h,d=struct.unpack_from('<7f',orig,i)
        struct.pack_into('<6f',buf,i+4,x*sx,y*sy,z*sz+push*(1-math.exp(-k*t)),w*sx,h*sy,d*sz)
        assert buf[i:i+4]==orig[i:i+4] and buf[i+28:i+36]==orig[i+28:i+36]
    assert buf[16+36*count:]==orig[16+36*count:]
    dst.write_bytes(buf)
    return dict(dim=n,keys=count,seconds=round(duration,3),original_sha256=hashlib.sha256(orig).hexdigest(),payload_sha256=hashlib.sha256(orig[16+36*count:]).hexdigest(),new_sha256=hashlib.sha256(buf).hexdigest())
